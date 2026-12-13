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
using TombIDE.ScriptingStudio.Languages.IrisScript;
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
	public void ABurstOfEdits_ReparsesOnce() => WpfTestHost.RunAsync(async () =>
	{
		// The delay is long against the 100 ms or so that the editor takes to publish an edit, so the four edits below, each made after the previous one was published, fall into one hold.
		await using StudioHarness studio = await StartTrngAsync(options: new IrisScriptSyncOptions(TimeSpan.FromMilliseconds(600)));

		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = ActiveView(studio);

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "LoadSave") == OldCommandColor, "the first tokens to reach the editor");

		var source = (IrisScriptSemanticTokensSource)view.Features!.SemanticTokens!;
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		int reports = 0;
		int published = 0;

		void CountReport(object? sender, SemanticTokensChangedEventArgs e)
			=> Interlocked.Increment(ref reports);

		void CountChange(object? sender, AttachedDocumentChangedEventArgs e)
		{
			if (e.Kind == AttachedDocumentChangeKind.ContentChanged)
				Interlocked.Increment(ref published);
		}

		source.SemanticTokensChanged += CountReport;
		documents.Coordinator.AttachedDocumentChanged += CountChange;

		// LoadSave= is typed over letter by letter, the way a keyboard does it: each edit reaches the synchronizer on its own, as the editor publishes it to the store.
		int offset = view.Editor.Text.IndexOf("LoadSave", StringComparison.Ordinal);
		string[] steps = ["S", "Sn", "Sno", "Snow"];

		for (int i = 0; i < steps.Length; i++)
		{
			view.Editor.Document.Replace(offset, i == 0 ? "LoadSave".Length : steps[i - 1].Length, steps[i]);

			int expected = i + 1;

			await WpfTestHost.WaitUntilAsync(() => Volatile.Read(ref published) >= expected, "the store to publish the edit to the synchronizer");
		}

		await WpfTestHost.WaitUntilAsync(() => ColorAtOffset(view, offset) == NewCommandColor, "the color of the typed command Snow= to follow the edits");

		source.SemanticTokensChanged -= CountReport;
		documents.Coordinator.AttachedDocumentChanged -= CountChange;

		Assert.AreEqual(1, Volatile.Read(ref reports), "The four edits were one reparse of the document.");
	});

	[TestMethod]
	public void TheColor_FollowsAnEdit_WithinTheHundredsOfMillisecondsThatTheOwnerAsked() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = ActiveView(studio);

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "LoadSave") == OldCommandColor, "the first tokens to reach the editor");

		var source = (IrisScriptSemanticTokensSource)view.Features!.SemanticTokens!;
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var clock = new Stopwatch();
		long publishedAt = -1;
		long reportedAt = -1;

		void NotePublished(object? sender, AttachedDocumentChangedEventArgs e)
		{
			if (e.Kind == AttachedDocumentChangeKind.ContentChanged)
				Interlocked.CompareExchange(ref publishedAt, clock.ElapsedMilliseconds, -1);
		}

		void NoteReport(object? sender, SemanticTokensChangedEventArgs e)
			=> Interlocked.CompareExchange(ref reportedAt, clock.ElapsedMilliseconds, -1);

		documents.Coordinator.AttachedDocumentChanged += NotePublished;
		source.SemanticTokensChanged += NoteReport;

		int offset = view.Editor.Text.IndexOf("LoadSave", StringComparison.Ordinal);

		clock.Start();
		view.Editor.Document.Replace(offset, "LoadSave".Length, "Snow");

		await WpfTestHost.WaitUntilAsync(() => ColorAtOffset(view, offset) == NewCommandColor, "the color of the typed command Snow= to follow the edit");

		documents.Coordinator.AttachedDocumentChanged -= NotePublished;
		source.SemanticTokensChanged -= NoteReport;

		long held = Volatile.Read(ref reportedAt) - Volatile.Read(ref publishedAt);

		Assert.IsTrue(publishedAt >= 0 && reportedAt >= publishedAt, "The edit was published and then reported.");
		Assert.IsTrue(held < 300, $"From the publication of the edit to its tokens {held} ms went by; the owner asked for the color to follow within 300 ms.");
		Assert.IsTrue(IrisScriptModule.DefaultSettleDelay < TimeSpan.FromMilliseconds(300));
	});

	[TestMethod]
	public void AnEditThatMakesACommandNew_ChangesItsColor_AndClosingTheTabReleasesTheText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartTrngAsync(messages);

		await studio.ShowThemeAsync("tombide.vs15");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;
		ScriptEditorView view = ActiveView(studio);

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "LoadSave") == OldCommandColor, "LoadSave= to have the color of the old commands");

		var source = (IrisScriptSemanticTokensSource)view.Features!.SemanticTokens!;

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

		var source = (IrisScriptSemanticTokensSource)script.Features!.SemanticTokens!;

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

	private static Task<StudioHarness> StartTrngAsync(ScriptedMessageBox? messages = null, IrisScriptSyncOptions? options = null)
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

				if (options is not null)
					_ = services.AddSingleton(options);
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
