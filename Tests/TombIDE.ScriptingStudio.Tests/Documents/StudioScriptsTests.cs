using ICSharpCode.AvalonEdit.Folding;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The script files as the host of the studio gets them: which files they are in each kind of script, their text with what the user has typed, what the user works in, and what is told of them.
/// </summary>
[TestClass]
public class StudioScriptsTests
{
	private const string Script = "[Level]\r\nName= Caves\r\n";

	static StudioScriptsTests()
		=> Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

	private static Task<StudioHarness> StartAsync(TRVersion.Game game, string main, params (string File, string Text)[] files)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				foreach ((string file, string text) in files)
				{
					string path = Path.Combine(studio.ScriptFolder, file);

					_ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
					File.WriteAllText(path, text);
				}

				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), "notes\r\n");
			},
			gameVersion: game,
			mainScriptName: main,
			hasLanguageFile: game is TRVersion.Game.TR4 or TRVersion.Game.TRNG);

	private static Task<StudioHarness> StartClassicAsync()
		=> StartAsync(TRVersion.Game.TRNG, "Script.txt", ("Script.txt", Script), ("English.txt", "[Strings]\r\nCaves\r\n"));

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string file)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, file);

		return DocumentSession.GetView(await documents.OpenAsync(path, editorId: TextStudioEditor.Id)) ?? throw new AssertFailedException(file + " did not open.");
	}

	[TestMethod]
	public void TheFilesOfEachKindOfScriptAreFound_WithoutTheOnesOfTheToolsAndTheEngine() => WpfTestHost.RunAsync(async () =>
	{
		await CheckAsync(TRVersion.Game.TRNG, "Script.txt", ["English.txt", "Script.txt", @"Sub\More.txt"], ["Script.dat", @".tools\Hidden.txt"]);
		await CheckAsync(TRVersion.Game.TR3, "Script.txt", ["Script.txt"], ["Picture.png"]);
		await CheckAsync(TRVersion.Game.TR1X, "gameflow.json5", ["gameflow.json5", "strings.json5"], ["Notes.md"]);
		await CheckAsync(TRVersion.Game.TombEngine, "Gameflow.lua", ["Gameflow.lua", @"Levels\Jungle.lua", "Strings.lua"], [@"Engine\Core.lua", @".API\Stub.lua", "Picture.png"]);

		static async Task CheckAsync(TRVersion.Game game, string main, string[] scripts, string[] others)
		{
			await using StudioHarness studio = await StartAsync(game, main, [.. scripts.Concat(others).Select(static file => (file, "text\r\n"))]);

			IReadOnlyList<StudioScriptFile> files = await studio.Services.GetRequiredService<StudioScripts>().GetFilesAsync();

			CollectionAssert.AreEqual(scripts, files.Select(file => Path.GetRelativePath(studio.ScriptFolder, file.Path)).ToArray(), game.ToString());
			Assert.IsTrue(files.All(static file => file.LanguageId.Length > 0 && !file.HasUnsavedChanges), game.ToString());
		}
	});

	[TestMethod]
	public void TheTextHasWhatTheUserTyped_AndANumberThatFollowsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		StudioScriptText closed = (await scripts.ReadAsync("English.txt"))!;
		ScriptEditorView view = await OpenAsync(studio, "English.txt");
		StudioScriptText open = (await scripts.ReadAsync(Path.Combine(studio.ScriptFolder, "ENGLISH.txt")))!;

		Assert.AreEqual("[Strings]\r\nCaves\r\n", closed.Text);
		Assert.IsFalse(closed.File.IsOpen);
		Assert.AreEqual(closed.Text, open.Text);
		Assert.AreEqual(closed.Revision, open.Revision, "The text is the same, open or not.");
		Assert.IsTrue(open.File is { IsOpen: true, HasUnsavedChanges: false });

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "Temple\r\n");

		StudioScriptText typed = (await scripts.ReadAsync("English.txt"))!;

		Assert.AreEqual("[Strings]\r\nCaves\r\nTemple\r\n", typed.Text);
		Assert.IsTrue(typed.File.HasUnsavedChanges);
		Assert.AreNotEqual(open.Revision, typed.Revision);
		Assert.AreEqual("[Strings]\r\nCaves\r\n", File.ReadAllText(Path.Combine(studio.ScriptFolder, "English.txt")), "Reading saves nothing.");
	});

	[TestMethod]
	public void AFileOutsideTheScriptFolder_AndOneOfATool_IsNeitherReadNorShown() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		string hidden = Path.Combine(studio.ScriptFolder, ".tools", "Hidden.txt");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(hidden)!);
		File.WriteAllText(hidden, "hidden");

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string[] paths = [Path.Combine(studio.Root, "Notes.txt"), @"..\Notes.txt", hidden, "Missing.txt", string.Empty, "a|b\0"];

		foreach (string path in paths)
		{
			Assert.IsNull(await scripts.ReadAsync(path), path);
			Assert.IsFalse(await scripts.ShowAsync(path, null), path);
		}

		// The user can open such a file, which makes it no script.
		Assert.IsNotNull(await documents.OpenAsync(paths[0]));
		Assert.IsNull(scripts.GetActive());
	});

	[TestMethod]
	public void AFileThatAnotherProgramHolds_IsNotTakenForAMissingOne() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();

		using (new FileStream(Path.Combine(studio.ScriptFolder, "English.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => scripts.ReadAsync("English.txt"));

		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Long.txt"), new string('x', ScriptFileRules.MaxCharacters + 1));
		_ = await Assert.ThrowsExceptionAsync<IOException>(() => scripts.ReadAsync("Long.txt"));
		Assert.IsNotNull(await scripts.ReadAsync("English.txt"));
		Assert.IsNull(await scripts.ReadAsync("Missing.txt"));
	});

	[TestMethod]
	public void ASaveIsOfTheEditOnlyWhenTheEditMadeIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = await OpenAsync(studio, "Script.txt");
		object origin = new();
		List<(string File, object? Origin)> saved = [];

		scripts.Saved += (_, e) => saved.Add((Path.GetFileName(e.Path), e.Origin));
		view.Editor.Document.Insert(0, "; mine\r\n");

		StudioScriptEditReport report = await scripts.EditAsync(new StudioScriptEdit("Rename", [Replace("Script.txt", 2, 6), Replace("English.txt", 1, 0)]) { Origin = origin });

		Assert.IsTrue(report.IsChanged, report.ToString());
		CollectionAssert.AreEqual(new (string, object?)[] { ("English.txt", origin) }, saved, "The user decides when the own text is saved.");

		saved.Clear();
		Assert.IsTrue((await documents.SaveAsync(view.DocumentUri!)).Succeeded);
		CollectionAssert.AreEqual(new (string, object?)[] { ("Script.txt", null) }, saved, "What the user typed is saved with the edit.");

		// A file that no tab shows is still saved by the program when the user renames something in it.
		saved.Clear();

		var rename = new TextDocumentEdit(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "English.txt")), [new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 6)), "Palace")]);

		Assert.IsTrue((await documents.ApplyEditAsync(new WorkspaceEdit([rename]), "Rename symbol", saveOpenCleanDocuments: true)).Succeeded);
		CollectionAssert.AreEqual(new (string, object?)[] { ("English.txt", null) }, saved, "The edit before is over.");

		static StudioReplaceText Replace(string file, int line, int from)
			=> new(file, new TextPositionRange(new TextPosition(line, from), new TextPosition(line, from + 5)), "Temple");
	});

	[TestMethod]
	public void APlaceIsShown_AndIsWhereTheUserIsThen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		var range = new TextPositionRange(new TextPosition(1, 6), new TextPosition(1, 11));

		Assert.IsTrue(await scripts.ShowAsync("Script.txt", range));

		StudioActiveScript active = scripts.GetActive()!;

		Assert.AreEqual(Path.Combine(studio.ScriptFolder, "Script.txt"), active.File.Path, ignoreCase: true);
		Assert.AreEqual(range, active.Selection);

		// Without a place, the file comes to the front as the user left it.
		_ = await OpenAsync(studio, "English.txt");
		Assert.IsTrue(await scripts.ShowAsync("Script.txt", null));
		Assert.AreEqual(range, scripts.GetActive()!.Selection);
	});

	[TestMethod]
	public void WhatTheUserDoesIsTold() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		List<string> told = [];

		scripts.Changed += (_, e) => told.Add("changed " + Path.GetFileName(e.Path));
		scripts.Saved += (_, e) => told.Add("saved " + Path.GetFileName(e.Path));
		scripts.OpenFilesChanged += (_, _) => told.Add("open files");
		scripts.ActiveChanged += (_, _) => told.Add("active");

		ScriptEditorView view = await OpenAsync(studio, "English.txt");

		await WpfTestHost.WaitUntilAsync(() => told.Contains("open files") && told.Contains("active"), "the open file was told");

		view.Editor.CaretOffset = 4;
		told.Clear();
		view.Editor.CaretOffset = 6;
		CollectionAssert.AreEqual(new[] { "active" }, told.Distinct().ToArray());

		told.Clear();
		view.Editor.Document.Insert(view.Editor.Document.TextLength, "Temple\r\n");
		await WpfTestHost.WaitUntilAsync(() => told.Contains("changed English.txt"), "the typing was told");

		told.Clear();
		Assert.IsTrue((await documents.SaveAsync(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "English.txt")))).Succeeded);
		CollectionAssert.Contains(told, "saved English.txt");

		told.Clear();
		_ = await documents.Closer.CloseAllAsync();
		await WpfTestHost.WaitUntilAsync(() => told.Contains("open files") && scripts.GetActive() is null, "the closed file was told");
	});

	[TestMethod]
	public void ALineIsShown_AndTheCaretStays() => WpfTestHost.RunAsync(async () =>
	{
		string text = Script + string.Concat(Enumerable.Range(0, 400).Select(static line => $"; line {line}\r\n"));

		await using StudioHarness studio = await StartAsync(TRVersion.Game.TRNG, "Script.txt", ("Script.txt", text), ("English.txt", "[Strings]\r\nCaves\r\n"));

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		ScriptEditorView view = await OpenAsync(studio, "Script.txt");

		view.Editor.Select(1, 3);
		view.Editor.CaretOffset = 4;

		(int Caret, int Start, int Length) before = (view.Editor.CaretOffset, view.Editor.SelectionStart, view.Editor.SelectionLength);
		var folds = (FoldingManager)view.Editor.TextArea.TextView.Services.GetService(typeof(FoldingManager))!;
		FoldingSection fold = folds.CreateFolding(view.Editor.Document.GetLineByNumber(200).Offset, view.Editor.Document.GetLineByNumber(260).EndOffset);

		fold.IsFolded = true;

		// The first line of a fold can be seen, and one inside of it cannot.
		Assert.IsTrue(await scripts.ShowLineAsync("Script.txt", 199));
		CheckIsSeen(200);
		Assert.IsTrue(fold.IsFolded);
		Assert.IsTrue(await scripts.ShowLineAsync("Script.txt", 249));
		CheckIsSeen(250);
		Assert.IsFalse(fold.IsFolded);

		Assert.IsTrue(await scripts.ShowLineAsync("Script.txt", 5000));
		CheckIsSeen(view.Editor.Document.LineCount);
		Assert.IsFalse(await scripts.ShowLineAsync(@"..\Notes.txt", 1));

		void CheckIsSeen(int line)
		{
			view.UpdateLayout();

			var texts = view.Editor.TextArea.TextView;
			double top = texts.GetVisualTopByDocumentLine(line);

			Assert.IsTrue(top >= view.Editor.VerticalOffset && top < view.Editor.VerticalOffset + view.Editor.ViewportHeight, $"line {line}: {top}, {view.Editor.VerticalOffset} + {view.Editor.ViewportHeight}");
			Assert.AreEqual(before, (view.Editor.CaretOffset, view.Editor.SelectionStart, view.Editor.SelectionLength));
		}
	});

	[TestMethod]
	public void TheCaretAndTheLinesOnTheScreenAreKnown() => WpfTestHost.RunAsync(async () =>
	{
		string text = Script + string.Concat(Enumerable.Range(0, 400).Select(static line => $"; line {line}\r\n"));

		await using StudioHarness studio = await StartAsync(TRVersion.Game.TRNG, "Script.txt", ("Script.txt", text), ("English.txt", "[Strings]\r\nCaves\r\n"));

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		ScriptEditorView view = await OpenAsync(studio, "Script.txt");

		// The user can select from the end to the start.
		view.Editor.Select(2, 5);
		view.Editor.TextArea.Caret.Offset = 2;

		StudioActiveScript active = scripts.GetActive()!;

		Assert.AreEqual((new TextPosition(0, 2), new TextPosition(0, 2), new TextPosition(0, 7)), (active.Caret, active.Selection!.Value.Start, active.Selection.Value.End));
		view.Editor.TextArea.Caret.Offset = 7;
		Assert.AreEqual(new TextPosition(0, 7), scripts.GetActive()!.Caret);

		(int first, int last) = await ShowAsync(0);

		Assert.AreEqual(0, first);
		Assert.IsTrue(last is > 1 and < 300, $"The last line is {last}.");

		(int laterFirst, int laterLast) = await ShowAsync(299);

		Assert.IsTrue(laterFirst > last && laterFirst <= 299 && laterLast >= 299 && laterLast - laterFirst < last + 3, $"{laterFirst} to {laterLast}");
		Assert.AreEqual(new TextPosition(0, 7), scripts.GetActive()!.Caret, "To scroll moves no caret.");

		(_, int end) = await ShowAsync(5000);

		Assert.AreEqual(view.Editor.Document.LineCount - 1, end);

		// A tab behind another one is not the active one.
		_ = await OpenAsync(studio, "English.txt");
		view.UpdateLayout();
		Assert.AreEqual("English.txt", Path.GetFileName(scripts.GetActive()!.File.Path));

		async Task<(int First, int Last)> ShowAsync(int line)
		{
			Assert.IsTrue(await scripts.ShowLineAsync("Script.txt", line));
			view.UpdateLayout();

			return scripts.GetActive()!.VisibleLines ?? throw new AssertFailedException("The editor is not on the screen.");
		}
	});

	[TestMethod]
	public void AFileThatAnotherProgramWritesIsTold_WhetherItIsOpenOrNot() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartClassicAsync();

		var scripts = studio.Services.GetRequiredService<StudioScripts>();
		List<string> told = [];

		scripts.Changed += (_, e) => told.Add(Path.GetFileName(e.Path));

		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.dat"), "data");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nTemple\r\n");
		await WpfTestHost.WaitUntilAsync(() => told.Contains("English.txt"), "the closed file was told");

		_ = await OpenAsync(studio, "Script.txt");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Level]\r\n");
		await WpfTestHost.WaitUntilAsync(() => told.Contains("Script.txt"), "the open file was told");

		Assert.IsFalse(told.Contains("Script.dat"));
		Assert.AreEqual("[Level]\r\n", (await scripts.ReadAsync("Script.txt"))!.Text);
	});
}
