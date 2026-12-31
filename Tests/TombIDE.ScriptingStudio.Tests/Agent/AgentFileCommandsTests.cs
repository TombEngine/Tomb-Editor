using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text.Json;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The commands that let an agent write the script folder without a review: a write is one undo step and is saved, except into the unsaved text of the user; a write that
/// cannot be placed changes no file; a new file and a rename are one undo step each; a file the engine needs keeps its name; a path outside the script folder is refused; and the
/// API reference is the library that the Lua project lists.
/// </summary>
[TestClass]
public class AgentFileCommandsTests
{
	private const string Level = "a\r\nb\r\nc\r\n";

	private static Task<StudioHarness> StartAsync(IRecycleBin? bin = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.txt"), Level);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Other.txt"), Level);
				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), "notes\r\n");
			},
			configure: services =>
			{
				if (bin is not null)
					services.AddSingleton(bin);
			});

	private static Task<CommandRunResult> RunAsync(StudioHarness studio, string id, object? arguments = null)
		=> studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id, arguments is null ? null : JsonSerializer.SerializeToElement(arguments)));

	private static DocumentUri UriOf(StudioHarness studio, string name)
		=> DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, name));

	[TestMethod]
	public void AChange_IsWrittenAtOnce_AsOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Level.txt");

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.ApplyChange, new { edits = new[] { new { path = "Level.txt", oldText = "b\nc", newText = "B\nC" } } });

		Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
		Assert.AreEqual("a\r\nB\r\nC\r\n", File.ReadAllText(path), "The edit written with line feeds lands in the CRLF file, and the file is saved.");

		WrittenFile written = result.ReadValue<WriteResult>()!.Files.Single();

		Assert.IsTrue(written.Changed && written.IsSaved);
		Assert.AreEqual(1, written.Hunks.Single().Line);

		EditorTab tab = documents.Layout.FindTab(UriOf(studio, "Level.txt"))!;
		ScriptEditorView view = DocumentSession.GetView(tab)!;

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == Level, "one undo step takes the change back");
	});

	[TestMethod]
	public void AChangeThatCannotBePlaced_ChangesNoFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.ApplyChange, new
		{
			edits = new[] { new { path = "Level.txt", oldText = "a", newText = "A" }, new { path = "Other.txt", oldText = "missing", newText = "X" } }
		});

		Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome);
		StringAssert.Contains(result.Message, "Other.txt");
		Assert.AreEqual(Level, File.ReadAllText(Path.Combine(studio.ScriptFolder, "Level.txt")), "The file whose edit could be placed is not written alone.");
	});

	[TestMethod]
	public void TheUnsavedTextOfTheUser_IsNeverWritten_AndTheChangeJoinsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Level.txt");
		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(path))!;

		view.Editor.Document.Insert(0, "typed ");

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.WriteFile, new { path = "Level.txt", text = "typed a\nb\nC\n" });

		Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
		Assert.IsFalse(result.ReadValue<WriteResult>()!.Files.Single().IsSaved);
		Assert.AreEqual("typed a\r\nb\r\nC\r\n", view.Editor.Text);
		Assert.IsTrue(documents.IsModified(UriOf(studio, "Level.txt")));
		Assert.AreEqual(Level, File.ReadAllText(path), "The file on the disk still holds what the user saved last.");
	});

	[TestMethod]
	public void TypingBetweenTheReadAndTheApply_RefusesTheWrite_AndKeepsTheTyping() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var writer = studio.Services.GetRequiredService<AgentDocumentWriter>();
		string path = Path.Combine(studio.ScriptFolder, "Level.txt");
		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(path))!;

		// The new text is made from the text that was read; the user types right after that read, before the edit is applied.
		var write = new DocumentWrite(path, current =>
		{
			view.Editor.Document.Insert(0, "typed ");

			return current.Replace("c", "C", StringComparison.Ordinal);
		});

		CommandUnavailableException refused = await Assert.ThrowsExceptionAsync<CommandUnavailableException>(() => writer.WriteAsync([write], "Agent: Write", CancellationToken.None));

		StringAssert.Contains(refused.Message, "again and retry");
		Assert.AreEqual("typed " + Level, view.Editor.Text, "The edit made for the older text does not land inside the typing.");
		Assert.AreEqual(Level, File.ReadAllText(path), "Nothing was written.");
	});

	[TestMethod]
	public void EntriesWhoseNameStartsWithADot_AreNotWritten() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		string settings = Path.Combine(studio.ScriptFolder, ".luarc.json");

		File.WriteAllText(settings, "{}\n");

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.WriteFile, new { path = ".luarc.json", text = "{ \"workspace.library\": [] }" })).Outcome);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.CreateFile, new { path = ".tide/state.json", text = "{}" })).Outcome);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.RenameFile, new { path = "Level.txt", newPath = ".hidden/Level.txt" })).Outcome);
		Assert.AreEqual("{}\n", File.ReadAllText(settings));
		Assert.IsFalse(Directory.Exists(Path.Combine(studio.ScriptFolder, ".hidden")));
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Level.txt")));
	});

	[TestMethod]
	public void ANewFile_IsCreatedWithItsFolders_AndOneUndoStepTakesItBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Levels", "New.txt");

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.CreateFile, new { path = "Levels/New.txt", text = "x\ny" });

		Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
		Assert.AreEqual("x\r\ny", File.ReadAllText(path), "A new file has the line terminators of a new file of the studio.");
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.CreateFile, new { path = "Levels/New.txt" })).Outcome, "A file that exists is not created again.");

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(DocumentUri.FromLocalPath(path)));

		await WpfTestHost.WaitUntilAsync(() => !File.Exists(path), "the undo step deletes the new file");
	});

	[TestMethod]
	public void AFileTheEngineNeeds_KeepsItsName_AndAnotherFileIsRenamed() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		CommandRunResult required = await RunAsync(studio, AgentCommandIds.RenameFile, new { path = "Script.txt", newPath = "Main.txt" });
		CommandRunResult renamed = await RunAsync(studio, AgentCommandIds.RenameFile, new { path = "Level.txt", newPath = "Levels/Old.txt" });

		Assert.AreEqual(CommandRunOutcome.Unavailable, required.Outcome);
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt")));
		Assert.AreEqual(CommandRunOutcome.Completed, renamed.Outcome, renamed.Message);
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Level.txt")));
		Assert.AreEqual(Level, File.ReadAllText(Path.Combine(studio.ScriptFolder, "Levels", "Old.txt")));
	});

	[TestMethod]
	public void ADeletedFile_GoesToTheRecycleBin_AndItsTabCloses_WithoutAQuestion() => WpfTestHost.RunAsync(async () =>
	{
		var bin = new RecordingBin();

		await using StudioHarness studio = await StartAsync(bin);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Level.txt");

		_ = await documents.OpenAsync(path);

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.DeleteFile, new { path = "Level.txt" });

		Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
		Assert.AreEqual("Level.txt", result.ReadValue<DeleteFileResult>()!.Path);
		CollectionAssert.AreEqual(new[] { path }, bin.Moved);
		Assert.IsNull(documents.Layout.FindTab(UriOf(studio, "Level.txt")));
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.DeleteFile, new { path = "Level.txt" })).Outcome, "It is gone.");
	});

	[TestMethod]
	public void AFileThatTheUserWouldBeAskedAbout_IsNotDeleted() => WpfTestHost.RunAsync(async () =>
	{
		var bin = new RecordingBin();

		await using StudioHarness studio = await StartAsync(bin);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.txt")))!;

		view.Editor.Document.Insert(0, "typed ");
		File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{}\n");
		_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Levels"));

		await RefusedAsync("Script.txt", "engine needs");
		await RefusedAsync("Level.txt", "unsaved text");
		await RefusedAsync(".luarc.json", "starts with a dot");
		await RefusedAsync("Levels", "a folder is not deleted");

		bin.Available = false;

		await RefusedAsync("Other.txt", "no recycle bin");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(studio, AgentCommandIds.DeleteFile, new { path = "../Notes.txt" })).Outcome);
		Assert.AreEqual(0, bin.Moved.Count);

		async Task RefusedAsync(string path, string reason)
		{
			CommandRunResult result = await RunAsync(studio, AgentCommandIds.DeleteFile, new { path });

			Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome, path);
			StringAssert.Contains(result.Message, reason);
		}
	});

	[TestMethod]
	public void APathOutsideTheScriptFolder_IsRefused() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		CommandRunResult result = await RunAsync(studio, AgentCommandIds.WriteFile, new { path = "../Notes.txt", text = "taken" });

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome);
		Assert.AreEqual("notes\r\n", File.ReadAllText(Path.Combine(studio.Root, "Notes.txt")));
	});

	[TestMethod]
	public void TheApiReference_IsTheLibraryThatTheLuaProjectLists() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ \"workspace.library\": [ \".API\" ] }\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".API"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".API", "Sound.lua"), "-- TEN 1.7 API\r\n\r\n---Stop sound effect.\r\nfunction Sound.StopSound(soundID) end\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.lua"), "function OnStart() end\r\n");
			},
			configure: static services => services.AddSingleton(new LuaServerOverride(static binding => new LuaModuleTests.ProbeProvider(binding.BindingRoot))),
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

		ApiListResult list = (await RunAsync(studio, AgentCommandIds.ListApi)).ReadValue<ApiListResult>()!;
		ApiSearchAnswer found = (await RunAsync(studio, AgentCommandIds.SearchApi, new { text = "stopsound" })).ReadValue<ApiSearchAnswer>()!;

		Assert.AreEqual("Sound", list.Modules.Single().Name);
		Assert.AreEqual("-- TEN 1.7 API", list.Modules.Single().Header);
		Assert.AreEqual("---Stop sound effect.\nfunction Sound.StopSound(soundID) end", found.Matches.Single().Text);
	});

	[TestMethod]
	public void AProjectWhoseScriptsReadNoApiStubs_HasNoApiReference() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.ListApi)).Outcome);
	});

	[TestMethod]
	public void AFileIsReadInPagesFromTheDisk_WithoutOpeningATab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		ReadFileResult first = (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Level.txt", maxLines = 2 })).ReadValue<ReadFileResult>()!;
		ReadFileResult rest = (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Level.txt", startLine = first.NextLine })).ReadValue<ReadFileResult>()!;

		Assert.AreEqual("a\r\nb\r\n", first.Text, "A page is the text as the file holds it, line terminators included.");
		Assert.AreEqual((0, 2, 4, (int?)2), (first.StartLine, first.LineCount, first.TotalLines, first.NextLine));
		Assert.AreEqual("c\r\n", rest.Text);
		Assert.IsNull(rest.NextLine);
		Assert.IsFalse(first.IsOpen || first.IsUnsaved);
		Assert.IsNull(first.Version);
		Assert.AreEqual(first.Fingerprint, rest.Fingerprint, "The fingerprint is the one of the whole text.");
		Assert.IsNull(documents.Layout.FindTab(UriOf(studio, "Level.txt")), "Reading opens no tab.");
	});

	[TestMethod]
	public void AClosedWindows1252FileIsReadAsTheStudioOpensIt_WithTheFingerprintOfAWrite() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		// 0xE9 is e-acute in Windows-1252, the code page of IrisScript and GameFlow scripts, and no valid UTF-8.
		File.WriteAllBytes(Path.Combine(studio.ScriptFolder, "Strings.txt"), [(byte)'C', (byte)'a', (byte)'f', 0xE9, (byte)'\r', (byte)'\n']);

		ReadFileResult read = (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Strings.txt" })).ReadValue<ReadFileResult>()!;

		Assert.AreEqual("Caf\u00E9\r\n", read.Text, "The text is decoded as the studio opens the file, not as UTF-8.");
		Assert.IsFalse(read.IsOpen);

		CommandRunResult same = await RunAsync(studio, AgentCommandIds.WriteFile, new { path = "Strings.txt", text = read.Text });
		WrittenFile written = same.ReadValue<WriteResult>()!.Files.Single();

		Assert.AreEqual(CommandRunOutcome.Completed, same.Outcome, same.Message);
		Assert.IsFalse(written.Changed, "The text read is the text the opened document has.");
		Assert.AreEqual(read.Fingerprint, written.Fingerprint, "files.read answers the fingerprint that a write answers for the same text.");

		CommandRunResult changed = await RunAsync(studio, AgentCommandIds.ApplyChange, new { edits = new[] { new { path = "Strings.txt", oldText = "Caf\u00E9", newText = "Caf\u00E9s" } } });

		Assert.AreEqual(CommandRunOutcome.Completed, changed.Outcome, "Old text copied from the page is found in the document: " + changed.Message);
	});

	[TestMethod]
	public void AnOpenFileIsReadWithTheUnsavedTypingOfTheUser_AndItsEditorStaysAsItIs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Level.txt");
		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(path))!;

		view.Editor.Document.Insert(0, "typed ");
		view.Editor.CaretOffset = 3;

		ReadFileResult read = (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Level.txt" })).ReadValue<ReadFileResult>()!;

		Assert.AreEqual("typed " + Level, read.Text);
		Assert.IsTrue(read.IsOpen && read.IsUnsaved);
		Assert.IsNotNull(read.Version);
		Assert.AreEqual(3, view.Editor.CaretOffset, "The caret of the user stays where it was.");
		Assert.AreEqual(Level, File.ReadAllText(path), "Reading saves nothing.");
	});

	[TestMethod]
	public void AMissingFileAHiddenEntryAPathOutsideAndABadPageAreRefused() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{}\n");

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Missing.txt" })).Outcome);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = ".luarc.json" })).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "../Notes.txt" })).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Level.txt", startLine = -1 })).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(studio, AgentCommandIds.ReadFile, new { path = "Level.txt", maxLines = 2001 })).Outcome);
	});

	private sealed class RecordingBin : IRecycleBin
	{
		public List<string> Moved { get; } = [];

		public bool Available { get; set; } = true;

		public bool CanRecycle(string path)
			=> Available;

		public void Move(string path)
		{
			Moved.Add(path);
			File.Delete(path);
		}
	}
}
