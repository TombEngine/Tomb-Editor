using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Compiler Output pane (phase 7, owner feedback 18): a read-only editor that follows the lines of the output, whose error and warning colours are the ones of the editor
/// theme and follow it when the theme changes, with file links, a separator for every build and a toolbar.
/// </summary>
[TestClass]
public class OutputViewTests
{
	private static Brush? ForegroundOf(OutputView view, int lineNumber)
	{
		view.UpdateLayout();

		TextView textView = view.Editor.TextArea.TextView;

		textView.EnsureVisualLines();

		VisualLine visualLine = textView.GetVisualLine(lineNumber)!;

		return visualLine.Elements[0].TextRunProperties.ForegroundBrush;
	}

	private static Color ColorOf(Brush? brush)
		=> ((SolidColorBrush)brush!).Color;

	[TestMethod]
	public void TheErrorAndWarningColours_AreTheEditorThemeBrushes_AndFollowAChangeOfTheTheme() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		var window = new Window { Content = view, Width = 600, Height = 300 };

		window.Show();

		output.Append("plain");
		output.Append("an error", DiagnosticSeverity.Error);
		output.Append("a warning", DiagnosticSeverity.Warning);

		var error = (SolidColorBrush)Application.Current.FindResource(EditorResourceKeys.DiagnosticsRendererErrorBrush);
		var warning = (SolidColorBrush)Application.Current.FindResource(EditorResourceKeys.DiagnosticsRendererWarningBrush);

		Assert.AreEqual(error.Color, ColorOf(ForegroundOf(view, 2)), "An error line has the colour of the squiggle of an error.");
		Assert.AreEqual(warning.Color, ColorOf(ForegroundOf(view, 3)));
		Assert.AreNotEqual(error.Color, ColorOf(ForegroundOf(view, 1)), "A plain line keeps the text colour of the editor.");

		// A theme writes its own brush into the application resources, and the line follows it after the redraw that a palette change asks for.
		Application.Current.Resources[EditorResourceKeys.DiagnosticsRendererErrorBrush] = new SolidColorBrush(Colors.HotPink);

		try
		{
			view.Editor.TextArea.TextView.Redraw();

			Assert.AreEqual(Colors.HotPink, ColorOf(ForegroundOf(view, 2)));
		}
		finally
		{
			Application.Current.Resources[EditorResourceKeys.DiagnosticsRendererErrorBrush] = error;
			window.Close();
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheDocument_FollowsTheLines_TheCap_TheLineBreaks_AndTheClear() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());

		output.Append("one");
		output.Append("two\r\nthree");
		output.Append(string.Empty);
		output.Append("five");

		Assert.AreEqual(5, output.Lines.Count, "A text with a line break is one line of the list for each row.");
		Assert.AreEqual("one\ntwo\nthree\n\nfive", view.Editor.Document.Text);

		for (int i = 0; i < OutputService.MaxLines; i++)
			output.Append("line " + i);

		Assert.AreEqual(OutputService.MaxLines, output.Lines.Count);
		Assert.AreEqual(OutputService.MaxLines, view.Editor.Document.LineCount, "The oldest rows were cut off the top, so a row is still a line.");
		Assert.AreEqual("line 0", view.Editor.Document.GetText(view.Editor.Document.Lines[0].Offset, view.Editor.Document.Lines[0].Length));

		output.Clear();

		Assert.AreEqual(string.Empty, view.Editor.Document.Text);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ABuild_StartsWithASeparatorThatCarriesItsTime_AndTheEarlierBuildStaysAbove() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();

		output.BeginSection("Build started at 10:00:00");
		output.Append("first");
		output.BeginSection("Build started at 10:05:00");

		CollectionAssert.AreEqual(
			new[] { "-- Build started at 10:00:00 --", "first", string.Empty, "-- Build started at 10:05:00 --" },
			output.Lines.Select(static line => line.Text).ToArray());
		Assert.IsTrue(output.Lines[0].IsSeparator);
		Assert.IsFalse(output.Lines[1].IsSeparator);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void AFileLink_IsKnownByItsPlaceInTheRow_AndAClickOutsideItIsNone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		output.Append($"Published {script}");

		OutputLine line = output.Lines[0];

		Assert.IsNotNull(line.Target);
		Assert.AreEqual("Published ".Length, line.LinkStart);
		Assert.IsNotNull(view.GetLinkAt(1, line.LinkStart + 2), "A column inside the link.");
		Assert.IsNull(view.GetLinkAt(1, 3), "A column before the link.");
		Assert.IsNull(view.GetLinkAt(2, 1), "A row that does not exist.");

		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheOutput_TakesTheFontOfTheEditors() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var model = studio.Services.GetRequiredService<OutputViewModel>();
		var view = new OutputView(model);
		var window = new Window { Content = view, Width = 600, Height = 300 };

		window.Show();

		try
		{
			Assert.AreEqual(model.FontFamily.Source, view.Editor.FontFamily.Source);
			Assert.AreEqual(model.FontSize, view.Editor.FontSize);
		}
		finally
		{
			window.Close();
		}

		await Task.CompletedTask;
	});
}
