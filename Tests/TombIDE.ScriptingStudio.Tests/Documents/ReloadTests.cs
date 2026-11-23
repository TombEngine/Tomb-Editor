using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.ClassicScript;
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
	public void ACleanDocument_ReloadsWhenItsFileChangesOnDisk() => WpfTestHost.RunAsync(async () =>
	{
		// A question would fail the test: a document with no unsaved text reloads without asking.
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var view = DocumentSession.ViewOf(tab)!;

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
		var view = DocumentSession.ViewOf(tab)!;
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

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "mine ");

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

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk text\r\n");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the changed file");

		// The answer is Decide later: the pass ends with nothing changed (its end is the signal, not a delay).
		await studio.Services.GetRequiredService<DocumentReloadService>().LastPass.WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("disk text\r\n", File.ReadAllText(path));
		Assert.AreEqual("mine other file\r\n", DocumentSession.ViewOf(tab)!.Editor.Text);
		Assert.AreEqual(DocumentSaveOutcome.Conflict, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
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

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "mine ");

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
	public void AChangedFileIsReportedToTheClassicScriptBindingsOfTheOpenEditors() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;
		var view = DocumentSession.ViewOf(tab)!;

		// Two editors share one binding; the binding is told once.
		var binding = new RecordingBinding();

		view.Attach(tab.DocumentUri, new LanguageFeatures { DocumentSynchronization = binding });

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

		// The real ClassicScript binding of the project, attached to the open editor of the file (the language modules of phase 6 do this).
		LanguageBinding binding = workspace.Profile.Languages.First(static language => language.Language.Value == ClassicScriptIds.Language.Value);
		LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new ClassicScriptOptions(ClassicScriptDialect.Tr4), new NoDocuments(), NullLogger.Instance);
		await using ILanguageFeatureSet set = new ClassicScriptLanguage(host: null, labels: null).CreateFeatures(context);

		EditorTab tab = (await documents.OpenAsync(frenchPath))!;
		DocumentUri uri = tab.DocumentUri;

		DocumentSession.ViewOf(tab)!.Attach(uri, set.Features);

		var tokens = new List<IReadOnlyList<SemanticToken>>();

		set.Features.SemanticTokens!.SemanticTokensUpdated += (_, e) =>
		{
			if (e.DocumentUri == uri)
				tokens.Add(e.SemanticTokens);
		};

		static bool HasUnknownWords(IReadOnlyList<SemanticToken> list)
			=> list.Any(static token => token.Type is "unknownCommand" or "unknownName");

		set.Features.DocumentSynchronization!.UpdateDocument(uri, frenchText, 1);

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

	private sealed class RecordingBinding : IDocumentSynchronizationTarget, IClassicScriptProjectNotifications
	{
		public List<string> Paths { get; } = [];

		public void NotifyFilesChanged(IEnumerable<string> paths)
			=> Paths.AddRange(paths);

		public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null) { }

		public void CloseDocument(DocumentUri documentUri) { }

		public void SaveDocument(DocumentUri documentUri) { }
	}
}
