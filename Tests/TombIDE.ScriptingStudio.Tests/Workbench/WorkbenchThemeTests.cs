using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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

				Assert.IsTrue(contrast >= ThemeTestKit.MinimumContrast, $"{theme}: the ink of the find bar is at {contrast:0.0}:1.");

				// The text of the editor reads too: its theme colours come from the VS Code theme of the palette's kind.
				Rect text = editor.Editor.TransformToAncestor(studio.View).TransformBounds(new Rect(0, 0, 300, 30));
				double editorContrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect((int)text.X + 40, (int)text.Y + 2, 240, 24));

				Assert.IsTrue(editorContrast >= ThemeTestKit.MinimumContrast, $"{theme}: the text of the editor is at {editorContrast:0.0}:1.");
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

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
					palette.Controller.MoveActive(1, wrap: false);

				WpfTestHost.Flush();

				Assert.IsTrue(studio.View.Palette!.IsOpen, $"{theme}: the palette popup is open.");

				var box = studio.View.Palette.Box;
				var bitmap = ThemeTestKit.Render(box, box.ActualWidth, box.ActualHeight, "workbench-palette", theme);
				double contrast = ThemeTestKit.InkContrast(bitmap, new Int32Rect(4, 4, (int)box.ActualWidth - 8, 24));

				Assert.IsTrue(contrast >= ThemeTestKit.MinimumContrast, $"{theme}: the input of the palette is at {contrast:0.0}:1.");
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

				Assert.IsTrue(menu >= ThemeTestKit.MinimumContrast, $"{theme}: the menu row is at {menu:0.0}:1.");
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});
}
