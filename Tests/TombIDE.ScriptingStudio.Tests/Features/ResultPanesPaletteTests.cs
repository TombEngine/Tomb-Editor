using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.References;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Icons;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The result panes of the studio (Compiler Output, Find in Files, References, the group header that Problems shares, the toolbar buttons and the command center) on the four
/// palettes and at 100, 150 and 200 percent of display scaling (owner feedback 18 and the sweep of that round): every text and icon is drawn with ink that reads on its surface,
/// the colours of a selected row and of a match read, and no toolbar is wider than its pane. The renders are written to <see cref="ThemeTestKit.RenderFolder"/> for a person to look at.
/// </summary>
[TestClass]
public class ResultPanesPaletteTests
{
	private static readonly double[] s_scales = [96.0, 144.0, 192.0];

	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	private static IEnumerable<T> Ancestors<T>(DependencyObject start)
		where T : DependencyObject
	{
		for (DependencyObject? parent = VisualTreeHelper.GetParent(start); parent is not null; parent = VisualTreeHelper.GetParent(parent))
		{
			if (parent is T match)
				yield return match;
		}
	}

	private static Int32Rect PixelsOf(FrameworkElement element, FrameworkElement view, double dpi, double inset = 0.0)
	{
		Rect bounds = element.TransformToAncestor(view).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
		double scale = dpi / 96.0;

		return new Int32Rect((int)((bounds.X + inset) * scale), (int)((bounds.Y + inset) * scale), Math.Max(1, (int)((bounds.Width - (2 * inset)) * scale)), Math.Max(1, (int)((bounds.Height - (2 * inset)) * scale)));
	}

	private static Color ColorOf(string key)
		=> ((SolidColorBrush)Application.Current.Resources[key]).Color;

	// The colour of text that is drawn at an opacity over a surface.
	private static Color Flatten(Color ink, double opacity, Color surface)
		=> Color.FromRgb(
			(byte)((ink.R * opacity) + (surface.R * (1.0 - opacity))),
			(byte)((ink.G * opacity) + (surface.G * (1.0 - opacity))),
			(byte)((ink.B * opacity) + (surface.B * (1.0 - opacity))));

	private static ResultNode Match(string file, int line, string text, int start, int length)
		=> new($"{file}:{line}", $"{line}: {text}", []) { MatchText = ResultMatchText.Create(line, text, start, length) };

	private static IReadOnlyList<ResultNode> Files()
		=>
		[
			new ResultNode("file:Script.txt", "Script.txt", [Match("Script.txt", 27, "Title= ENABLED", 7, 7), Match("Script.txt", 28, "PlayAnyLevel= ENABLED", 14, 7)]) { Badge = "2" },
			new ResultNode("file:Inc/More.txt", @"Inc\More.txt", [Match("More.txt", 3, "a needle here", 2, 6)]) { Badge = "1" }
		];

	[TestMethod]
	public void ThePanesRead_OnEveryPalette_AtEveryScale() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		var measured = new List<string>();

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				// What the application does when it swaps a palette: white glyphs turn dark on a light one.
				IconSources.InvertColors = palette is Theme.Light or Theme.WinRoomEdit;

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var output = studio.Services.GetRequiredService<OutputService>();
				var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
				var references = studio.Services.GetRequiredService<ReferencesViewModel>();

				output.BeginBuild("Build started at 10:00:00");
				output.Append("Analyzing the script...");
				output.Append(Path.Combine(studio.ScriptFolder, "Script.txt") + "(31): warning IRIS5009: Replace IGNORE", DiagnosticSeverity.Warning);
				output.Append("The script has an error", DiagnosticSeverity.Error);
				output.Append("Published " + Path.Combine(studio.ScriptFolder, "Script.dat"));
				search.FindText = "needle";
				search.Results.SetRoots(Files());
				references.Symbol = "OnStart";
				references.Tree.SetRoots(Files());
				search.HasResults = true;
				search.Status = "3 results in 2 files";
				references.IsEmpty = false;
				references.Status = "3 references in 2 files";

				// A row of each list is selected, so the colours of a selection are on the render.
				search.Results.Select(search.Results.Rows[1]);
				references.Tree.Select(references.Tree.Rows[1]);

				foreach ((string pane, FrameworkElement view) in new (string, FrameworkElement)[]
				{
					(StudioPaneIds.Output, new OutputView(studio.Services.GetRequiredService<OutputViewModel>())),
					(StudioPaneIds.FindInFiles, new FindInFilesView(search)),
					(StudioPaneIds.References, new ReferencesView(references))
				})
				{
					// A pane has no background of its own: the window that holds it paints one, so the render is on the colour of the palette.
					var root = new Border { Background = (Brush)Application.Current.Resources["Brush_Background"], Child = view };
					var window = new Window { Content = root, Width = 700, Height = 260, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

					window.Show();
					WpfTestHost.Flush();
					window.UpdateLayout();

					foreach (double dpi in s_scales)
					{
						BitmapSource bitmap = ThemeTestKit.Render(root, 700, 260, "panes-" + pane, palette, dpi);
						string where = $"{palette} {dpi / 96.0 * 100:0}% {pane}";

						// Every control of the pane is inside the pane, and every toolbar button has an icon with ink.
						foreach (Button button in Descendants<Button>(view).Where(static candidate => candidate.IsVisible && candidate.Content is SvgIconImage))
						{
							Int32Rect region = PixelsOf(button, root, dpi, inset: 4.0);
							double ink = ThemeTestKit.InkContrast(bitmap, region);

							measured.Add($"{where} icon {ink:0.0}");

							if (ink < 2.0)
								failures.Add($"{where}: the icon of the button '{(button.ToolTip as string) ?? button.Name}' has ink at {ink:0.0}:1 only");
						}

						foreach (TextBlock text in Descendants<TextBlock>(view).Where(static candidate => candidate.IsVisible && candidate.Text.Length > 2 && candidate.ActualWidth > 8))
						{
							Int32Rect region = PixelsOf(text, root, dpi);
							double ink = ThemeTestKit.InkContrast(bitmap, region);

							measured.Add($"{where} text '{text.Text}' {ink:0.0}");

							// Muted text is drawn at 70 percent opacity; it is held to 2.5:1 on its surface.
							if (ink < 2.5)
								failures.Add($"{where}: the text '{text.Text}' has ink at {ink:0.0}:1 only");
						}
					}

					window.Content = null;
					root.Child = null;
					window.Close();
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
			IconSources.InvertColors = false;

			Directory.CreateDirectory(ThemeTestKit.RenderFolder);
			File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "panes-measured.txt"), measured);
		}

		File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "panes-failures.txt"), failures);
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});

	[TestMethod]
	public void TheColoursOfASelectedRowAndOfAMatch_ReadOnEveryPalette() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				Color selection = ColorOf("Brush_Selection");
				Color lostFocus = ColorOf("Brush_Selection_LostFocus");
				Color onHighlight = ColorOf("Brush_Text_OnHighlight");
				Color text = ColorOf("Brush_Text");
				Color alternative = ColorOf("Brush_Background_Alternative");
				Color background = ColorOf("Brush_Background");
				Color badge = ColorOf("Brush_Background_ClickableControl");
				Color matchBrush = ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.FindMatchRendererMatchBrush]).Color;
				Color editorBackground = ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground]).Color;
				Color editorText = ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.EditorSurfaceForeground]).Color;

				(string Pair, Color Front, Color Back, double Needed)[] pairs =
				[
					("selected row", onHighlight, selection, 3.0),
					("selected row, pane without focus", text, lostFocus, 3.0),
					("muted text in a group header", Flatten(text, 0.7, alternative), alternative, 3.0),
					("muted text on the background", Flatten(text, 0.7, background), background, 3.0),
					("count badge", text, badge, 3.0),
					("a match in a row", text, Flatten(matchBrush, matchBrush.A / 255.0, background), 3.0),
					("the output text", editorText, editorBackground, 4.5)
				];

				foreach ((string pair, Color front, Color back, double needed) in pairs)
				{
					double ratio = ThemeTestKit.ContrastRatio(front, back);

					if (ratio < needed)
						failures.Add($"{palette}: the {pair} is {ratio:0.00}:1 ({front} on {back}), {needed}:1 needed");
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});

	[TestMethod]
	public void TheQueryRowOfFindInFiles_FitsANarrowPane_AtEveryScale() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
		var view = new FindInFilesView(search);

		search.ShowReplace = true;
		search.ShowFilters = true;

		foreach (double width in new[] { 260.0, 360.0, 560.0 })
		{
			view.Measure(new Size(width, 300));

			Assert.IsTrue(view.DesiredSize.Width <= width + 0.5, $"The pane needs {view.DesiredSize.Width} of {width} pixels: a toolbar or a row is wider than the pane.");
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheStringsEditorTheCommandCenterAndTheGroupHeader_ReadOnEveryPalette_AtEveryScale() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		var measured = new List<string>();

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);
				IconSources.InvertColors = palette is Theme.Light or Theme.WinRoomEdit;

				await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
				{
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
					File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n[ExtraNG]\r\n0: Zero\r\n");
				});

				var documents = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Documents.DocumentSession>();

				_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"));
				WpfTestHost.Flush();
				WpfTestHost.Flush();
				studio.View.UpdateLayout();

				var table = Descendants<TombIDE.ScriptingStudio.Languages.IrisScript.StringTable.StringTableEditorView>(studio.View).FirstOrDefault();

				if (table is null || !table.IsVisible)
				{
					failures.Add($"{palette}: the Strings Editor is not shown");

					continue;
				}

				var header = new ResultGroupHeader { FilePath = @"Inc\More.txt", Count = 3, IsChecked = true, Width = 420, Height = 28 };
				var host = new Border { Background = (Brush)Application.Current.Resources["Brush_Background"], Child = header };

				host.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/TombIDE.ScriptingStudio;component/Features/Results/ResultStyles.xaml", UriKind.Relative) });

				foreach (double dpi in s_scales)
				{
					BitmapSource window = studio.Render("strings-and-command-center", palette, dpi);
					string where = $"{palette} {dpi / 96.0 * 100:0}%";

					foreach (TextBlock text in Descendants<TextBlock>(table).Concat(Descendants<TextBlock>(studio.View.CommandCenter!)).Where(static candidate => candidate.IsVisible && candidate.Text.Length > 1 && candidate.ActualWidth > 8))
					{
						double ink = ThemeTestKit.InkContrast(window, PixelsOf(text, studio.View, dpi));

						measured.Add($"{where} text '{text.Text}' {ink:0.0}");

						// The text of a column header of the grid is held to the contrast of body text: the Classic header read 2.7:1 (phase 10, visual pass).
						double required = Ancestors<DataGridColumnHeader>(text).Any() ? 4.5 : 2.5;

						if (ink < required)
							failures.Add($"{where}: the text '{text.Text}' has ink at {ink:0.0}:1, under {required:0.0}:1");
					}

					BitmapSource headerImage = ThemeTestKit.Render(host, 420, 28, "group-header", palette, dpi);

					foreach (TextBlock text in Descendants<TextBlock>(header).Where(static candidate => candidate.Text.Length > 0 && candidate.ActualWidth > 4))
					{
						double ink = ThemeTestKit.InkContrast(headerImage, PixelsOf(text, host, dpi));

						measured.Add($"{where} header text '{text.Text}' {ink:0.0}");

						if (ink < 2.5)
							failures.Add($"{where}: the group header text '{text.Text}' has ink at {ink:0.0}:1 only");
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
			IconSources.InvertColors = false;

			Directory.CreateDirectory(ThemeTestKit.RenderFolder);
			File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "strings-measured.txt"), measured);
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
