using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Compiler Output pane (phase 7, owner feedback 18): a read-only editor that follows the lines of the output, whose error and warning colors are the ones of the editor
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

	private sealed class RecordingShell : IFileShell
	{
		public List<string> Revealed { get; } = [];

		public void OpenContainingFolder(string path)
			=> Revealed.Add(path);

		public void Open(string path)
			=> throw new NotSupportedException();
	}

	[TestMethod]
	public void TheErrorAndWarningColors_AreTheEditorThemeBrushes_AndFollowAChangeOfTheTheme() => WpfTestHost.RunAsync(async () =>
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

	private static Window ShowOffScreen(OutputView view)
	{
		var window = new Window
		{
			Content = view,
			Width = 400,
			Height = 160,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		window.Show();

		return window;
	}

	[TestMethod]
	public void TheLastLine_StaysInSightWhileLinesAreAdded_UntilAutoScrollIsTurnedOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var model = studio.Services.GetRequiredService<OutputViewModel>();
		var view = new OutputView(model);
		Window window = ShowOffScreen(view);

		try
		{
			for (int i = 0; i < 100; i++)
				output.Append("line " + i);

			WpfTestHost.Flush();

			Assert.IsTrue(view.Editor.ExtentHeight > view.Editor.ViewportHeight, "The lines do not fit.");
			Assert.AreEqual(view.Editor.ExtentHeight - view.Editor.ViewportHeight, view.Editor.VerticalOffset, 1.0, "The last line is in sight.");

			// With Auto Scroll off the view stays where the user left it.
			model.AutoScroll = false;
			view.Editor.ScrollToHome();

			for (int i = 0; i < 20; i++)
				output.Append("more " + i);

			WpfTestHost.Flush();

			Assert.AreEqual(0, view.Editor.VerticalOffset, 1.0);
		}
		finally
		{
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

		output.Clear();

		for (int i = 0; i < OutputService.MaxLines; i++)
			output.Append("line " + i);

		Assert.AreEqual(OutputService.MaxLines, output.Lines.Count, "The cap is a safety limit: nothing is dropped below it.");

		// One more line is over the cap: the oldest go in one block, so the document is edited once for them (not once for each row).
		int removals = 0;

		view.Editor.Document.Changed += (_, e) =>
		{
			if (e.RemovalLength > 0)
				removals++;
		};

		output.Append("line " + OutputService.MaxLines);

		Assert.AreEqual(1, removals, "The trim is one change of the document.");
		Assert.AreEqual(OutputService.MaxLines - OutputService.TrimSlack, output.Lines.Count);
		Assert.AreEqual(output.Lines.Count, view.Editor.Document.LineCount, "The oldest rows were cut off the top, so a row is still a line.");
		Assert.AreEqual(string.Join("\n", output.Lines.Select(static line => line.Text)), view.Editor.Document.Text);
		Assert.AreEqual("line " + (OutputService.MaxLines + 1 - output.Lines.Count), output.Lines[0].Text);
		Assert.AreEqual("line " + OutputService.MaxLines, output.Lines[^1].Text);

		output.Clear();

		Assert.AreEqual(string.Empty, view.Editor.Document.Text);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ABuild_ClearsTheEarlierOne_AndStartsWithTheHeaderThatCarriesItsTime() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());

		output.BeginBuild("Build started at 10:00:00");
		output.Append("first");

		CollectionAssert.AreEqual(new[] { "-- Build started at 10:00:00 --", "first" }, output.Lines.Select(static line => line.Text).ToArray());
		Assert.IsTrue(output.Lines[0].IsSeparator);
		Assert.IsFalse(output.Lines[1].IsSeparator);

		output.BeginBuild("Build started at 10:05:00");

		CollectionAssert.AreEqual(new[] { "-- Build started at 10:05:00 --" }, output.Lines.Select(static line => line.Text).ToArray(), "The output belongs to the latest build.");
		Assert.AreEqual("-- Build started at 10:05:00 --", view.Editor.Document.Text);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ATextThatEndsWithALineBreak_IsOneRowLess_ThanTheBlankRowsItHasInside() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());

		output.Append("one\r\n");
		output.Append("two\n");
		output.Append("three\n\n");
		output.Append(string.Empty);

		// The break at the end of a text ends its last row, so a builder that writes "text\n" does not double its spacing; a blank row is an empty text or one more break.
		CollectionAssert.AreEqual(new[] { "one", "two", "three", string.Empty, string.Empty }, output.Lines.Select(static line => line.Text).ToArray());
		Assert.AreEqual("one\ntwo\nthree\n\n", view.Editor.Document.Text);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void Undo_AndRedo_KeepNoHistory_AndNeverChangeTheDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		var window = new Window { Content = view, Width = 600, Height = 300 };

		window.Show();

		try
		{
			output.Append("one");
			output.Append("two");
			output.Append("three");

			Assert.IsFalse(view.Editor.Document.UndoStack.CanUndo, "The document keeps no history: it would hold every line that was ever written.");

			foreach (RoutedCommand command in new[] { ApplicationCommands.Undo, ApplicationCommands.Redo })
			{
				Assert.IsFalse(command.CanExecute(null, view.Editor.TextArea), "AvalonEdit has nothing to undo or redo here.");

				command.Execute(null, view.Editor.TextArea);
			}

			Assert.AreEqual("one\ntwo\nthree", view.Editor.Document.Text, "Row n of the document is still line n of the list.");
			Assert.AreEqual(3, output.Lines.Count);
		}
		finally
		{
			window.Close();
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ACompilerLine_WithItsSourceFile_LinksTheWordsThatNameThePlace_OfAPathWithSpaces() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		string folder = Path.Combine(studio.ScriptFolder, "My Level");

		Directory.CreateDirectory(folder);

		string extra = Path.Combine(folder, "extra.txt");

		File.WriteAllText(extra, "a\r\nb\r\nc\r\n");

		// The line of IrisScript: the text has a bare name, and the place is given apart from it.
		output.Append(new ScriptBuildOutputLine("ERROR: Line 3 of extra.txt: unknown command", DiagnosticSeverity.Error, extra, 3));

		OutputLine line = output.Lines[0];

		Assert.IsNotNull(line.Target);
		Assert.AreEqual(extra, line.Target.DocumentUri.LocalPath, ignoreCase: true);
		Assert.AreEqual(2, line.Target.Position!.Value.Line, "The line of the compiler is one-based; the target is zero-based.");
		Assert.AreEqual("ERROR: ".Length, line.LinkStart);
		Assert.AreEqual("Line 3 of extra.txt".Length, line.LinkLength);
		Assert.IsNotNull(view.GetLinkAt(1, line.LinkStart + 2));
		Assert.IsNull(view.GetLinkAt(1, 3));

		// A path with spaces in the text is given by the builder: it is linked whole.
		output.Append(new ScriptBuildOutputLine($"WARNING: {extra}: odd", DiagnosticSeverity.Warning, extra, 1));

		OutputLine warning = output.Lines[1];

		Assert.AreEqual(extra.Length, warning.LinkLength);
		Assert.AreEqual("WARNING: ".Length, warning.LinkStart);

		// A file that is not there is no link, and the text is not scanned for another.
		output.Append(new ScriptBuildOutputLine("ERROR: Line 1 of gone.txt: x", DiagnosticSeverity.Error, Path.Combine(folder, "gone.txt"), 1));

		Assert.IsFalse(output.Lines[2].HasLink);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ABinaryFile_IsNeverLinkedAsText_AndShowsInItsFolder() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IFileShell>(shell));

		var output = studio.Services.GetRequiredService<OutputService>();
		var model = studio.Services.GetRequiredService<OutputViewModel>();
		string folder = Path.Combine(studio.ScriptFolder, "Engine Folder");

		Directory.CreateDirectory(folder);

		string dat = Path.Combine(folder, "Script.dat");

		File.WriteAllBytes(dat, [0, 1, 2, 3]);

		// What a builder reports as produced: a path with spaces, linked whole, and never opened as text.
		output.Append(new ScriptBuildOutputLine($"Published {dat}", OutputFile: dat));

		OutputLine published = output.Lines[0];

		Assert.IsNull(published.Target, "A binary file is not a document.");
		Assert.AreEqual(dat, published.RevealPath);
		Assert.AreEqual("Published ".Length, published.LinkStart);
		Assert.AreEqual(dat.Length, published.LinkLength);

		// A line of plain text that names a binary file without spaces is the same.
		string tr4 = Path.Combine(studio.ScriptFolder, "level.tr4");

		File.WriteAllBytes(tr4, [0, 1]);
		output.Append($"Wrote {tr4}");

		Assert.IsNull(output.Lines[1].Target);
		Assert.AreEqual(tr4, output.Lines[1].RevealPath, ignoreCase: true);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		int tabs = documents.Layout.Groups.SelectMany(static group => group.Tabs).Count();

		await model.OpenAsync(published);

		CollectionAssert.AreEqual(new[] { dat }, shell.Revealed);
		Assert.AreEqual(tabs, documents.Layout.Groups.SelectMany(static group => group.Tabs).Count(), "No document was opened for the binary file.");
	});

	[TestMethod]
	public void ARelativePath_IsLookedForInTheScriptFolder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();

		output.Append("Script.txt:1: error: something");

		Assert.IsNotNull(output.Lines[0].Target, "The path of the compiler is relative to the script folder, not to the folder of the process.");
		Assert.AreEqual(Path.Combine(studio.ScriptFolder, "Script.txt"), output.Lines[0].Target!.DocumentUri.LocalPath, ignoreCase: true);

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
