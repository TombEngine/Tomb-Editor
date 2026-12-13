using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The file and line references of the Compiler Output (owner feedback F97): they are drawn as links, so a click on one goes to the place that it names, the same way the Problems
/// list does, and Enter on its row does the same. The clicks are raised as the input system raises them, with the text area holding the capture of the mouse between the press and
/// the release, as it does for a real press.
/// </summary>
[TestClass]
public class OutputLinkClickTests
{
	private const string EnglishLink = "Line 46 of English.txt";
	private const string EnglishLine = "ERROR: " + EnglishLink + ": The ExtraNG index is out of range";
	private const string ScriptLink = "Line 36 of SCRIPT.TXT";
	private const string ScriptLine = "WARNING: " + ScriptLink + ": The plugin is not known";
	private const string BareLink = "'SCRIPT.TXT'";
	private const string BareLine = "WARNING: General: " + BareLink + " looks like UTF-8";

	private static string Numbered(string name)
		=> string.Concat(Enumerable.Range(1, 60).Select(line => $"{name} {line}\r\n"));

	private static Task<StudioHarness> StartAsync(CapturingLoggerProvider? capture = null)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Numbered("script"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), Numbered("english"));
				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), Numbered("notes"));
			},
			configure: capture is null ? null : services => services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture)));

	// The pane, in a window of its own, with the lines of a build as IrisScript writes them: the file is named apart from the text, and its spelling differs from the one on disk.
	private static (OutputView View, Window Window) ShowPane(StudioHarness studio)
	{
		var output = studio.Services.GetRequiredService<OutputService>();
		var view = new OutputView(studio.Services.GetRequiredService<OutputViewModel>());
		var window = new Window { Content = view, Width = 900, Height = 300, ShowActivated = false };

		window.Show();

		string english = Path.Combine(studio.ScriptFolder, "English.txt");
		string script = Path.Combine(studio.ScriptFolder, "SCRIPT.TXT");

		output.BeginBuild("Build started at 10:00:00");
		output.Append("Parsing script file: SCRIPT.TXT");
		output.Append(new ScriptBuildOutputLine(BareLine, DiagnosticSeverity.Warning, script, null));
		output.Append(new ScriptBuildOutputLine(ScriptLine, DiagnosticSeverity.Warning, script, 36));
		output.Append(new ScriptBuildOutputLine(EnglishLine, DiagnosticSeverity.Error, english, 46));
		output.Append("1 error(s) and 2 warning(s) found");

		window.UpdateLayout();

		return (view, window);
	}

	private static int RowOf(OutputView view, string rowText)
		=> Array.IndexOf(view.Editor.Document.Text.Split('\n'), rowText) + 1;

	// Tells the view where the pointer is: over the character of the text that follows an offset of the row.
	private static void Aim(OutputView view, string rowText, string word, int offset = 3)
	{
		Point place = SurfaceMouse.OverText(view.Editor, RowOf(view, rowText), rowText.IndexOf(word, StringComparison.Ordinal) + 1 + offset);

		view.PointerPosition = _ => place;
	}

	private static string ActiveTitle(DocumentSession documents)
		=> documents.Layout.ActiveTab is { } tab ? DocumentSession.GetTitle(tab) : string.Empty;

	private static bool IsOpen(DocumentSession documents, string title)
		=> documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => DocumentSession.GetTitle(tab) == title);

	private static int TabCount(DocumentSession documents)
		=> documents.Layout.Groups.Sum(static group => group.Tabs.Count);

	// The jump is a task that the click started: the tab opens, then the place is shown.
	private static Task WaitForTabAsync(DocumentSession documents, string title, int line)
		=> WpfTestHost.WaitUntilAsync(
			() => documents.Layout.ActiveTab is { } tab && DocumentSession.GetTitle(tab) == title && DocumentSession.GetView(tab) is { } view && view.Editor.TextArea.Caret.Line == line,
			$"{title} is the active tab, at line {line}");

	[TestMethod]
	public void AClickOnLineOfEnglishTxt_OpensTheFileAtThatLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();

			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Click(view.Editor);

			await WaitForTabAsync(documents, "English.txt", 46);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AClickOnLineOfScriptTxt_OpensTheFileOfAnotherSpellingAtThatLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			var navigation = studio.Services.GetRequiredService<INavigationService>();

			Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Notes.txt"))));

			int tabs = TabCount(documents);

			Aim(view, ScriptLine, ScriptLink);
			SurfaceMouse.Click(view.Editor);

			// The text says SCRIPT.TXT and the disk says Script.txt: the tab of the file is the one that opens, not a second one.
			await WaitForTabAsync(documents, "Script.txt", 36);

			Assert.AreEqual(tabs, TabCount(documents), "The file of another spelling is not opened twice.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AClickOnABareFileName_OpensTheFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			var navigation = studio.Services.GetRequiredService<INavigationService>();

			Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Notes.txt"))));

			Aim(view, BareLine, BareLink);
			SurfaceMouse.Click(view.Editor);

			await WaitForTabAsync(documents, "Script.txt", 1);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void EnterOnARowWithALink_FollowsIt_AndOnAnyOtherRowDoesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string active = ActiveTitle(documents);
			int tabs = TabCount(documents);

			// A row with no link: the key is left alone.
			view.Editor.TextArea.Caret.Line = RowOf(view, "1 error(s) and 2 warning(s) found");

			KeyEventArgs plain = PressEnter(view);

			Assert.IsFalse(plain.Handled);

			await Task.Delay(100);

			Assert.AreEqual(active, ActiveTitle(documents));
			Assert.AreEqual(tabs, TabCount(documents));

			// The row of the caret has the link: Enter goes to its place, wherever in the row the caret is.
			view.Editor.TextArea.Caret.Line = RowOf(view, EnglishLine);
			view.Editor.TextArea.Caret.Column = EnglishLine.Length;

			KeyEventArgs enter = PressEnter(view);

			Assert.IsTrue(enter.Handled);

			await WaitForTabAsync(documents, "English.txt", 46);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AClickThatEndsAfterADragSelection_DoesNotFollowTheLink() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string active = ActiveTitle(documents);
			int tabs = TabCount(documents);
			int row = RowOf(view, EnglishLine);

			// The press and the release are both on the link, and the pointer selected the words between them.
			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Press(view.Editor);
			Aim(view, EnglishLine, EnglishLink, offset: 14);
			view.Editor.Select(view.Editor.Document.GetLineByNumber(row).Offset + "ERROR: Line 46".Length - 6, 6);
			SurfaceMouse.Release(view.Editor);

			await Task.Delay(300);

			Assert.AreEqual(active, ActiveTitle(documents), "A selection is not a click.");
			Assert.AreEqual(tabs, TabCount(documents));

			// A press on the link that is released elsewhere is no click either.
			view.Editor.Select(0, 0);
			SurfaceMouse.Press(view.Editor);
			Aim(view, EnglishLine, "The ExtraNG");
			SurfaceMouse.Release(view.Editor);

			await Task.Delay(300);

			Assert.AreEqual(active, ActiveTitle(documents), "The pointer left the link before the release.");
			Assert.AreEqual(tabs, TabCount(documents));
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void APointerThatLeavesTheDragDistanceAndComesBack_IsADrag_AndFollowsNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();

			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Press(view.Editor);

			// Away from the link, past the drag distance of the system, and back to the same place before the release.
			Aim(view, EnglishLine, "The ExtraNG");
			SurfaceMouse.Move(view.Editor);
			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Move(view.Editor);
			SurfaceMouse.Release(view.Editor);

			// The navigations run in order: when a plain click on another link has arrived, an earlier one would have shown.
			Aim(view, ScriptLine, ScriptLink);
			SurfaceMouse.Click(view.Editor);

			await WaitForTabAsync(documents, "Script.txt", 36);

			Assert.IsFalse(IsOpen(documents, "English.txt"), "A drag that came back to the link is not a click.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void APointerThatStaysWithinTheDragDistance_IsStillAClick() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();

			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Press(view.Editor);

			// A tremor of one pixel.
			Point place = SurfaceMouse.OverText(view.Editor, RowOf(view, EnglishLine), EnglishLine.IndexOf(EnglishLink, StringComparison.Ordinal) + 4);

			view.PointerPosition = _ => new Point(place.X + 1.0, place.Y);
			SurfaceMouse.Move(view.Editor);
			SurfaceMouse.Release(view.Editor);

			await WaitForTabAsync(documents, "English.txt", 46);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AShiftClick_AndADoubleClick_FollowNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();

			// Shift extends a selection, and the second press of a double click selects a word.
			Aim(view, EnglishLine, EnglishLink);
			view.Modifiers = () => ModifierKeys.Shift;
			SurfaceMouse.Click(view.Editor);

			view.Modifiers = () => ModifierKeys.Control;
			SurfaceMouse.Click(view.Editor);

			view.Modifiers = () => ModifierKeys.None;
			SurfaceMouse.Click(view.Editor, clickCount: 2);

			Aim(view, ScriptLine, ScriptLink);
			SurfaceMouse.Click(view.Editor);

			await WaitForTabAsync(documents, "Script.txt", 36);

			Assert.IsFalse(IsOpen(documents, "English.txt"), "Only a plain single click follows a link.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void APaneThatWasClosed_IsNotKeptAliveByTheLinesOfTheService() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		WeakReference pane = ShowAndClosePane(studio);

		for (int i = 0; i < 5 && pane.IsAlive; i++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			WpfTestHost.Flush();
		}

		Assert.IsFalse(pane.IsAlive, "The list of lines belongs to a service that stays: a pane that is made again must not keep the old one.");
	});

	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
	private static WeakReference ShowAndClosePane(StudioHarness studio)
	{
		(OutputView view, Window window) = ShowPane(studio);

		window.Content = null;
		window.Close();
		WpfTestHost.Flush();

		return new WeakReference(view);
	}

	[TestMethod]
	public void TheHandCursor_ShowsOverALinkOnly() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Move(view.Editor);

			Assert.AreEqual(Cursors.Hand, view.Editor.TextArea.TextView.Cursor, "Over the words that name the place.");

			Aim(view, EnglishLine, "The ExtraNG");
			SurfaceMouse.Move(view.Editor);

			Assert.AreNotEqual(Cursors.Hand, view.Editor.TextArea.TextView.Cursor, "Over the rest of the line.");

			Aim(view, "1 error(s) and 2 warning(s) found", "error(s)");
			SurfaceMouse.Move(view.Editor);

			Assert.AreNotEqual(Cursors.Hand, view.Editor.TextArea.TextView.Cursor, "Over a line with no link.");

			Aim(view, BareLine, BareLink);
			SurfaceMouse.Move(view.Editor);

			Assert.AreEqual(Cursors.Hand, view.Editor.TextArea.TextView.Cursor, "Over a bare file name.");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AClickOnAFileThatIsGone_OpensNothing_AndTheNavigationServiceSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		var capture = new CapturingLoggerProvider();

		await using StudioHarness studio = await StartAsync(capture);

		(OutputView view, Window window) = ShowPane(studio);

		try
		{
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string active = ActiveTitle(documents);
			int tabs = TabCount(documents);

			// The build named the file, and the file went before the click.
			File.Delete(Path.Combine(studio.ScriptFolder, "English.txt"));

			Aim(view, EnglishLine, EnglishLink);
			SurfaceMouse.Click(view.Editor);

			await WpfTestHost.WaitUntilAsync(
				() => capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("does not exist", StringComparison.Ordinal)),
				"the navigation service warns about the missing file");

			Assert.AreEqual(active, ActiveTitle(documents));
			Assert.AreEqual(tabs, TabCount(documents));
		}
		finally
		{
			window.Close();
		}
	});

	private static KeyEventArgs PressEnter(OutputView view)
	{
		PresentationSource source = PresentationSource.FromVisual(view) ?? throw new InvalidOperationException("The pane is not shown in a window.");

		var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter)
		{
			RoutedEvent = Keyboard.PreviewKeyDownEvent,
			Source = view.Editor.TextArea
		};

		view.Editor.TextArea.RaiseEvent(args);

		return args;
	}
}
