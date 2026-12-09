using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The size of the flyout of an auto-hidden pane (owner feedback F73): a pane that is collapsed to the side bar opens at the size it had while docked, a pane with no
/// size opens at the default of its side (the Script Catalog wider, for its table), a stored size that is too small is raised to the minimum, and a dragged size is kept
/// through a save and a restore of the layout, until the pane is docked and collapsed again (its docked size wins then).
/// </summary>
[TestClass]
public partial class DockFlyoutTests
{
	// The flyout is its pane and the 4 pixel edge that the user drags.
	private const double Edge = 4.0;
	private const double Tolerance = 1.0;

	[GeneratedRegex(@"\sAutoHide(?<name>Width|Height)=""[^""]*""")]
	private static partial Regex StoredSizes();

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

	private static LayoutAnchorable Pane(StudioDock dock, string id)
		=> dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(candidate => candidate.ContentId == id);

	private static double DockedWidth(StudioDock dock, string id)
		=> Descendants(dock.Manager).OfType<LayoutAnchorablePaneControl>().Single(control => ReferenceEquals(control.Model, Pane(dock, id).Parent)).ActualWidth;

	private static double DockedHeight(StudioDock dock, string id)
		=> Descendants(dock.Manager).OfType<LayoutAnchorablePaneControl>().Single(control => ReferenceEquals(control.Model, Pane(dock, id).Parent)).ActualHeight;

	// What a click on the tab at the edge does: the flyout opens, and its size is what the person sees.
	private static LayoutAutoHideWindowControl OpenFlyout(StudioDock dock, string id)
	{
		LayoutAnchorable pane = Pane(dock, id);

		dock.Manager.UpdateLayout();
		LayoutAnchorControl tab = Descendants(dock.Manager).OfType<LayoutAnchorControl>().Single(candidate => ReferenceEquals(candidate.Model, pane));

		tab.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent, Source = tab });
		WpfTestHost.Flush();
		dock.Manager.UpdateLayout();

		return dock.Manager.AutoHideWindow;
	}

	[TestMethod]
	public void ASidePaneThatIsCollapsed_OpensAtTheWidthItHadWhileDocked() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		await using (studio)
		{
			double docked = DockedWidth(dock, StudioPaneIds.Explorer);

			Assert.IsTrue(docked > 250.0, "The test needs a docked pane that is wider than the minimum: " + docked);

			Pane(dock, StudioPaneIds.Explorer).ToggleAutoHide();
			WpfTestHost.Flush();

			Assert.AreEqual(docked + Edge, OpenFlyout(dock, StudioPaneIds.Explorer).ActualWidth, Tolerance, "The flyout opens as wide as the docked pane was.");
		}
	});

	[TestMethod]
	public void ABottomPaneThatIsCollapsed_OpensAtTheHeightItHadWhileDocked() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		await using (studio)
		{
			double docked = DockedHeight(dock, StudioPaneIds.Problems);

			Assert.IsTrue(docked > 150.0, "The test needs a docked pane that is taller than the minimum: " + docked);

			Pane(dock, StudioPaneIds.Problems).ToggleAutoHide();
			WpfTestHost.Flush();

			Assert.AreEqual(docked + Edge, OpenFlyout(dock, StudioPaneIds.Problems).ActualHeight, Tolerance, "The flyout opens as tall as the docked pane was.");
		}
	});

	[TestMethod]
	public void ARestoredHiddenCatalogWithNoSize_OpensAtItsDefaultWidth_AndATinyStoredWidthAtTheMinimum() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		await using (studio)
		{
			Pane(dock, StudioPaneIds.ScriptCatalog).ToggleAutoHide();
			WpfTestHost.Flush();

			(var editors, string panels) = dock.Capture();

			// A layout of an older studio: the pane is hidden and has no size.
			dock.Apply(editors, StoredSizes().Replace(panels, string.Empty));
			WpfTestHost.Flush();

			Assert.AreEqual(StudioDock.CatalogFlyoutWidth + Edge, OpenFlyout(dock, StudioPaneIds.ScriptCatalog).ActualWidth, Tolerance, "The catalog opens at its own default, wider than the other panes.");

			// A layout that stored 90 pixels, which is what the owner's screenshot shows.
			dock.Apply(editors, StoredSizes().Replace(panels, static match => $" AutoHide{match.Groups["name"].Value}=\"90\""));
			WpfTestHost.Flush();

			Assert.AreEqual(220.0 + Edge, OpenFlyout(dock, StudioPaneIds.ScriptCatalog).ActualWidth, Tolerance, "A stored 90 opens at the minimum.");
		}
	});

	[TestMethod]
	public void AWidthTheUserDragged_IsKept_AndComesBackWithTheSavedLayout() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, StudioDock dock) = await StartAsync();

		await using (studio)
		{
			Pane(dock, StudioPaneIds.Explorer).ToggleAutoHide();
			WpfTestHost.Flush();

			// The user drags the edge of the flyout to 400: AvalonDock stores the width in the pane.
			Pane(dock, StudioPaneIds.Explorer).AutoHideWidth = 400.0;
			WpfTestHost.Flush();

			Assert.AreEqual(400.0, Pane(dock, StudioPaneIds.Explorer).AutoHideWidth);

			(var editors, string panels) = dock.Capture();

			dock.Apply(editors, panels);
			WpfTestHost.Flush();

			Assert.AreEqual(400.0, Pane(dock, StudioPaneIds.Explorer).AutoHideWidth, "The dragged width is in the saved layout.");
			Assert.AreEqual(400.0 + Edge, OpenFlyout(dock, StudioPaneIds.Explorer).ActualWidth, Tolerance);
		}
	});

	[TestMethod]
	public void TheCatalogPane_AtTheMinimumAndAtItsDefaultWidth_FitsItsToolbarAndRows_Rendered() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		catalog.SelectedCategory = catalog.Categories.First(static category => category.Catalog.HasDescriptions);
		catalog.SelectedRow = catalog.Rows[1];

		// The flyout hosts the pane in a child window of its own, which a picture of the dock does not contain, so the pane is drawn alone at the two widths of a flyout.
		foreach (double width in new[] { 220.0, StudioDock.CatalogFlyoutWidth })
		{
			var view = new ScriptCatalogView(catalog);

			view.Measure(new Size(width, 520.0));
			view.Arrange(new Rect(0.0, 0.0, width, 520.0));
			view.UpdateLayout();
			WpfTestHost.Flush();
			view.UpdateLayout();

			Assert.IsTrue(view.DesiredSize.Width <= width, $"{width}: the pane needs {view.DesiredSize.Width}.");

			foreach (FrameworkElement control in new FrameworkElement[] { view.Categories, view.Search, view.DescriptionToggle, view.TableButton })
			{
				Rect bounds = control.TransformToAncestor(view).TransformBounds(new Rect(control.RenderSize));

				Assert.IsTrue(bounds.Left >= 0.0 && bounds.Right <= width + 0.5, $"{width}: {control.GetType().Name} is cut off ({bounds.Left}..{bounds.Right}).");
			}

			foreach (double dpi in new[] { 96.0, 120.0 })
				_ = ThemeTestKit.Render(view, width, 520.0, $"catalog-pane-{width:0}", Theme.Dark, dpi);
		}
	});
}
