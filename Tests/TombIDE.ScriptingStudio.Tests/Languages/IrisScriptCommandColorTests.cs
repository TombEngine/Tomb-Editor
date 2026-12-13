using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.IrisScript.Features;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The commands of a TRNG script in the editor of the studio (owner item F100): a command that TRNG added (NEW) has its own color, apart from
/// a command of the classic TR4 script (OLD). The colors come from the semantic tokens of the language service, which the studio feeds with the
/// documents of the editors.
/// </summary>
[TestClass]
public class IrisScriptCommandColorTests
{
	// VS15 gave the old commands MediumAquamarine and the new ones SpringGreen.
	private const string OldCommandColor = "#66CDAA";
	private const string NewCommandColor = "#00FF7F";
	private const string ScriptText = "[Options]\r\nLoadSave= ENABLED\r\nSnow= SNOW_ALL_OUTSIDE\r\n[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nCustomize= CUST_KEEP_LARA_HP, 5\r\n";

	[TestMethod]
	public void ANewCommandOfATrngScript_HasItsOwnColor_ApartFromAnOldCommand() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
			},
			gameVersion: TRVersion.Game.TRNG);

		// VS15 gave the old commands MediumAquamarine and the new ones SpringGreen.
		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = DocumentSession.GetView(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)
			?? throw new AssertFailedException("The script is open in an editor.");

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "Snow") == "#00FF7F", "the new command Snow= to take the color of the new commands (the tokens of the language service reach the editor)");

		Assert.AreEqual("#00FF7F", ColorAt(view, "Customize"), "a second new command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "LoadSave"), "an old command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "Name"), "a second old command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "Level="), "a third old command");
	});

	[TestMethod]
	public void SeveralFastEdits_AreOneReparse_BecauseTheSessionPublishesAfterTheTypingPauses() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = ActiveView(studio);

		// The grammar gives LoadSave= its color at once; only the tokens of the language service color Snow=, so this wait is for them.
		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "Snow") == NewCommandColor, "the first semantic tokens to reach the editor");

		var source = view.Features?.SemanticTokens as IrisScriptSemanticTokensSource ?? throw new AssertFailedException("The script has the token source of the IrisScript language.");
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var gate = new object();
		long firstPublished = long.MaxValue;
		int publications = 0;
		int reports = 0;

		void NotePublication(object? sender, AttachedDocumentChangedEventArgs e)
		{
			if (e.Kind != AttachedDocumentChangeKind.ContentChanged)
				return;

			lock (gate)
			{
				firstPublished = Math.Min(firstPublished, e.Snapshot.Version);
				publications++;
			}
		}

		// A report of the text before the edits (a late one) has an older version and is not counted.
		void NoteReport(object? sender, SemanticTokensChangedEventArgs e)
		{
			lock (gate)
			{
				if (e.Version is { } version && version >= firstPublished)
					reports++;
			}
		}

		documents.Coordinator.AttachedDocumentChanged += NotePublication;
		source.SemanticTokensChanged += NoteReport;

		// LoadSave= is typed over letter by letter, all within the 300 ms that the session waits for the typing to pause before it publishes the text.
		int offset = view.Editor.Text.IndexOf("LoadSave", StringComparison.Ordinal);
		string[] steps = ["S", "Sn", "Sno", "Snow"];

		for (int i = 0; i < steps.Length; i++)
			view.Editor.Document.Replace(offset, i == 0 ? "LoadSave".Length : steps[i - 1].Length, steps[i]);

		await WpfTestHost.WaitUntilAsync(() => ColorAtOffset(view, offset) == NewCommandColor, "the color of the typed command Snow= to follow the edits");

		source.SemanticTokensChanged -= NoteReport;
		documents.Coordinator.AttachedDocumentChanged -= NotePublication;

		lock (gate)
		{
			Assert.AreEqual(1, publications, "The session published the four edits once.");
			Assert.AreEqual(1, reports, "The four edits were one reparse of the document.");
		}
	});

	[TestMethod]
	public void TheColor_FollowsAnEdit() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = ActiveView(studio);

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "Snow") == NewCommandColor, "the first semantic tokens to reach the editor");

		int offset = view.Editor.Text.IndexOf("LoadSave", StringComparison.Ordinal);
		var clock = Stopwatch.StartNew();

		view.Editor.Document.Replace(offset, "LoadSave".Length, "Snow");

		// The path is the 300 ms publish debounce of the session plus the parse; the ceiling is far above that, so a loaded machine does not fail it.
		await WpfTestHost.WaitUntilAsync(() => ColorAtOffset(view, offset) == NewCommandColor, "the color of the typed command Snow= to follow the edit", timeoutMilliseconds: 2000);

		Assert.IsTrue(clock.Elapsed < TimeSpan.FromSeconds(2), $"The color followed the edit in {clock.ElapsedMilliseconds} ms.");
	});

	[TestMethod]
	public void AnEditThatMakesACommandNew_ChangesItsColor_AndClosingTheTabReleasesTheText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartTrngAsync(messages);

		await studio.ShowThemeAsync("tombide.vs15");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab ?? throw new AssertFailedException("The script is the active tab.");
		ScriptEditorView view = ActiveView(studio);

		// The grammar gives LoadSave= its color at once; only the tokens of the language service color Snow=, so this wait is for them.
		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "Snow") == NewCommandColor, "the first semantic tokens to reach the editor");

		Assert.AreEqual(OldCommandColor, ColorAt(view, "LoadSave"), "An old command.");

		var source = view.Features?.SemanticTokens as IrisScriptSemanticTokensSource ?? throw new AssertFailedException("The script has the token source of the IrisScript language.");

		Assert.AreEqual(1, source.OpenDocumentCount, "The open script is held by the language service.");

		// Snow= takes the place of the old command LoadSave=.
		int offset = view.Editor.Text.IndexOf("LoadSave", StringComparison.Ordinal);

		view.Editor.Document.Replace(offset, "LoadSave".Length, "Snow");

		await WpfTestHost.WaitUntilAsync(() => ColorAtOffset(view, offset) == NewCommandColor, "the edited line to take the color of the new commands");

		DocumentUri uri = view.DocumentUri ?? throw new AssertFailedException("The view shows a document.");

		_ = await documents.Closer.CloseAsync(tab);

		await WpfTestHost.WaitUntilAsync(() => source.OpenDocumentCount == 0, "the open buffers of the language service to be empty after the tab closed");

		Assert.AreEqual(0, source.GetSemanticTokens(uri).Tokens.Count, "The tokens of the closed document went with it.");
	});

	[TestMethod]
	public void ALuaDocument_StaysOutOfTheIrisScriptSync() => WpfTestHost.RunAsync(async () =>
	{
		var servers = new List<LuaModuleTests.ProbeProvider>();

		await using StudioHarness studio = await MixedWorkspaceTests.StartAsync(TestProfiles.IrisScriptAndLua, servers);

		(ScriptEditorView script, ScriptEditorView lua) = await MixedWorkspaceTests.OpenBothAsync(studio);

		var source = script.Features?.SemanticTokens as IrisScriptSemanticTokensSource ?? throw new AssertFailedException("The script has the token source of the IrisScript language.");

		Assert.AreEqual(1, source.OpenDocumentCount, "Only the script is held; the Lua file is not.");

		DocumentUri scriptUri = script.DocumentUri ?? throw new AssertFailedException("The script view shows a document.");
		DocumentUri luaUri = lua.DocumentUri ?? throw new AssertFailedException("The Lua view shows a document.");
		long? before = source.GetSemanticTokens(scriptUri).Version;

		lua.Editor.Document.Insert(0, "-- typed\r\n");
		script.Editor.Document.Insert(0, "; typed\r\n");

		await WpfTestHost.WaitUntilAsync(() => source.GetSemanticTokens(scriptUri).Version != before, "the typed script to reach the language service");

		Assert.AreEqual(1, source.OpenDocumentCount, "Typing into the Lua file does not add it either.");
		Assert.AreEqual(0, source.GetSemanticTokens(luaUri).Tokens.Count, "No tokens were made for the Lua text.");
	});

	private static Task<StudioHarness> StartTrngAsync(ScriptedMessageBox? messages = null)
		=> StudioHarness.StartAsync(
			seed: static harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
			},
			configure: services =>
			{
				if (messages is not null)
					_ = services.AddSingleton<IMessageBoxService>(messages);
			},
			gameVersion: TRVersion.Game.TRNG);

	private static ScriptEditorView ActiveView(StudioHarness studio)
		=> DocumentSession.GetView(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)
			?? throw new AssertFailedException("The script is open in an editor.");

	internal static string ColorAt(ScriptEditorView view, string piece)
	{
		int offset = view.Editor.Text.IndexOf(piece, StringComparison.Ordinal);

		return offset < 0 ? "missing" : ColorAtOffset(view, offset);
	}

	private static string ColorAtOffset(ScriptEditorView view, int offset)
	{
		DocumentLine line = view.Editor.Document.GetLineByOffset(offset);
		int column = offset - line.Offset;

		view.Editor.UpdateLayout();

		if (view.Editor.TextArea.TextView.GetVisualLine(line.LineNumber) is not { } visualLine)
			return "none";

		foreach (VisualLineElement element in visualLine.Elements)
		{
			if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
				return element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";
		}

		return "none";
	}
}
