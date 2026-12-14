using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// Following the files on disk (plan T47f): a clean document reloads, a document with unsaved text asks what should win (and waits for the main
/// window), <c>.tide</c> is never reported, and the language bindings are told what changed.
/// </summary>
[TestClass]
public class ReloadTests
{
	private const int ReloadFromDisk = 0;
	private const int KeepMine = 1;
	private const int DecideLater = 2;

	// A write that replaces a file leaves it missing for a moment; a test that polls the file reads it again.
	private static string? TryRead(string path)
	{
		try
		{
			return File.ReadAllText(path);
		}
		catch (IOException)
		{
			return null;
		}
	}

	private static async Task<(EditorTab Tab, string Path)> OpenOtherAsync(StudioHarness studio, string text = "other file\r\n")
	{
		string path = Path.Combine(studio.ScriptFolder, "Other.txt");

		await File.WriteAllTextAsync(path, text);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		return ((await documents.OpenAsync(path))!, path);
	}

	[TestMethod]
	public void TheScriptFolderIsWatched() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		Assert.IsTrue(studio.Services.GetRequiredService<DocumentReloadService>().IsWatching);
	});

	[TestMethod]
	public void AScriptFolderThatIsMissingAtTheStart_IsReportedByTheSupervisorWithItsCode() => WpfTestHost.RunAsync(async () =>
	{
		var capture = new CapturingLoggerProvider();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services => services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture)),
			beforeSteps: harness => Directory.Delete(harness.ScriptFolder, recursive: true));

		var reload = studio.Services.GetRequiredService<DocumentReloadService>();

		Assert.IsFalse(reload.IsWatching);
		Assert.AreEqual(
			1,
			capture.Entries.Count(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("is not watched", StringComparison.Ordinal)),
			"The supervisor names the code once: " + string.Join(" | ", capture.Entries.Where(static entry => entry.Level >= LogLevel.Warning).Select(static entry => entry.Message)));
		Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("RootUnavailable", StringComparison.Ordinal)));
		Assert.IsFalse(capture.Entries.Any(static entry => entry.Message.Contains("could not be watched", StringComparison.Ordinal)), "The same failure is not told a second time.");

		// The folder comes back: the supervisor tries again on its interval and the studio follows it.
		_ = Directory.CreateDirectory(studio.ScriptFolder);

		await WpfTestHost.WaitUntilAsync(() => reload.IsWatching, "the folder that came back is watched", 15000);
	});

	// The file watcher of the Toolkit reports a rename as Renamed only for a file that it knows: one whose creation was dispatched already (FileChangeCoalescer: a file that is created and
	// renamed inside one debounce window is a file created at the new path). A person renames a file long after it was made, so the tests wait out the debounce of the studio first.
	private static Task LetTheWatcherKnowTheFileAsync(StudioHarness studio)
		=> Task.Delay(studio.Services.GetRequiredService<StudioDocumentOptions>().WatchDebounce + TimeSpan.FromSeconds(1));

	private static string[] TitlesOf(DocumentSession documents)
		=> [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle)];

	// Parity recheck P5: WinForms retargeted the tab of a file that another program renamed.
	[TestMethod]
	public void ACleanTab_FollowsAFileThatAnotherProgramRenamed() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");

		await LetTheWatcherKnowTheFileAsync(studio);

		File.Move(path, moved);

		await WpfTestHost.WaitUntilAsync(() => TitlesOf(documents).Contains("Moved.txt") && !TitlesOf(documents).Contains("Other.txt"), "the tab to follow the file", 15000);

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.AreEqual("other file\r\n", DocumentSession.GetView(followed)!.Editor.Text);
		Assert.IsFalse(documents.IsModified(followed.DocumentUri));
		Assert.AreEqual(0, messages.Questions.Count);
		Assert.IsNull(documents.Layout.FindTab(tab.DocumentUri), "No tab shows the old path.");
	});

	[TestMethod]
	public void ADirtyTab_FollowsTheRenamedFile_WithItsUnsavedText_StillDirty() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		await DocumentSession.GetView(tab)!.DocumentView.PublishPendingEditsAsync();

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		await LetTheWatcherKnowTheFileAsync(studio);

		File.Move(path, moved);

		await WpfTestHost.WaitUntilAsync(() => TitlesOf(documents).Contains("Moved.txt") && !TitlesOf(documents).Contains("Other.txt"), "the tab to follow the file", 15000);

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.AreEqual("typed other file\r\n", DocumentSession.GetView(followed)!.Editor.Text, "The unsaved text came along.");

		await DocumentSession.GetView(followed)!.DocumentView.PublishPendingEditsAsync();

		Assert.IsTrue(documents.IsModified(followed.DocumentUri), "And it is still unsaved.");
		Assert.AreEqual("other file\r\n", File.ReadAllText(moved), "The file holds what it held.");
	});

	[TestMethod]
	public void ADirtyTab_DoesNotFollowAFileThatIsNotTheRenamedOne_AndKeepsItsText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string other = Path.Combine(studio.ScriptFolder, "Another.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		await DocumentSession.GetView(tab)!.DocumentView.PublishPendingEditsAsync();

		// A file of another length stands at the new path: it is not the file that held the text.
		await File.WriteAllTextAsync(other, "something else entirely\r\n");

		Assert.IsFalse(await documents.FollowRenameAsync(path, other));
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The tab stays at the old path.");
		Assert.AreEqual("typed other file\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(other)));
	});

	[TestMethod]
	public void ADeleteAndACreate_StillLeaveTheTabAtItsOldPath() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string created = Path.Combine(studio.ScriptFolder, "Created.txt");

		File.Delete(path);

		await Task.Delay(1200);
		await File.WriteAllTextAsync(created, "a new file\r\n");
		await studio.Services.GetRequiredService<DocumentReloadService>().LastPass;
		await Task.Delay(1500);

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "Two events that are no rename move nothing.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(created)));
	});

	[TestMethod]
	public void ACleanDocument_ReloadsWhenItsFileChangesOnDisk() => WpfTestHost.RunAsync(async () =>
	{
		// A question would fail the test: a document with no unsaved text reloads without asking.
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var view = DocumentSession.GetView(tab)!;

		await File.WriteAllTextAsync(path, "written by another program\r\n");

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "written by another program\r\n", "the editor follows the file");

		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual(0, messages.Questions.Count);
	});

	[TestMethod]
	public void ADirtyDocumentWhoseFileChanged_Asks_AndReloadFromDiskDropsTheText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(ReloadFromDisk);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var view = DocumentSession.GetView(tab)!;
		var dropped = new List<DocumentDroppedEventArgs>();

		documents.TextDropped += (_, e) => dropped.Add(e);
		view.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk wins\r\n");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the changed file");

		StringAssert.Contains(messages.Questions[0].Message, "Other.txt");
		CollectionAssert.AreEqual(new[] { "Reload from disk", "Keep my version", "Decide later" }, messages.Questions[0].CustomButtons!.ToArray());

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "disk wins\r\n", "the file is reloaded");

		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("disk wins\r\n", File.ReadAllText(path));

		await WpfTestHost.WaitUntilAsync(() => dropped.Count == 1, "the dropped text is announced, so its draft is deleted");
	});

	[TestMethod]
	public void KeepMyVersion_OverwritesTheFileWithTheUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(KeepMine);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk text\r\n");

		await WpfTestHost.WaitUntilAsync(() => TryRead(path) == "mine other file\r\n", "the file holds the unsaved text");
		await WpfTestHost.WaitUntilAsync(() => !documents.IsModified(tab.DocumentUri), "the document is saved");
		await WpfTestHost.WaitUntilAsync(() => saved.Count == 1, "the save is announced");

		Assert.AreEqual(DocumentSaveOrigin.User, saved.Single().Origin, "The user chose to keep their text: that is a save of the user.");
	});

	[TestMethod]
	public void DecideLater_ChangesNothing_AndASaveMeetsTheConflict() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(DecideLater);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk text\r\n");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the changed file");

		// The answer is Decide later: the pass ends with nothing changed (its end is the signal, not a delay).
		await studio.Services.GetRequiredService<DocumentReloadService>().LastPass.WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("disk text\r\n", File.ReadAllText(path));
		Assert.AreEqual("mine other file\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.AreEqual(DocumentSessionSaveOutcome.Conflict, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
	});

	[TestMethod]
	public void TheQuestionWaitsUntilTheMainWindowIsInTheForeground() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(ReloadFromDisk);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var scope = studio.Services.GetRequiredService<ProjectScope>();
		var reload = studio.Services.GetRequiredService<DocumentReloadService>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		// The user works in another program: TombIDE is not in the foreground.
		scope.NotifyMainWindowFocusChanged(false);

		await File.WriteAllTextAsync(path, "changed meanwhile\r\n");

		// The pass found the conflict and waits for the window: only now does "no question yet" say something.
		await WpfTestHost.WaitUntilAsync(() => reload.QuestionsWaitingForTheMainWindow == 1, "the conflict waits for the main window");

		Assert.AreEqual(0, messages.Questions.Count, "No question opens over another program.");

		scope.NotifyMainWindowFocusChanged(true);

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question after the window came back");
	});

	[TestMethod]
	public void TheStateFolderIsNeverReported_AndOtherFilesAre() => WpfTestHost.RunAsync(async () =>
	{
		var listener = new RecordingListener();

		// The script folder is the project folder, so .tide lies below the watched folder.
		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services => services.AddSingleton<IProjectFilesListener>(listener),
			scriptFolderIsRoot: true);

		string stateFile = Path.Combine(studio.Root, ".tide", "state", "probe.json");

		Directory.CreateDirectory(Path.GetDirectoryName(stateFile)!);
		await File.WriteAllTextAsync(stateFile, "{}");

		string other = Path.Combine(studio.Root, "FromAnotherProgram.txt");

		await File.WriteAllTextAsync(other, "text");

		await WpfTestHost.WaitUntilAsync(() => listener.Paths.Any(path => path.EndsWith("FromAnotherProgram.txt", StringComparison.OrdinalIgnoreCase)), "the new file is reported");

		Assert.IsFalse(listener.Paths.Any(static path => path.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "The state folder is never reported (T46).");
	});

	[TestMethod]
	public void AChangedFileIsReportedToTheIrisScriptBindingsOfTheOpenEditors() => WpfTestHost.RunAsync(async () =>
	{
		// The binding of the project serves its open editor; it is told once, whatever the number of its editors.
		var binding = new RecordingBinding();
		var module = new Languages.FakeLanguageModule("irisScript", features: () => new LanguageFeatures { DocumentSynchronization = binding });

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => Languages.LanguageModuleTests.ServeModules(services, Infrastructure.TestProfiles.IrisScriptAndLua, module));

		string plugin = Path.Combine(studio.ScriptFolder, "Plugin_Demo.script");

		await File.WriteAllTextAsync(plugin, "<START_CONSTANTS>\r\n<END>\r\n");

		await WpfTestHost.WaitUntilAsync(() => binding.Paths.Any(path => path.EndsWith("Plugin_Demo.script", StringComparison.OrdinalIgnoreCase)), "the binding is told about the file");
	});

	[TestMethod]
	public void AFileListedInTheScriptByAnotherProgram_ChangesTheTokensOfTheOpenDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var workspace = studio.Services.GetRequiredService<ScriptWorkspace>();

		// A file with no section: read as a script, its lines are unknown commands; read as a language file (the script lists it), they are text.
		const string frenchText = "; note\r\nHello world\r\nSecond = line\r\nName= x\r\n";
		string frenchPath = Path.Combine(studio.ScriptFolder, "French.txt");

		await File.WriteAllTextAsync(frenchPath, frenchText);

		// The real IrisScript module of the project serves the editor of the file.
		EditorTab tab = (await documents.OpenAsync(frenchPath))!;
		DocumentUri uri = tab.DocumentUri;
		LanguageFeatures features = DocumentSession.GetView(tab)!.Features!;

		var tokens = new List<IReadOnlyList<SemanticToken>>();

		features.SemanticTokens!.SemanticTokensChanged += (_, e) =>
		{
			if (e.DocumentUri == uri)
				tokens.Add(e.Tokens);
		};

		static bool HasUnknownWords(IReadOnlyList<SemanticToken> list)
			=> list.Any(static token => token.Type is "unknownCommand" or "unknownName");

		// The file is not listed in the script yet, so the studio does not sync it; the test reports its text itself.
		features.DocumentSynchronization!.UpdateDocument(uri, frenchText, 1);

		await WpfTestHost.WaitUntilAsync(() => tokens.Count > 0 && HasUnknownWords(tokens[^1]), "the file is read as a script: unknown words");

		// Another program lists the file in the script; the watcher tells the binding, and the tokens of the open document follow.
		await File.WriteAllTextAsync(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\nFile= 1,French.txt\r\n");

		await WpfTestHost.WaitUntilAsync(() => tokens.Count > 0 && !HasUnknownWords(tokens[^1]), "the tokens follow the changed script", 20000);
	});

	private sealed class NoDocuments : IDocumentSnapshotSource
	{
		public Task<Nickelony.CodeKit.Text.ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<Nickelony.CodeKit.Text.ITextSnapshot?>(null);
	}

	private sealed class RecordingListener : IProjectFilesListener
	{
		public List<string> Paths { get; } = [];

		public void OnFilesChanged(IReadOnlyList<string> paths)
			=> Paths.AddRange(paths);
	}

	private sealed class RecordingBinding : IDocumentSynchronizationTarget, IIrisScriptProjectNotifications
	{
		public List<string> Paths { get; } = [];

		public void NotifyFilesChanged(IEnumerable<string> paths)
			=> Paths.AddRange(paths);

		public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null) { }

		public void CloseDocument(DocumentUri documentUri) { }

		public void MarkDocumentSaved(DocumentUri documentUri) { }
	}
}
