using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The workbench as the real window renders it on Dark, Black, Light and Classic: the find bar as the editor view hosts it, and the palette
/// popup (plan phase 4 review #13). The renders are written to <see cref="ThemeTestKit.RenderFolder"/> for a person to look at.
/// </summary>
[TestClass]
public class WorkbenchThemeTests
{
	[TestMethod]
	public void TheFindBarInTheEditorViewReadsOnEveryPalette() => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			foreach (Theme theme in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(theme);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var documents = studio.Services.GetRequiredService<DocumentSession>();

				_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

				ScriptEditorView editor = documents.ActiveView!;

				editor.OpenFindBar(showReplace: true);
				editor.FindBar.Query = editor.FindBar.Query with { Text = "nothing like this" };
				WpfTestHost.Flush();
				WpfTestHost.Flush();

				var bitmap = studio.Render("workbench-findbar", theme);

				Rect bounds = editor.FindBar.TransformToAncestor(studio.View).TransformBounds(new Rect(0, 0, editor.FindBar.ActualWidth, editor.FindBar.ActualHeight));

				Assert.IsTrue(bounds.Width > 100 && bounds.Height > 20, $"{theme}: the find bar did not open ({bounds}).");

				double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect((int)bounds.X + 2, (int)bounds.Y + 2, (int)bounds.Width - 4, (int)bounds.Height - 4));

				ContrastReport.Record("WorkbenchTheme", "ink of the find bar", theme.ToString(), "ink of the render", contrast, ContrastReport.Secondary);

				// The text of the editor reads too: its theme colours come from the VS Code theme of the palette's kind.
				Rect text = editor.Editor.TransformToAncestor(studio.View).TransformBounds(new Rect(0, 0, 300, 30));
				double editorContrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect((int)text.X + 40, (int)text.Y + 2, 240, 24));

				ContrastReport.Record("WorkbenchTheme", "text of the editor", theme.ToString(), "ink of the render", editorContrast, ContrastReport.Secondary);
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	[TestMethod]
	public void NoToolbarOfTheStudio_HasAGripper() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WpfTestHost.Flush();

		var toolbars = new List<ToolBar>();

		CollectToolbars(studio.View, toolbars);

		Assert.IsTrue(toolbars.Count >= 2, "The main toolbar and the toolbar of the Explorer are in the tree.");

		int thumbs = 0;

		foreach (ToolBar toolbar in toolbars)
		{
			toolbar.ApplyTemplate();

			var thumb = toolbar.Template?.FindName("thumb", toolbar) as System.Windows.Controls.Primitives.Thumb;

			Assert.IsTrue(ToolBarTray.GetIsLocked(toolbar), "A toolbar of the studio is locked, so its gripper is collapsed.");
			Assert.IsTrue(thumb is null || thumb.Visibility != Visibility.Visible, "The gripper of a toolbar is not drawn.");

			if (thumb is not null)
				thumbs++;
		}

		Assert.IsTrue(thumbs > 0, "The template of the toolbar has the thumb that the test checks.");
	});

	private static void CollectToolbars(DependencyObject parent, List<ToolBar> found)
	{
		if (parent is ToolBar toolbar)
			found.Add(toolbar);

		int count = parent is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent) : 0;

		for (int i = 0; i < count; i++)
			CollectToolbars(System.Windows.Media.VisualTreeHelper.GetChild(parent, i), found);
	}

	[TestMethod]
	public void ThePaletteOverTheWorkbenchReadsOnEveryPalette() => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			foreach (Theme theme in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(theme);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var palette = studio.Provider.GetRequiredService<PaletteHost>();

				palette.Open(PaletteModes.Commands);

				await WpfTestHost.WaitUntilAsync(() => palette.Controller.State.Rows.Any(static row => row.Item is not null), "the palette lists the commands");

				if (palette.Controller.State.Rows.Any(static row => row.Item is not null))
					palette.Controller.MoveActiveRow(1, wrap: false);

				WpfTestHost.Flush();

				Assert.IsTrue(studio.View.Palette!.IsOpen, $"{theme}: the palette popup is open.");

				var box = studio.View.Palette.Box;
				var bitmap = ThemeTestKit.Render(box, box.ActualWidth, box.ActualHeight, "workbench-palette", theme);
				double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect(4, 4, (int)box.ActualWidth - 8, 24));

				ContrastReport.Record("WorkbenchTheme", "input of the palette", theme.ToString(), "ink of the render", contrast, ContrastReport.Secondary);
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	[TestMethod]
	public void TheWholeWorkbenchRendersOnEveryPalette() => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			foreach (Theme theme in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(theme);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var documents = studio.Services.GetRequiredService<DocumentSession>();

				_ = await documents.OpenAsync(Path.Combine(studio.Root, "Script", "Script.txt"));
				_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));
				WpfTestHost.Flush();

				var bitmap = studio.Render("workbench", theme);

				// The menu row is the top of the window: its text reads on its background.
				double menu = ThemeTestKit.InkContrast(bitmap, new Int32Rect(4, 2, 120, 18));

				ContrastReport.Record("WorkbenchTheme", "menu row", theme.ToString(), "ink of the render", menu, ContrastReport.Secondary);
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});
}
