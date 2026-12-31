using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The icons of the menu of a dock panel: the presenter puts an icon before each item of the menu that AvalonDock shows for a panel, the DarkUI menu item
/// draws it, and the icons follow a switch of the palette.
/// </summary>
[TestClass]
public class DockPanelMenuIconTests
{
	private static async Task<(StudioHarness Studio, StudioDock Dock)> StartAsync()
	{
		StudioHarness studio = await StudioHarness.StartAsync();

		studio.Show();
		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		return (studio, studio.Services.GetRequiredService<StudioLayoutService>().Dock ?? throw new InvalidOperationException("The studio has no dock."));
	}

	private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			yield return child;

			foreach (DependencyObject descendant in Descendants(child))
				yield return descendant;
		}
	}

	// The menu as AvalonDock shows it for a pane: the menu of the manager with the layout item of the pane as its data context, opened over the manager (a window of the test
	// that is never activated).
	private static ContextMenu OpenMenu(StudioDock dock)
	{
		LayoutAnchorable pane = dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().First(static candidate => candidate.ContentId == StudioPaneIds.Explorer);
		ContextMenu menu = dock.Manager.AnchorableContextMenu ?? throw new InvalidOperationException("The manager has no menu for a panel.");

		menu.DataContext = dock.Manager.GetLayoutItemFromModel(pane);
		menu.PlacementTarget = dock.Manager;
		menu.IsOpen = true;
		WpfTestHost.Flush();
		menu.UpdateLayout();

		return menu;
	}

	[TestMethod]
	public void OnlyCloseAndHide_AskTheHostForTheCloseImage_AndTheOthersShowTheDefaultGlyphs()
	{
		foreach (DockedPanelMenuItemKind kind in new[] { DockedPanelMenuItemKind.Close, DockedPanelMenuItemKind.Hide })
		{
			ImageSource? image = StudioDock.GetPanelMenuIcon(kind);

			Assert.IsNotNull(image, $"{kind} shows the icon of the Close command.");
			Assert.AreSame(image, StudioDock.GetPanelMenuIcon(kind), "The same instance comes back, so the menu does not rebuild its icon.");
		}

		Assert.AreSame(StudioDock.GetPanelMenuIcon(DockedPanelMenuItemKind.Close), StudioDock.GetPanelMenuIcon(DockedPanelMenuItemKind.Hide), "Hide matches the X of the panel.");

		foreach (DockedPanelMenuItemKind kind in Enum.GetValues<DockedPanelMenuItemKind>().Where(static kind => kind is not (DockedPanelMenuItemKind.Close or DockedPanelMenuItemKind.Hide)))
			Assert.IsNull(StudioDock.GetPanelMenuIcon(kind), $"{kind} is left to the glyph of the library.");
	}

	[TestMethod]
	public void EveryItemOfThePanelMenu_ShowsAnIcon_ThatTheDarkUIMenuItemDraws() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		await using (studio)
		{
			ContextMenu menu = OpenMenu(dock);

			try
			{
				MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];

				Assert.IsTrue(items.Length >= 5, "The theme menu has Float, Dock, Dock as Tabbed Document, Auto Hide and Hide: " + items.Length);

				Assert.IsTrue(items.Count(static item => item.IsVisible) >= 4, "The menu is laid out, so the template of its items can be looked at.");

				foreach (MenuItem item in items)
				{
					Assert.IsNotNull(item.Icon, $"'{item.Header}' has an icon.");

					if (!item.IsVisible)
						continue;

					// The template draws the icon: the element of the item is in the visual tree of the item, with a size.
					var icon = (FrameworkElement)item.Icon;

					Assert.IsTrue(Descendants(item).Contains(icon), $"The template of '{item.Header}' puts its icon in the visual tree.");
					Assert.IsTrue(icon.IsVisible && icon.ActualWidth >= 15.0 && icon.ActualHeight >= 15.0, $"The icon of '{item.Header}' has a size: {icon.ActualWidth} by {icon.ActualHeight}.");

					if (icon is Path glyph)
					{
						Assert.IsTrue(glyph.Data is { } data && !data.IsEmpty(), $"The glyph of '{item.Header}' has a shape.");
						Assert.IsNotNull(glyph.Stroke, $"The glyph of '{item.Header}' is stroked.");
					}
				}
			}
			finally
			{
				menu.IsOpen = false;
			}
		}
	});

	[TestMethod]
	public void TheGlyphsOfThePanelMenu_FollowTheTextColorOfThePalette() => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(palette);

				(StudioHarness studio, StudioDock dock) = await StartAsync();

				await using (studio)
				{
					ContextMenu menu = OpenMenu(dock);

					try
					{
						MenuItem[] glyphs = [.. menu.Items.OfType<MenuItem>().Where(static item => item.IsVisible && item.Icon is Path)];

						Assert.IsTrue(glyphs.Length >= 4, $"{palette}: the menu shows glyphs: {glyphs.Length}");

						foreach (MenuItem item in glyphs)
						{
							var glyph = (Path)item.Icon;
							Color stroke = ((SolidColorBrush)glyph.Stroke).Color;
							Color text = ((SolidColorBrush)item.Foreground).Color;

							Assert.AreEqual(text, stroke, $"{palette}: the glyph of '{item.Header}' is stroked in the color of the text of the item.");
						}
					}
					finally
					{
						menu.IsOpen = false;
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	// The Hide item of the DarkUI menu draws the close image of the host, which is drawn again for each palette.
	// The image that the Hide item draws now, or null while its template does not hold the icon yet (the menu opens, or a palette switch applies the templates again).
	private static ImageSource? DrawnHideImage(ContextMenu menu)
	{
		MenuItem? hide = menu.Items.OfType<MenuItem>().SingleOrDefault(static item => item.Command is not null && item.Icon is Image && item.IsVisible);

		return hide is not null && Descendants(hide).Contains(hide.Icon) ? ((Image)hide.Icon).Source : null;
	}

	[TestMethod]
	public void TheHideItem_DrawsTheCloseImageOfTheHost_BeforeAndAfterAPaletteSwitch() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		try
		{
			await using (studio)
			{
				ContextMenu menu = OpenMenu(dock);

				try
				{
					ImageSource before = StudioDock.GetPanelMenuIcon(DockedPanelMenuItemKind.Hide) ?? throw new InvalidOperationException("Hide has no icon.");

					await WpfTestHost.WaitUntilAsync(() => ReferenceEquals(DrawnHideImage(menu), before), "the Hide item to draw the close image of the host");

					ThemeManager.Apply(Theme.Light);

					ImageSource after = StudioDock.GetPanelMenuIcon(DockedPanelMenuItemKind.Hide) ?? throw new InvalidOperationException("Hide has no icon.");

					Assert.AreNotSame(before, after, "The icon of the host is drawn again for the new palette.");

					// The dock refreshes the menu once the theme has settled, which asks the hook again.
					await WpfTestHost.WaitUntilAsync(() => ReferenceEquals(DrawnHideImage(menu), after), "the Hide item to draw the image of the new palette");

					Assert.IsTrue(menu.Items.OfType<MenuItem>().All(static item => item.Icon is not null), "The items keep their icons after the switch.");
				}
				finally
				{
					menu.IsOpen = false;
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});
}
