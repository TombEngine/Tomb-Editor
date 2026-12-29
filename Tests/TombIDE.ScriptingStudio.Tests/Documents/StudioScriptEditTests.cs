using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.RecycleBin;
using Nickelony.Toolkit.Undo;
using System.IO;
using System.Text;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The edits of script files that the host of the studio makes: one undo step over several files, open and closed ones and ones with unsaved text; all of an edit or nothing of it; and a reason for
/// everything that is in the way.
/// </summary>
[TestClass]
public class StudioScriptEditTests
{
	private const string Script = "[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES, 110\r\n";
	private const string Strings = "[Strings]\r\nCaves\r\n";
	private const string ChangedStrings = "[Strings]\r\nTemple\r\n";
	private const int Many = 40;
	private const int Few = 5;

	static StudioScriptEditTests()
		=> Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

	private static Task<StudioHarness> StartAsync(TRVersion.Game game = TRVersion.Game.TRNG, string main = "Script.txt", params (string File, string Text)[] files)
		=> StartWithAsync(new WatchedFiles(), game, main, files);

	private static Task<StudioHarness> StartWithAsync(WatchedFiles disk, TRVersion.Game game = TRVersion.Game.TRNG, string main = "Script.txt", params (string File, string Text)[] files)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				foreach ((string file, string text) in files.Length > 0 ? files : [("Script.txt", Script), ("English.txt", Strings)])
					File.WriteAllText(PathOf(studio, file), text);

				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), "notes\r\n");
			},
			configure: services => services.AddSingleton<IDocumentFileSystem>(disk)
				.AddSingleton<IRecycleBin>(new DeletingBin())
				.AddSingleton<IMessageBoxService>(new ScriptedMessageBox())
				.AddSingleton<ILogger<ScriptEditing>>(new EditLog()),
			gameVersion: game,
			mainScriptName: main,
			hasLanguageFile: game is TRVersion.Game.TR4 or TRVersion.Game.TRNG);

	private static Task<StudioHarness> StartWithManyAsync(WatchedFiles? disk = null)
		=> StartWithAsync(disk ?? new WatchedFiles(), files: [("Script.txt", Script), ("English.txt", Strings), ("Index.txt", "; index\r\n"), .. Enumerable.Range(0, Many).Select(static index => (NameOf(index), Strings))]);

	private static string NameOf(int index)
		=> $"Text{index:00}.txt";

	private static string PathOf(StudioHarness studio, string file)
		=> Path.Combine(studio.ScriptFolder, file);

	private static string ReadFile(StudioHarness studio, string file)
		=> File.ReadAllText(PathOf(studio, file), Encoding.Latin1);

	private static StudioScripts Scripts(StudioHarness studio)
		=> studio.Services.GetRequiredService<StudioScripts>();

	private static DocumentSession Documents(StudioHarness studio)
		=> studio.Services.GetRequiredService<DocumentSession>();

	private static UndoHistory HistoryOf(StudioHarness studio, string file)
		=> Documents(studio).Undo.GetOrCreateHistory(UriOf(studio, file));

	private static DocumentUri UriOf(StudioHarness studio, string file)
		=> DocumentUri.FromLocalPath(PathOf(studio, file));

	// An extension hears of the first change of Script.txt the way the host tells it, and answers with an edit.
	private static Task<StudioScriptEditReport> AnswerAsync(StudioHarness studio, Func<Task<StudioScriptEditReport>> edit)
	{
		var answer = new TaskCompletionSource<StudioScriptEditReport>();
		bool isAnswered = false;
		var queue = new NoticeQueue<string>(studio.Services.GetRequiredService<IUiDispatcher>(), (_, _) => _ = RunAsync());

		Scripts(studio).Changed += (_, e) =>
		{
			if (Path.GetFileName(e.Path) == "Script.txt")
				queue.Add(e.Path);
		};

		return answer.Task;

		async Task RunAsync()
		{
			if (isAnswered)
				return;

			isAnswered = true;

			try
			{
				answer.SetResult(await edit());
			}
			catch (Exception exception)
			{
				answer.SetException(exception);
			}
		}
	}

	private static async Task CloseAllAsync(StudioHarness studio)
	{
		_ = await Documents(studio).Closer.CloseAllAsync();

		foreach (var kept in Documents(studio).Store.GetSnapshots().ToList())
			_ = await Documents(studio).CloseAsync(kept.DocumentUri);
	}

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string file)
		=> DocumentSession.GetView(await Documents(studio).OpenAsync(PathOf(studio, file), editorId: TextStudioEditor.Id)) ?? throw new AssertFailedException(file + " did not open.");

	private static TextPositionRange At(int line, int from, int to)
		=> new(new TextPosition(line, from), new TextPosition(line, to));

	private static async Task<StudioScriptEditReport> EditAsync(StudioHarness studio, params StudioScriptChange[] changes)
		=> await Scripts(studio).EditAsync(new StudioScriptEdit("Change names", changes));

	private static async Task CheckRefusedAsync(StudioHarness studio, StudioScriptEditProblem problem, int? index, params StudioScriptChange[] changes)
	{
		StudioScriptEditReport report = await EditAsync(studio, changes);

		Assert.AreEqual(problem, report.Problem, report.ToString());
		Assert.AreEqual(index, report.Change, report.ToString());
		Assert.IsFalse(report.IsChanged);
	}

	[TestMethod]
	public void AClosedFile_ACleanOne_AndOneWithUnsavedText_ChangeInOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(files: [("Script.txt", Script), ("English.txt", Strings), ("French.txt", Strings)]);

		await CloseAllAsync(studio);

		ScriptEditorView clean = await OpenAsync(studio, "Script.txt");
		ScriptEditorView typed = await OpenAsync(studio, "English.txt");

		typed.Editor.Document.Insert(typed.Editor.Document.TextLength, "Mine\r\n");

		StudioScriptEditReport report = await EditAsync(
			studio,
			new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"),
			new StudioReplaceText("Script.txt", At(2, 12, 17), "TEMPLE"),
			new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"),
			new StudioSetText("French.txt", "[Strings]\nCaf\u00e9\n"),
			new StudioCreateScript(@"New\German.txt", "[Strings]\n"));

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true }, report);
		Assert.AreEqual("[Level]\r\nName= Temple\r\nLevel= DATA\\TEMPLE, 110\r\n", clean.Editor.Text);
		Assert.AreEqual(clean.Editor.Text, ReadFile(studio, "Script.txt"), "A file without unsaved text is saved.");
		Assert.AreEqual("[Strings]\r\nTemple\r\nMine\r\n", typed.Editor.Text);
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"), "The user decides when the own text is saved.");
		Assert.AreEqual("[Strings]\r\nCaf\u00e9\r\n", ReadFile(studio, "French.txt"), "The file keeps its line ends and its encoding.");
		Assert.AreEqual("[Strings]\r\n", ReadFile(studio, @"New\German.txt"));
		Assert.IsNull(Documents(studio).Layout.FindTab(DocumentUri.FromLocalPath(PathOf(studio, "French.txt"))));

		UndoResult undone = await Documents(studio).Undo.UndoAsync(Documents(studio).Undo.GetOrCreateHistory(DocumentUri.FromLocalPath(PathOf(studio, "English.txt"))));

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone + " " + undone.Exception);
		await WpfTestHost.WaitUntilAsync(() => clean.Editor.Text == Script && typed.Editor.Text == Strings + "Mine\r\n", "the open files are back");
		Assert.AreEqual(Strings, ReadFile(studio, "French.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, @"New\German.txt")));
	});

	[TestMethod]
	public void EveryKindOfScriptIsEdited() => WpfTestHost.RunAsync(async () =>
	{
		await CheckAsync(TRVersion.Game.TR3, "Script.txt", "OPTIONS:\r\n\tGAME: TR3\r\nEND:\r\n", At(1, 7, 10), "TR2", "OPTIONS:\r\n\tGAME: TR2\r\nEND:\r\n");
		await CheckAsync(TRVersion.Game.TR1X, "gameflow.json5", "{\n    \"engine\": 2,\n}\n", At(1, 14, 15), "\u017c", "{\n    \"engine\": \u017c,\n}\n");
		await CheckAsync(TRVersion.Game.TombEngine, "Gameflow.lua", "-- Flow\r\nlocal a = 1\r\n", At(1, 6, 7), "\u017c", "-- Flow\r\nlocal \u017c = 1\r\n");

		static async Task CheckAsync(TRVersion.Game game, string main, string text, TextPositionRange range, string part, string expected)
		{
			await using StudioHarness studio = await StartAsync(game, main, (main, text));

			await CloseAllAsync(studio);

			StudioScriptEditReport report = await EditAsync(studio, new StudioReplaceText(main, range, part));

			Assert.IsTrue(report.IsChanged, $"{game}: {report}");
			Assert.AreEqual(expected, File.ReadAllText(PathOf(studio, main)), game.ToString());
			Assert.IsFalse(Documents(studio).Store.TryGetSnapshot(DocumentUri.FromLocalPath(PathOf(studio, main)), out _), "The studio does not keep the file.");
		}
	});

	[TestMethod]
	public void WhatIsAskedForAlready_ChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StudioScriptEditReport report = await EditAsync(studio, new StudioSetText("English.txt", "[Strings]\nCaves\n"), new StudioReplaceText("Script.txt", At(1, 6, 11), "Caves"));

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None), report);
		Assert.IsFalse(Documents(studio).Undo.GetOrCreateHistory(DocumentUri.FromLocalPath(PathOf(studio, "English.txt"))).CanUndo);
	});

	[TestMethod]
	public void OneChangeThatIsNotPossible_KeepsAllOthersBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		await CloseAllAsync(studio);

		StudioScripts scripts = Scripts(studio);
		var good = new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple");
		long revision = (await scripts.ReadAsync("English.txt"))!.Revision;

		_ = Directory.CreateDirectory(PathOf(studio, ".tools"));
		File.WriteAllText(PathOf(studio, @".tools\Hidden.txt"), "hidden");
		File.WriteAllText(PathOf(studio, "Protected.txt"), "text\r\n");
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoScript, 1, good, new StudioSetText(@"..\Notes.txt", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoScript, 1, good, new StudioSetText(@".tools\Hidden.txt", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoScript, 1, good, new StudioCreateScript("Program.exe", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoScript, 1, good, new StudioRenameScript("English.txt", @"..\English.txt"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.Missing, 1, good, new StudioSetText("Missing.txt", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.Taken, 1, good, new StudioCreateScript("English.txt", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.RequiredByEngine, 0, new StudioRenameScript("Script.txt", "Other.txt"));

		File.SetAttributes(PathOf(studio, "Protected.txt"), FileAttributes.ReadOnly);

		try
		{
			await CheckRefusedAsync(studio, StudioScriptEditProblem.ReadOnly, 1, good, new StudioSetText("Protected.txt", "x"));
		}
		finally
		{
			File.SetAttributes(PathOf(studio, "Protected.txt"), FileAttributes.Normal);
		}

		await CheckRefusedAsync(studio, StudioScriptEditProblem.Changed, 1, good, new StudioSetText("English.txt", "x", revision + 1));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoSuchPlace, 1, good, new StudioReplaceText("English.txt", At(1, 0, 6), "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.NoSuchPlace, 1, good, new StudioReplaceText("English.txt", At(9, 0, 0), "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.Conflict, 1, good, new StudioReplaceText("Script.txt", At(1, 8, 9), "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.Conflict, 1, good, new StudioSetText("SCRIPT.txt", "x"));
		await CheckRefusedAsync(studio, StudioScriptEditProblem.TooLong, 1, good, new StudioSetText("English.txt", new string('x', ScriptFileRules.MaxCharacters + 1)));

		using (new FileStream(PathOf(studio, "English.txt"), FileMode.Open, FileAccess.Read, FileShare.Read))
			await CheckRefusedAsync(studio, StudioScriptEditProblem.Failed, 1, good, new StudioReplaceText("English.txt", At(1, 0, 0), "x"));

		StudioScriptEditReport character = await EditAsync(studio, good, new StudioReplaceText("English.txt", At(1, 0, 0), "w\u0142"));

		Assert.AreEqual(StudioScriptEditProblem.Character, character.Problem);
		Assert.AreEqual("\u0142", character.Detail, "A script of this game cannot hold it.");
		Assert.AreEqual(StudioScriptEditProblem.Character, (await EditAsync(studio, good, new StudioCreateScript("Polish.txt", "\u0142"))).Problem);

		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, "Polish.txt")));
		Assert.AreEqual(0, Documents(studio).Store.GetSnapshots().Count, "No file is kept open.");
	});

	[TestMethod]
	public void ACheckAnswersAsTheEditWould_AndLeavesEverythingAsItIs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(files: [("Script.txt", Script), ("English.txt", Strings), ("Extra.txt", Strings)]);

		await CloseAllAsync(studio);

		ScriptEditorView view = await OpenAsync(studio, "Script.txt");

		view.Editor.Document.Insert(0, "; mine\r\n");

		string typed = view.Editor.Text;
		List<string> told = [];

		Scripts(studio).Changed += (_, e) => told.Add(e.Path);

		StudioScriptChange[] possible = [new StudioSetText("English.txt", ChangedStrings), new StudioSetText("Script.txt", "; other"), new StudioCreateScript(@"Texts\New.txt", "new"), new StudioRenameScript("Extra.txt", "Third.txt")];

		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true }, await CheckAsync(possible));
		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None), await CheckAsync(new StudioSetText("English.txt", Strings)));

		StudioScriptEditReport refused = await CheckAsync(possible[0], new StudioSetText("Missing.txt", "new"));

		Assert.AreEqual((StudioScriptEditProblem.Missing, 1), (refused.Problem, refused.Change));

		// The typing is told once, and nothing of the edits is.
		Assert.IsFalse(told.Exists(static path => Path.GetFileName(path) != "Script.txt"), string.Join(", ", told));
		Assert.AreEqual(typed, view.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(Directory.Exists(PathOf(studio, "Texts")));
		Assert.IsTrue(File.Exists(PathOf(studio, "Extra.txt")));
		CollectionAssert.AreEqual(new[] { "Script.txt" }, Kept(studio), "A file that no tab shows is not kept.");

		Assert.IsTrue((await EditAsync(studio, possible)).IsChanged, "What the check allowed can be done.");

		Task<StudioScriptEditReport> CheckAsync(params StudioScriptChange[] changes)
			=> Scripts(studio).CheckEditAsync(new StudioScriptEdit("Change names", changes));
	});

	[TestMethod]
	public void AnEditThatFailsOnTheWay_IsTakenBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(files: [("Script.txt", Script), ("English.txt", Strings), ("French.txt", Strings)]);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		ScriptEditorView typed = await OpenAsync(studio, "French.txt");

		typed.Editor.Document.Insert(0, "; mine\r\n");

		StudioScriptEdit edit = new(
			"Change names",
			[
				new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"),
				new StudioReplaceText("French.txt", At(2, 0, 5), "Temple"),
				new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"),
				new StudioCreateScript(@"New\Sub\German.txt", "[Strings]\r\n")
			]);
		StudioScriptEditReport report;

		// Another program begins to read the file when everything was checked, and lets nobody write it.
		FileStream? reader = null;

		try
		{
			(report, _) = await studio.Services.GetRequiredService<ScriptEditing>().ApplyAsync(edit, (_, _) => reader ??= ReadAlone(), CancellationToken.None);
		}
		finally
		{
			reader?.Dispose();
		}

		FileStream ReadAlone()
			=> new(PathOf(studio, "English.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);

		Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
		Assert.IsFalse(string.IsNullOrEmpty(report.Detail));
		Assert.AreEqual(Script, open.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.IsFalse(Documents(studio).IsModified(DocumentUri.FromLocalPath(PathOf(studio, "Script.txt"))));
		Assert.AreEqual("; mine\r\n" + Strings, typed.Editor.Text, "The text of the user is not lost.");
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(Directory.Exists(PathOf(studio, "New")));
		Assert.IsFalse(Documents(studio).Store.TryGetSnapshot(DocumentUri.FromLocalPath(PathOf(studio, "English.txt")), out _));

		// The next one is made as if nothing had happened.
		Assert.IsTrue((await EditAsync(studio, new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"))).IsChanged);
		Assert.AreEqual("[Strings]\r\nTemple\r\n", ReadFile(studio, "English.txt"));
	});

	[TestMethod]
	public void AnEditThatAnswersAnUndoOfTheUser_IsAStepOfItsOwn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(files: [("Script.txt", Script), ("English.txt", Strings), ("Index.txt", "; index\r\n")]);

		await CloseAllAsync(studio);
		_ = await OpenAsync(studio, "Script.txt");

		Task<StudioScriptEditReport> answer = Task.FromException<StudioScriptEditReport>(new AssertFailedException("Nobody answered yet."));

		// The undo goes from the last change to the first one, which takes until the answer is there.
		using (Documents(studio).Undo.UndoTracker.BeginGroup("Change names"))
		{
			HistoryOf(studio, "English.txt").Record(UndoEntryFactory.Create("Other files", async _ => await answer.WaitAsync(TimeSpan.FromSeconds(20)), static _ => ValueTask.CompletedTask));
			_ = await Documents(studio).ApplyEditAsync(new WorkspaceEdit([new TextDocumentEdit(UriOf(studio, "Script.txt"), [new TextEdit(At(1, 6, 11), "Temple")])]), saveOpenCleanDocuments: true);
		}

		answer = AnswerAsync(studio, () => EditAsync(studio, new StudioSetText("Index.txt", "; undone\r\n")));

		UndoResult undone = await Documents(studio).Undo.UndoAsync(HistoryOf(studio, "Script.txt"));

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone + " " + undone.Exception);
		Assert.IsTrue((await answer).IsChanged);
		Assert.AreEqual("; undone\r\n", ReadFile(studio, "Index.txt"));
		Assert.IsTrue(HistoryOf(studio, "Index.txt").CanUndo, "The edit has no undo step.");
	});

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public void AnEditThatAnswersAStepOfTheUser_DoesNotJoinIt_AndIsStillAllOrNothing(bool fails) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithManyAsync();

		await CloseAllAsync(studio);
		_ = await OpenAsync(studio, "Script.txt");

		StudioScriptEdit edit = new("Index", [new StudioSetText("Index.txt", "; changed\r\n"), new StudioReplaceText("English.txt", At(1, 0, 5), "Temple")]);
		FileStream? reader = null;
		StudioScriptEditReport report;

		try
		{
			Task<StudioScriptEditReport> answer = AnswerAsync(studio, async () => (await studio.Services.GetRequiredService<ScriptEditing>().ApplyAsync(edit, (_, _) => Hold(), CancellationToken.None)).Report);

			// As a rename of the language does.
			using (Documents(studio).Undo.UndoTracker.BeginGroup("Rename symbol"))
			{
				_ = await Documents(studio).ApplyEditAsync(
					new WorkspaceEdit(
					[
						new TextDocumentEdit(UriOf(studio, "Script.txt"), [new TextEdit(At(1, 6, 11), "Temple")]),
						.. Enumerable.Range(0, Many).Select(index => new TextDocumentEdit(UriOf(studio, NameOf(index)), [new TextEdit(At(1, 0, 5), "Temple")]))
					]),
					saveOpenCleanDocuments: true);
			}

			report = await answer;
		}
		finally
		{
			reader?.Dispose();
		}

		void Hold()
		{
			if (fails)
				reader ??= new FileStream(PathOf(studio, "English.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);
		}

		Assert.AreEqual(fails ? StudioScriptEditProblem.Failed : StudioScriptEditProblem.None, report.Problem, report.ToString());
		Assert.AreEqual(fails ? "; index\r\n" : "; changed\r\n", ReadFile(studio, "Index.txt"));
		Assert.AreEqual(fails ? null : "Index", HistoryOf(studio, "Index.txt").NextUndoDescription);
		Assert.AreEqual("Rename symbol", HistoryOf(studio, "Script.txt").NextUndoDescription);
	});

	[TestMethod]
	public void ANewFileThatAnotherProgramReadsForAMoment_KeepsNothingOfTheEditThere() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");

		Assert.IsTrue((await EditAsync(studio, new StudioReplaceText("Script.txt", At(0, 0, 0), "; before\r\n"))).IsChanged);

		Task<StudioScriptEditReport> edit = EditAsync(studio, new StudioReplaceText("Script.txt", At(2, 6, 11), "Temple"), new StudioCreateScript("New.txt", "; new\r\n"));

		await reader.LetGoAfterAsync(TimeSpan.FromSeconds(2.5));

		StudioScriptEditReport report = await edit;

		Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
		Assert.AreEqual("; before\r\n" + Script, open.Editor.Text);
		Assert.AreEqual(open.Editor.Text, ReadFile(studio, "Script.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")));
		Assert.IsTrue(HistoryOf(studio, "Script.txt").CanUndo, "The steps before the edit can still be undone.");
		CollectionAssert.AreEqual(new[] { "Script.txt" }, Kept(studio));
	});

	[TestMethod]
	public void ANewFileThatAnotherProgramKeeps_IsAllThatStaysOfTheEdit() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk, files: [("Script.txt", Script), ("English.txt", Strings), ("French.txt", Strings)]);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		ScriptEditorView typed = await OpenAsync(studio, "French.txt");

		typed.Editor.Document.Insert(0, "; mine\r\n");

		StudioScriptEditReport report = await EditAsync(
			studio,
			new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"),
			new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"),
			new StudioReplaceText("French.txt", At(2, 0, 5), "Temple"),
			new StudioCreateScript("New.txt", "; new\r\n"));

		Assert.IsTrue(reader.IsReading);
		Assert.AreEqual(StudioScriptEditProblem.Broken, report.Problem, report.ToString());
		Assert.AreEqual(Script, open.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.AreEqual("; mine\r\n" + Strings, typed.Editor.Text);
		Assert.AreEqual(Strings, ReadFile(studio, "French.txt"), "The text of the user is still not saved.");
		CollectionAssert.AreEqual(new[] { "French.txt", "Script.txt" }, Kept(studio), "The user is not asked about a file that no tab shows.");
		Assert.AreEqual("Take back 'Change names'", HistoryOf(studio, "Script.txt").NextUndoDescription, "An undo of it brings the text of the edit again.");
	});

	[TestMethod]
	public void AChangedFileThatAnotherProgramReadsForAMoment_IsTakenBackToo() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithManyAsync(disk);
		using var reader = new OtherProgram(disk, NameOf(0), ChangedStrings);

		await CloseAllAsync(studio);

		StudioScriptEdit edit = new(
			"Change names",
			[
				.. Enumerable.Range(0, Few).Select(static index => new StudioReplaceText(NameOf(index), At(1, 0, 5), "Temple")),
				new StudioCreateScript("New.txt", "; new\r\n")
			]);

		// The new file cannot be made any more when everything was checked, and by then somebody reads the first file that was changed.
		Task<(StudioScriptEditReport Report, IReadOnlyList<string>)> made = studio.Services.GetRequiredService<ScriptEditing>()
			.ApplyAsync(edit, (_, _) => Directory.CreateDirectory(PathOf(studio, "New.txt")), CancellationToken.None);

		await reader.LetGoAfterAsync(TimeSpan.FromSeconds(0.7));

		StudioScriptEditReport report = (await made).Report;

		Assert.AreEqual(string.Empty, string.Join(", ", Enumerable.Range(0, Few).Select(NameOf).Where(file => ReadFile(studio, file) != Strings)));
		Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
		CollectionAssert.AreEqual(Array.Empty<string>(), Kept(studio));
	});

	[TestMethod]
	public void WhatTheUserTypesWhileAnEditIsTakenBack_StaysUnsaved() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		string edited = Script.Replace("Name= Caves", "Name= Temple", StringComparison.Ordinal);
		StudioScriptEditReport report = await FailAsync(studio, reader, Type);

		Assert.AreEqual(StudioScriptEditProblem.Broken, report.Problem, report.ToString());
		Assert.AreEqual("; typed\r\n" + edited, open.Editor.Text);
		Assert.AreEqual(edited, ReadFile(studio, "Script.txt"));
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")), "Nobody reads it any more.");
		CollectionAssert.AreEqual(new[] { "Script.txt" }, Kept(studio));
		Assert.IsTrue(Documents(studio).IsModified(UriOf(studio, "Script.txt")));

		Task Type()
		{
			open.Editor.Document.Insert(0, "; typed\r\n");

			return Task.CompletedTask;
		}
	});

	[TestMethod]
	public void WhatTheUserTypesWhileTheFormerTextIsSaved_IsNotSavedWithIt() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		int tries = 0;

		// The new file cannot be made. When the text of the other one goes back, it cannot be written the first time, and the user types before the next.
		disk.IsRefused = (path, text) => Path.GetFileName(path) == "New.txt" || (text == Script && tries++ == 0 && Type());

		StudioScriptEditReport report = await EditAsync(studio, new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioCreateScript("New.txt", "; new\r\n"));

		Assert.AreEqual(1, tries, "The former text is not written after the user typed.");
		Assert.AreEqual(StudioScriptEditProblem.Broken, report.Problem, report.ToString());
		Assert.AreEqual("; typed\r\n" + Script, open.Editor.Text);
		Assert.IsFalse(ReadFile(studio, "Script.txt").Contains("typed", StringComparison.Ordinal));
		Assert.IsTrue(Documents(studio).IsModified(UriOf(studio, "Script.txt")));

		bool Type()
			=> WpfTestHost.Run(() =>
			{
				open.Editor.Document.Insert(0, "; typed\r\n");

				return true;
			});
	});

	[TestMethod]
	public void WhatTheUserTypesWhileAnEditIsMade_IsNotSavedWithIt() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		string edited = Script.Replace("Name= Caves", "Name= Temple", StringComparison.Ordinal);
		int keys = 0;

		// The closed file is written before the open one is saved.
		disk.Written = (path, _) =>
		{
			if (Path.GetFileName(path) == "English.txt" && keys++ == 0)
				WpfTestHost.Run(() => open.Editor.Document.Insert(0, "; typed\r\n"));
		};

		StudioScriptEditReport report = await EditAsync(studio, new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"));

		Assert.AreEqual(1, keys);
		Assert.AreEqual(new StudioScriptEditReport(StudioScriptEditProblem.None) { IsChanged = true }, report);
		Assert.AreEqual("; typed\r\n" + edited, open.Editor.Text);
		Assert.IsFalse(ReadFile(studio, "Script.txt").Contains("typed", StringComparison.Ordinal));
		Assert.IsTrue(Documents(studio).IsModified(UriOf(studio, "Script.txt")));
		Assert.AreEqual(ChangedStrings, ReadFile(studio, "English.txt"));
	});

	[TestMethod]
	public void AnUndoWhileAnEditIsTakenBack_ChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		UndoResult? undone = null;
		StudioScriptEditReport report = await FailAsync(studio, reader, async () => undone = await Documents(studio).Undo.UndoAsync(HistoryOf(studio, "Script.txt")));

		Assert.AreNotEqual(UndoOutcome.Applied, undone!.Outcome);
		Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
		Assert.AreEqual(Script, open.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")));
	});

	[TestMethod]
	public void WhatAnotherProgramWritesWhileAnEditIsTakenBack_Stays() => WpfTestHost.RunAsync(async () =>
	{
		const string Other = "; another program\r\n";

		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		StudioScriptEditReport report = await FailAsync(studio, reader, () => File.WriteAllTextAsync(PathOf(studio, "English.txt"), Other));

		Assert.AreEqual(StudioScriptEditProblem.Broken, report.Problem, report.ToString());
		Assert.AreEqual(Other, ReadFile(studio, "English.txt"));
		Assert.AreEqual(Script, open.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
		Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")));
		CollectionAssert.AreEqual(new[] { "Script.txt" }, Kept(studio), "The user is not asked about a file that no tab shows.");
	});

	[TestMethod]
	public void AFileThatAnotherProgramChangesDuringAnEdit_IsReadAfterIt() => WpfTestHost.RunAsync(async () =>
	{
		const string Other = "; another program\r\n";

		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		ScriptEditorView strings = await OpenAsync(studio, "English.txt");

		_ = await FailAsync(studio, reader, async () =>
		{
			await File.WriteAllTextAsync(PathOf(studio, "English.txt"), Other);

			// The watcher tells of it long before.
			await Task.Delay(TimeSpan.FromSeconds(1));
			Assert.AreEqual(ChangedStrings, strings.Editor.Text, "The edit is taken back in the text that it left.");
		});

		Assert.AreEqual(Other, ReadFile(studio, "English.txt"));
		Assert.AreEqual(Script, open.Editor.Text);
	});

	[TestMethod]
	public void WhatAnotherProgramWritesIntoTheNewFile_StaysWhenTheStudioCannotLetGoOfIt() => WpfTestHost.RunAsync(async () =>
	{
		const string Other = "; another program\r\n";

		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		var isRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Task<DocumentReloadResult>? read = null;
		StudioScriptEditReport report = await FailAsync(studio, reader, () =>
		{
			Assert.IsTrue(Documents(studio).Store.TryGetSnapshot(UriOf(studio, "New.txt"), out DocumentSnapshot? snapshot));

			// The drive is slow, so the studio is still reading the file when all tries to let go of it are over.
			disk.Reading = path => Path.GetFileName(path) == "New.txt" ? isRead.Task : Task.CompletedTask;
			read = Documents(studio).Store.ReloadAsync(new DocumentReloadRequest(snapshot.Identity));

			reader.Dispose();
			File.WriteAllText(PathOf(studio, "New.txt"), Other);

			return Task.CompletedTask;
		});

		Assert.IsFalse(read!.IsCompleted);
		Assert.AreEqual(StudioScriptEditProblem.Broken, report.Problem, report.ToString());
		Assert.AreEqual(Other, ReadFile(studio, "New.txt"));
		Assert.AreEqual(Script, open.Editor.Text);
		Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));

		isRead.SetResult();
		_ = await read;
	});

	[TestMethod]
	public void ADiscardOfOneTextOnly_KeepsTypingThatTheEditorHoldsBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		DocumentUri uri = UriOf(studio, "Script.txt");

		Assert.IsTrue(Documents(studio).Store.TryGetSnapshot(uri, out DocumentSnapshot? before));

		// The user types in the word that an edit changes at the same moment.
		open.Editor.Document.Insert(Script.IndexOf("Caves", StringComparison.Ordinal), "My ");
		Assert.IsTrue(Documents(studio).Store.Replace(new DocumentReplaceRequest(before.Identity, Script.Replace("Caves", "Temple", StringComparison.Ordinal), before.FileFormat)).Applied);
		await WpfTestHost.WaitUntilAsync(() => open.DocumentView.HasConflict, "the editor holds the typing back");

		Assert.IsFalse(await Documents(studio).DiscardAsync(uri, CancellationToken.None, onlyText: Script));
		Assert.AreEqual(Script.Replace("Caves", "My Caves", StringComparison.Ordinal), open.Editor.Text);
	});

	[TestMethod]
	public void ACloseWhileAnEditIsTakenBack_AsksNothing() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);
		_ = await OpenAsync(studio, "Script.txt");

		Task<bool>? close = null;
		StudioScriptEditReport report = await FailAsync(studio, reader, () =>
		{
			close = studio.Services.GetRequiredService<StudioCloseCoordinator>().CanCloseAsync(CancellationToken.None);

			return Task.CompletedTask;
		});

		Assert.IsTrue(await close!);
		Assert.AreEqual(0, ((ScriptedMessageBox)studio.Provider.GetRequiredService<IMessageBoxService>()).Questions.Count);
		Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
	});

	[TestMethod]
	public void AnEditThatIsTakenBack_IsUnsavedWork_BecauseHalfOfItIsOnTheDisk() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);
		_ = await OpenAsync(studio, "Script.txt");

		var source = studio.Services.GetRequiredService<IStudioUnsavedWorkSource>();

		_ = await FailAsync(studio, reader, () =>
		{
			Assert.AreEqual(ChangedStrings, ReadFile(studio, "English.txt"));
			Assert.IsTrue(source.HasUnsavedWork, "The end of the Windows session would leave half of the edit.");

			return Task.CompletedTask;
		});

		Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
		Assert.IsFalse(source.HasUnsavedWork);
	});

	// Between two of its files no document is unsaved, but only a part of the edit is on the disk.
	[TestMethod]
	public void AnEditIsUnsavedWorkUntilItsEnd() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithAsync(new WatchedFiles());
		var source = studio.Services.GetRequiredService<IStudioUnsavedWorkSource>();

		await CloseAllAsync(studio);
		Assert.IsFalse(source.HasUnsavedWork);

		Task<StudioScriptEditReport> edit = EditAsync(studio, new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"));

		Assert.AreEqual(0, Documents(studio).GetModifiedDocuments().Count);
		Assert.IsTrue(source.HasUnsavedWork);

		Assert.IsTrue((await edit).IsChanged);
		Assert.IsFalse(source.HasUnsavedWork);
	});

	[TestMethod]
	public void AStudioThatStopsWhileAnEditIsTakenBack_LeavesTheFormerTexts() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		StudioHarness studio = await StartWithAsync(disk);
		using var reader = new OtherProgram(disk, "New.txt", string.Empty);

		await CloseAllAsync(studio);
		_ = await OpenAsync(studio, "Script.txt");

		Task<string>? stop = null;
		StudioScriptEditReport report = await FailAsync(studio, reader, () =>
		{
			stop = studio.StopAsync();

			return Task.CompletedTask;
		});
		string root = await stop!;

		try
		{
			Assert.AreEqual(StudioScriptEditProblem.Failed, report.Problem, report.ToString());
			Assert.AreEqual(Script, ReadFile(studio, "Script.txt"));
			Assert.AreEqual(Strings, ReadFile(studio, "English.txt"));
			Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	});

	[TestMethod]
	public void EditsThatWaitWhenTheStudioStops_AreRefused() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness studio = await StartWithManyAsync();

		await CloseAllAsync(studio);

		StudioScripts scripts = Scripts(studio);
		Task<StudioScriptEditReport> first = EditAsync(studio, [.. Enumerable.Range(0, Many).Select(static index => new StudioReplaceText(NameOf(index), At(1, 0, 5), "Temple"))]);
		Task<StudioScriptEditReport> second = EditAsync(studio, new StudioSetText("Index.txt", "; changed\r\n"));
		string root = await studio.StopAsync();

		try
		{
			StudioScriptEditReport[] reports = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));

			Assert.IsTrue(reports[0].IsChanged, "The edit that had begun is made completely: " + reports[0]);
			Assert.IsTrue(Enumerable.Range(0, Many).All(index => ReadFile(studio, NameOf(index)).Contains("Temple", StringComparison.Ordinal)));
			Assert.AreEqual(StudioScriptEditProblem.Closed, reports[1].Problem);
			Assert.AreEqual("; index\r\n", ReadFile(studio, "Index.txt"));
			Assert.AreEqual(StudioScriptEditProblem.Closed, (await scripts.EditAsync(new StudioScriptEdit("Late", [new StudioSetText("Index.txt", "x")]))).Problem);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	});

	// Makes an edit whose new file another program reads, and does something while the studio waits for that program to let go of it.
	private static async Task<StudioScriptEditReport> FailAsync(StudioHarness studio, OtherProgram reader, Func<Task> act)
	{
		var log = (EditLog)studio.Provider.GetRequiredService<ILogger<ScriptEditing>>();
		Task<StudioScriptEditReport> edit = EditAsync(studio, new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioReplaceText("English.txt", At(1, 0, 5), "Temple"), new StudioCreateScript("New.txt", "; new\r\n"));

		await log.Failure.WaitAsync(TimeSpan.FromSeconds(30));
		await act();
		reader.Dispose();

		return await edit;
	}

	[TestMethod]
	public void UndosRightAfterASave_AreMadeInOrder_WhileTheStudioLooksAtTheFileThatItWrote() => WpfTestHost.RunAsync(async () =>
	{
		var disk = new WatchedFiles();
		await using StudioHarness studio = await StartWithAsync(disk);

		await CloseAllAsync(studio);

		ScriptEditorView open = await OpenAsync(studio, "Script.txt");
		var reloads = studio.Services.GetRequiredService<DocumentReloadService>();

		Assert.IsTrue((await EditAsync(studio, new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioCreateScript("New.txt", "; new\r\n"))).IsChanged);
		await WpfTestHost.WaitUntilAsync(() => reloads.HasDispatched(PathOf(studio, "New.txt")) && reloads.HasDispatched(PathOf(studio, "Script.txt")), "the files of the edit were seen");
		await reloads.LastPass;

		ScriptEditorView created = await OpenAsync(studio, "New.txt");

		created.Editor.Document.Insert(0, "; typed\r\n");
		Assert.IsTrue((await Documents(studio).SaveAsync(UriOf(studio, "New.txt"))).Succeeded);

		var isLooking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var goesOn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		// The first look is the one that the watcher asks for.
		disk.Reading = path => Path.GetFileName(path) == "New.txt" && isLooking.TrySetResult() ? goesOn.Task : Task.CompletedTask;
		await isLooking.Task.WaitAsync(TimeSpan.FromSeconds(30));

		Task<UndoResult> first = Documents(studio).Undo.UndoAsync(HistoryOf(studio, "New.txt")).AsTask();
		Task<UndoResult> second = Documents(studio).Undo.UndoAsync(HistoryOf(studio, "New.txt")).AsTask();
		UndoResult[] undone = await Task.WhenAll(first, second);

		Assert.AreEqual(UndoOutcome.Applied, undone[0].Outcome, undone[0] + " " + undone[0].Exception);
		Assert.AreEqual(UndoOutcome.Applied, undone[1].Outcome, undone[1] + " " + undone[1].Exception);
		Assert.IsFalse(File.Exists(PathOf(studio, "New.txt")));
		await WpfTestHost.WaitUntilAsync(() => open.Editor.Text == Script, "the edit is undone");

		goesOn.SetResult();
		await reloads.LastPass;

		UndoResult redone = await Documents(studio).Undo.RedoAsync(HistoryOf(studio, "Script.txt"));

		Assert.AreEqual(UndoOutcome.Applied, redone.Outcome, redone + " " + redone.Exception);
		Assert.IsTrue(File.Exists(PathOf(studio, "New.txt")));
	});

	private static string[] Kept(StudioHarness studio)
		=> [.. Documents(studio).Store.GetSnapshots().Select(static snapshot => Path.GetFileName(snapshot.DocumentUri.LocalPath)!).Order(StringComparer.Ordinal)];

	[TestMethod]
	public void AFileIsRenamed_AndItsTabFollows_ButNotWithUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(files: [("Script.txt", Script), ("English.txt", Strings), ("Extra.txt", Strings)]);

		ScriptEditorView view = await OpenAsync(studio, "Extra.txt");

		view.Editor.Document.Insert(0, "; mine\r\n");
		await CheckRefusedAsync(studio, StudioScriptEditProblem.Unsaved, 0, new StudioRenameScript("Extra.txt", @"Texts\Extra.txt"));
		Assert.IsFalse(Directory.Exists(PathOf(studio, "Texts")));

		Assert.IsTrue((await Documents(studio).SaveAsync(view.DocumentUri!)).Succeeded);
		Assert.IsTrue((await EditAsync(studio, new StudioRenameScript("Extra.txt", @"Texts\Extra.txt"), new StudioReplaceText("Script.txt", At(0, 0, 0), "; moved\r\n"))).IsChanged);
		Assert.IsFalse(File.Exists(PathOf(studio, "Extra.txt")));
		Assert.AreEqual("; mine\r\n" + Strings, ReadFile(studio, @"Texts\Extra.txt"));
		Assert.IsNotNull(Documents(studio).Layout.FindTab(DocumentUri.FromLocalPath(PathOf(studio, @"Texts\Extra.txt"))));
	});

	[TestMethod]
	public void TheNoticesOfAnEditNameWhoMadeIt_UntilTheTextIsAnother() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		await CloseAllAsync(studio);

		StudioScripts scripts = Scripts(studio);
		object origin = new();
		List<(string File, object? Origin)> told = [];

		scripts.Changed += (_, e) => told.Add((Path.GetFileName(e.Path), e.Origin));

		ScriptEditorView view = await OpenAsync(studio, "Script.txt");
		StudioScriptEdit edit = new("Rename", [new StudioReplaceText("Script.txt", At(1, 6, 11), "Temple"), new StudioReplaceText("English.txt", At(1, 0, 5), "Temple")]) { Origin = origin };

		Assert.IsTrue((await scripts.EditAsync(edit)).IsChanged);
		await WpfTestHost.WaitUntilAsync(() => told.Count >= 2, "both files were told");

		// The watcher of the folder sees the written file too, which is no other change.
		await Task.Delay(1500);
		CollectionAssert.AreEquivalent(new[] { "English.txt", "Script.txt" }, told.Select(static notice => notice.File).Distinct().ToArray());
		Assert.IsTrue(told.All(notice => ReferenceEquals(notice.Origin, origin)));

		told.Clear();
		view.Editor.Document.Insert(0, "; mine\r\n");
		File.WriteAllText(PathOf(studio, "English.txt"), Strings);
		await WpfTestHost.WaitUntilAsync(() => told.Count >= 2, "both files were told again");
		Assert.IsTrue(told.All(static notice => notice.Origin is null));
	});

	// Tells when an edit fails, before anything is taken back.
	private sealed class EditLog : ILogger<ScriptEditing>
	{
		private readonly TaskCompletionSource _failure = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task Failure => _failure.Task;

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			=> _ = _failure.TrySetResult();
	}

	// The disk of the studio, which can refuse to write a file or be slow to read it, and tells of each one that it has written before the studio hears of it.
	private sealed class WatchedFiles() : DocumentFileSystemDecorator(new LocalDocumentFileSystem())
	{
		public Func<string, string, bool>? IsRefused { get; set; }

		public Action<string, string>? Written { get; set; }

		/// <summary>Is asked before a file is read or looked at, which waits for the answer.</summary>
		public Func<string, Task>? Reading { get; set; }

		public override async Task<FileReadResult> ReadAsync(string path, CancellationToken cancellationToken = default)
		{
			await (Reading?.Invoke(path) ?? Task.CompletedTask).ConfigureAwait(false);

			return await Inner.ReadAsync(path, cancellationToken).ConfigureAwait(false);
		}

		public override async Task<FileStamp> CaptureStampAsync(string path, CancellationToken cancellationToken = default)
		{
			await (Reading?.Invoke(path) ?? Task.CompletedTask).ConfigureAwait(false);

			return await Inner.CaptureStampAsync(path, cancellationToken).ConfigureAwait(false);
		}

		public override async Task<FileWriteResult> WriteAsync(string path, ReadOnlyMemory<byte> content, FileStamp expectedStamp, CancellationToken cancellationToken = default)
		{
			string text = Encoding.Latin1.GetString(content.Span);

			if (IsRefused?.Invoke(path, text) == true)
				return new FileWriteResult(FileWriteOutcome.WriteFailed);

			FileWriteResult result = await Inner.WriteAsync(path, content, expectedStamp, cancellationToken).ConfigureAwait(false);

			if (result.Outcome == FileWriteOutcome.Replaced)
				Written?.Invoke(path, text);

			return result;
		}
	}

	// Another program, such as a virus scanner: it opens a file as soon as the studio has written a text into it, and lets nobody write or delete it.
	private sealed class OtherProgram : IDisposable
	{
		private readonly TaskCompletionSource _begun = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private FileStream? _stream;

		public OtherProgram(WatchedFiles disk, string file, string text)
			=> disk.Written = (path, written) =>
			{
				if (_begun.Task.IsCompleted || Path.GetFileName(path) != file || written != text)
					return;

				_stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
				_begun.SetResult();
			};

		public Task Begun => _begun.Task.WaitAsync(TimeSpan.FromSeconds(30));

		public bool IsReading => _stream is { CanRead: true };

		public async Task LetGoAfterAsync(TimeSpan time)
		{
			await Begun;
			await Task.Delay(time);
			Dispose();
		}

		public void Dispose()
			=> _stream?.Dispose();
	}

	// Wine has no recycle bin, which takes what an undo deletes.
	private sealed class DeletingBin : IRecycleBin
	{
		public bool CanRecycle(string path)
			=> true;

		public void Move(string path)
			=> File.Delete(path);
	}
}
