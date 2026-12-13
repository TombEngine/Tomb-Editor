using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Tests;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The Lua module (plan phase 6): one language server provider for each binding, started on the first Lua document, with a state in the status bar, a problem when it
/// cannot start, a restart command, a setting that turns it off, and read-only library files. The tests serve the module with a fake provider, so no server process starts.
/// </summary>
[TestClass]
public class LuaModuleTests
{
	private static Task<StudioHarness> StartAsync(List<ProbeProvider> created, Action<StudioHarness>? seed = null, Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), "local strings = {}\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.lua"), "function OnStart() end\r\n");
				seed?.Invoke(studio);
			},
			configure: services =>
			{
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var provider = new ProbeProvider(binding.BindingRoot);

					created.Add(provider);

					return provider;
				}));

				configure?.Invoke(services);
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

	private static string ServerText(StudioHarness studio)
		=> ((TextBlock)studio.Services.GetRequiredService<StatusBarService>().Segments.Single(static segment => segment.Id.StartsWith("lua.server.", StringComparison.Ordinal)).Content).Text;

	[TestMethod]
	public void TheServer_StartsOnTheFirstLuaDocument_NotBefore() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(0, created.Count, "Nothing asked for the features of the binding, so no server exists.");
		StringAssert.Contains(ServerText(studio), "not started");

		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")))!;
		ScriptEditorView script = DocumentSession.GetView(tab)!;

		Assert.AreEqual(1, created.Count);
		Assert.AreEqual("lua", script.ScriptLanguage.Id.Value);
		Assert.AreSame(created[0], script.Features!.DocumentSynchronization, "The provider serves the slots of the view.");
		Assert.AreEqual(Path.GetFullPath(studio.ScriptFolder), Path.GetFullPath(created[0].Root), "The root of the binding is the workspace folder of the server.");

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		Assert.AreEqual(1, created.Count, "The second Lua file shares the server of its binding.");
	});

	[TestMethod]
	public void TheStatusSegment_FollowsTheServer_FromStartingToReady() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		created[0].IsAvailable = false;
		created[0].RaiseCapabilitiesChanged();
		await WpfTestHost.WaitUntilAsync(() => ServerText(studio).Contains("starting", StringComparison.Ordinal), "the server is starting");

		created[0].IsAvailable = true;
		created[0].RaiseCapabilitiesChanged();
		await WpfTestHost.WaitUntilAsync(() => ServerText(studio).Contains("ready", StringComparison.Ordinal), "the server is ready");
	});

	[TestMethod]
	public void AFailedStart_IsOneProblemWithTheReason_NotADialog_AndItGoesWhenTheServerIsReady() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		var problems = studio.Services.GetRequiredService<ProblemsService>();

		created[0].IsAvailable = false;
		created[0].RaiseStartupFailed(new StartupFailure("startFailed", "the server crashed on start", isPersistent: true));

		await WpfTestHost.WaitUntilAsync(() => ServerText(studio).Contains("failed", StringComparison.Ordinal), "the failure is shown");

		var entries = problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).ToList();

		Assert.AreEqual(1, entries.Count(static entry => entry.Message.Contains("the server crashed on start", StringComparison.Ordinal)), "One problem names the reason.");

		created[0].IsAvailable = true;
		created[0].RaiseCapabilitiesChanged();

		await WpfTestHost.WaitUntilAsync(() => !problems.Tracker.Groups.SelectMany(static group => group.Entries).Any(static entry => entry.Message.Contains("crashed", StringComparison.Ordinal)), "the problem goes with the failure");
	});

	[TestMethod]
	public void Restart_RecreatesTheFeatureSet_AndGivesTheOpenFilesTheNewProvider() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.IsFalse(commands.CanRun(LuaCommandIds.RestartServer), "No server runs yet, so there is nothing to restart.");

		ScriptEditorView script = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")))!;

		Assert.IsTrue(commands.CanRun(LuaCommandIds.RestartServer));

		_ = await commands.RunAsync(new CommandRunRequest(LuaCommandIds.RestartServer));

		Assert.AreEqual(2, created.Count);
		Assert.IsTrue(created[0].IsDisposed, "The old server was stopped.");
		Assert.IsFalse(created[1].IsDisposed);
		Assert.AreSame(created[1], script.Features!.DocumentSynchronization, "The open file got the new provider.");
	});

	[TestMethod]
	public void TheOpenLuaDocuments_ReachTheServer_WithTheirUnsavedText_UntilTheirTabCloses() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartAsync(created, configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(0, created.Count, "The wiring of the documents starts no server.");

		EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")) ?? throw new AssertFailedException("The Lua file opens in a tab.");
		ScriptEditorView view = DocumentSession.GetView(tab) ?? throw new AssertFailedException("The tab shows an editor.");

		await WpfTestHost.WaitUntilAsync(() => created[0].DocumentLog.Contains("open Level.lua function OnStart() end\r\n"), "the server to be given the text of the open file");

		view.Editor.Document.Insert(0, "-- unsaved\r\n");

		await WpfTestHost.WaitUntilAsync(() => created[0].DocumentLog.Contains("update Level.lua -- unsaved\r\nfunction OnStart() end\r\n"), "the server to be given the unsaved edit");

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		await WpfTestHost.WaitUntilAsync(() => created[0].DocumentLog.Contains("open Strings.lua local strings = {}\r\n"), "the second file of the binding to reach the same server");

		Assert.AreEqual(1, created.Count);

		_ = await documents.Closer.CloseAsync(tab);

		await WpfTestHost.WaitUntilAsync(() => created[0].DocumentLog.Contains("close Level.lua"), "the server to be told that the file closed");
	});

	[TestMethod]
	public void Restart_GivesTheNewServerTheOpenDocuments_AndTheOldOneIsToldTheyClosed() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartAsync(created, configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		await WpfTestHost.WaitUntilAsync(() => created[0].DocumentLog.Contains("open Level.lua function OnStart() end\r\n"), "the first server to be given the file");

		_ = await commands.RunAsync(new CommandRunRequest(LuaCommandIds.RestartServer));

		Assert.AreEqual(2, created.Count);
		Assert.IsTrue(created[0].DocumentLog.Contains("close Level.lua"), "The old server was told that the file closed.");
		Assert.IsTrue(created[1].DocumentLog.Contains("open Level.lua function OnStart() end\r\n"), "The new server was given the open file at once.");
	});

	[TestMethod]
	public void ARestart_EndsTheFeedOfTheOldProvider_SoALateEventOfItChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();
		DocumentUri unopened = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		WorkspaceDiagnostic Report(string message)
			=> new(DiagnosticSeverity.Error, message, new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)));

		string[] Messages()
			=> [.. problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Select(static entry => entry.Message)];

		await Task.Run(() => created[0].RaiseWorkspaceDiagnosticsUpdated(unopened, [Report("from the old server")]));
		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("from the old server"), "the old server reports");

		_ = await commands.RunAsync(new CommandRunRequest(LuaCommandIds.RestartServer));

		CollectionAssert.DoesNotContain(Messages(), "from the old server", "The problems of the stopped server go with it.");

		// A late event of the old provider (work it posted before it was stopped) must not come back, and must not wipe what the new server reports.
		await Task.Run(() => created[1].RaiseWorkspaceDiagnosticsUpdated(unopened, [Report("from the new server")]));
		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("from the new server"), "the new server reports");

		// The feed of the old provider is unsubscribed, so the raise reaches nobody; the flush shows that nothing was posted.
		await Task.Run(() => created[0].RaiseWorkspaceDiagnosticsUpdated(unopened, [Report("stale")]));
		await Dispatch(studio);

		CollectionAssert.AreEqual(new[] { "from the new server" }, Messages());
	});

	[TestMethod]
	public void WhileTheOldServerStops_NoSecondServerStarts_AndADisposeMeanwhileStartsNone() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var registry = studio.Services.GetRequiredService<LanguageBindingRegistry>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		ActiveBinding binding = registry.FindBinding(Path.Combine(studio.ScriptFolder, "Level.lua"))!;
		var gate = new TaskCompletionSource();

		created[0].DisposeGate = gate.Task;

		ValueTask restart = binding.RecreateFeaturesAsync();

		Assert.IsFalse(restart.IsCompleted, "The old server is still stopping.");

		// A caller in the window gets no providers and starts no second server.
		Assert.AreSame(LanguageFeatures.None, binding.GetFeatures().Features);
		Assert.AreEqual(1, created.Count);

		// A second restart in the window does nothing.
		await binding.RecreateFeaturesAsync();

		Assert.AreEqual(1, created.Count);

		// The binding ends while the old server stops: the restart creates nothing.
		await binding.DisposeAsync();

		gate.SetResult();
		await restart;

		Assert.AreEqual(1, created.Count, "No server starts for a binding that was disposed.");
		Assert.IsTrue(created[0].IsDisposed);
	});

	private static Task Dispatch(StudioHarness studio)
		=> studio.Services.GetRequiredService<Nickelony.Toolkit.AsyncCoordination.Threading.IUiDispatcher>().InvokeAsync(static () => { });

	[TestMethod]
	public void TheSetting_TurnsTheServerOff_ForTheFeaturesThatAreCreatedAfterIt() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		_ = await studio.Services.GetRequiredService<ISettings>().SetAsync(LuaSettings.UseServer, false);

		ScriptEditorView script = DocumentSession.GetView(await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")))!;

		Assert.AreEqual(0, created.Count, "No server was created.");
		Assert.IsNull(script.Features!.Completion);
		StringAssert.Contains(ServerText(studio), "server off");
	});

	[TestMethod]
	public void TheLibraryFilesOfTheProjectConfiguration_OpenReadOnly_AndOtherFilesDoNot() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(
			created,
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ // the stubs\n  \"workspace.library\": [ \".API\", ], }\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".API"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".API", "stub.lua"), "---@meta\r\n");
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		ScriptEditorView stub = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, ".API", "stub.lua")))!;
		ScriptEditorView level = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")))!;

		Assert.IsTrue(stub.Editor.IsReadOnly, "A library file is read, never edited.");
		Assert.IsFalse(level.Editor.IsReadOnly);
	});

	[TestMethod]
	public void ALibraryStub_RefusesTheLineCommands_TheConversions_TheLineEndingsAndTheSavePass() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();
		string stubPath = "";

		await using StudioHarness studio = await StartAsync(
			created,
			seed: harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, ".luarc.json"), "{ // the stubs\n  \"workspace.library\": [ \".API\", ], }\n");
				_ = Directory.CreateDirectory(Path.Combine(harness.ScriptFolder, ".API"));

				stubPath = Path.Combine(harness.ScriptFolder, ".API", "stub.lua");
				File.WriteAllBytes(stubPath, "---@meta  \r\n\tlocal x = 1  \r\nlocal y = 2"u8.ToArray());
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		var host = studio.Provider.GetRequiredService<CommandHost>();

		_ = await settings.SetValueAsync(EditorSettings.TrimTrailingWhitespaceOnSave, true);
		_ = await settings.SetValueAsync(EditorSettings.InsertFinalNewlineOnSave, true);

		ScriptEditorView stub = DocumentSession.GetView(await documents.OpenAsync(stubPath))!;
		string text = stub.Editor.Text;
		byte[] file = File.ReadAllBytes(stubPath);

		Assert.IsTrue(stub.Editor.IsReadOnly);

		stub.Editor.SelectAll();

		string[] commands =
		[
			EditorCommandIds.EditDuplicateLineDown, EditorCommandIds.EditMoveLineUp, EditorCommandIds.EditDeleteLine, EditorCommandIds.EditInsertLineBelow, EditorCommandIds.EditJoinLines,
			EditorCommandIds.EditSortLinesAscending, EditorCommandIds.EditToggleCase,
			EditorCommandIds.DocumentConvertIndentationToSpaces, EditorCommandIds.DocumentConvertIndentationToTabs
		];

		foreach (string id in commands)
		{
			Assert.IsFalse(host.CanRun(id), $"{id} is off for a library stub.");
			Assert.AreEqual(CommandRunOutcome.Unavailable, (await host.RunAsync(new CommandRunRequest(id))).Outcome, id);
		}

		// What a menu of the status bar offers goes through the services, which refuse too.
		Assert.IsFalse(studio.Services.GetRequiredService<IndentationService>().ConvertToSpaces(stub));
		Assert.IsFalse(await studio.Services.GetRequiredService<LineEndingService>().ConvertAsync(stub, LineTerminatorStyle.Lf));
		Assert.IsFalse(studio.Services.GetRequiredService<IndentationMenu>().Create(stub, stub).Items.OfType<MenuItem>().Last().IsEnabled, "Convert Indentation to Tabs is greyed out.");
		Assert.IsTrue(studio.Services.GetRequiredService<LineEndingStatusContributor>().CreateMenu()!.Items.OfType<MenuItem>().All(static item => !item.IsEnabled), "So are the line ending entries.");

		// A save pass of the user never edits it.
		Assert.IsTrue((await documents.SaveAsync(stub.DocumentUri!)).Succeeded);
		Assert.AreEqual(text, stub.Editor.Text);
		CollectionAssert.AreEqual(file, File.ReadAllBytes(stubPath));
	});

	[TestMethod]
	public void ALibraryFolderOutsideTheBindingRoot_IsReadOnlyToo_AndTheFoldersAreReadAgainOnlyWhenTheFileChanged() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(
			created,
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ \"workspace.library\": [ \"../Stubs\" ] }\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Stubs"));
				File.WriteAllText(Path.Combine(studio.Root, "Stubs", "outside.lua"), "---@meta\r\n");
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		ScriptEditorView outside = DocumentSession.GetView(await documents.OpenAsync(Path.Combine(studio.Root, "Stubs", "outside.lua")))!;

		Assert.IsTrue(outside.Editor.IsReadOnly, "A library file outside the root of the binding opens with no binding, and is still read-only.");
		Assert.IsTrue(documents.IsReadOnlyPath(Path.Combine(studio.Root, "Stubs", "outside.lua")));
		Assert.IsFalse(documents.IsReadOnlyPath(Path.Combine(studio.ScriptFolder, "Level.lua")));

		// A new folder in the file applies to the next question, without a restart.
		File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ \"workspace.library\": [ \"../Stubs\", \"Extra\" ] }\n");

		Assert.IsTrue(documents.IsReadOnlyPath(Path.Combine(studio.ScriptFolder, "Extra", "later.lua")));
	});

	[TestMethod]
	public void AWorkspaceEdit_ThatNamesALibraryFile_ChangesNothing_NotEvenTheOtherFilesOfIt() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(
			created,
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ \"workspace.library\": [ \".API\" ] }\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".API"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".API", "stub.lua"), "---@meta\r\n");
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string level = Path.Combine(studio.ScriptFolder, "Level.lua");
		string stub = Path.Combine(studio.ScriptFolder, ".API", "stub.lua");

		TextEdit Replace()
			=> new(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 4)), "XXXX");

		DocumentEditResult onLibrary = await documents.ApplyEditAsync(new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(level), [Replace()]), new TextDocumentEdit(DocumentUri.FromLocalPath(stub), [Replace()])]));

		Assert.IsFalse(onLibrary.Succeeded);
		StringAssert.Contains(onLibrary.Failure, "stub.lua");
		Assert.AreEqual("function OnStart() end\r\n", File.ReadAllText(level), "The other file of the edit stayed as it was.");
		Assert.AreEqual("---@meta\r\n", File.ReadAllText(stub));

		DocumentEditResult rename = await documents.ApplyEditAsync(new WorkspaceEdit([new RenameFile(DocumentUri.FromLocalPath(level), DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, ".API", "moved.lua")))]));
		DocumentEditResult delete = await documents.ApplyEditAsync(new WorkspaceEdit([new DeleteFile(DocumentUri.FromLocalPath(stub))]));

		Assert.IsFalse(rename.Succeeded, "A file cannot be moved into the library.");
		Assert.IsFalse(delete.Succeeded);
		Assert.IsTrue(File.Exists(level) && File.Exists(stub));

		DocumentEditResult ordinary = await documents.ApplyEditAsync(new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(level), [Replace()])]));

		Assert.IsTrue(ordinary.Succeeded, ordinary.Failure);
		Assert.IsTrue(File.ReadAllText(level).StartsWith("XXXX", StringComparison.Ordinal));
	});

	[TestMethod]
	public void LookUpInTheCatalog_IsUnavailableInALuaFile_EvenThoughTheServerHasAHover() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView script = DocumentSession.GetView(await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua")))!;

		Assert.IsNotNull(script.Features?.Hover, "The server answers hovers, so the old rule offered the lookup.");
		Assert.IsFalse(commands.CanRun(StudioCommandIds.EditLookUpInCatalog), "The TEN profile has no catalog.");
	});

	[TestMethod]
	public void TheWorkspaceDiagnostics_OfAnUnopenedFile_ReachTheProblemsList() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		DocumentUri unopened = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		// The provider reports from a thread of its own, as a language server does.
		await Task.Run(() => created[0].RaiseWorkspaceDiagnosticsUpdated(unopened, [new WorkspaceDiagnostic(DiagnosticSeverity.Error, "undefined global 'strings'", new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)))]));

		await WpfTestHost.WaitUntilAsync(
			() => problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Any(static entry => entry.Message.Contains("undefined global", StringComparison.Ordinal)),
			"the diagnostic of the closed file is listed");
	});

	[TestMethod]
	public void TheDiagnosticsOfALibraryFile_AreListedOnlyWhileTheFileIsOpen_AndNeverInTheWorkspaceList() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(
			created,
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".luarc.json"), "{ \"workspace.library\": [ \".API\" ] }\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".API"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".API", "stub.lua"), "---@meta\r\nlocal broken\r\n");
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();
		string stubPath = Path.Combine(studio.ScriptFolder, ".API", "stub.lua");
		DocumentUri stub = DocumentUri.FromLocalPath(stubPath);
		DocumentUri own = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		string[] Messages()
			=> [.. problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Select(static entry => entry.Message)];

		WorkspaceDiagnostic Report(string message)
			=> new(DiagnosticSeverity.Warning, message, new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)));

		// The server reports both closed files; the file of the project is listed, the stub is not.
		await Task.Run(() =>
		{
			created[0].RaiseWorkspaceDiagnosticsUpdated(stub, [Report("undefined-doc-name in the stub")]);
			created[0].RaiseWorkspaceDiagnosticsUpdated(own, [Report("own problem")]);
		});

		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("own problem"), "the problem of a file of the project is listed");
		CollectionAssert.DoesNotContain(Messages(), "undefined-doc-name in the stub", "The workspace list does not show a library file.");

		// Opening the stub lists what is known about it, with no new analysis.
		EditorTab tab = (await documents.OpenAsync(stubPath))!;

		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("undefined-doc-name in the stub"), "the problem of the open library file is listed");
		CollectionAssert.Contains(Messages(), "own problem");

		// The open file is reported by the server on its own channel too; the new analysis replaces the old list of the file.
		await Task.Run(() => created[0].RaiseDiagnosticsUpdated(stub, [new Diagnostic(DiagnosticSeverity.Warning, "second analysis of the stub", new TextRange(0, 3))]));
		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("second analysis of the stub"), "the new analysis of the open library file is listed");
		CollectionAssert.DoesNotContain(Messages(), "undefined-doc-name in the stub");

		// Closing the file hides its problems again; the other file keeps its own.
		_ = await documents.Closer.CloseAsync(tab);
		await WpfTestHost.WaitUntilAsync(() => !Messages().Contains("second analysis of the stub"), "the problems of the closed library file are hidden");
		CollectionAssert.Contains(Messages(), "own problem");
	});

	[TestMethod]
	public void TheDiagnosticsOfTheEngineFolder_AreListedOnlyWhileAFileIsOpen_AndNeverInTheWorkspaceList() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(
			created,
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Engine", "Deep"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"), "local x\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Deep", "Inner.lua"), "local y\r\n");
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();
		string corePath = Path.Combine(studio.ScriptFolder, "Engine", "Core.lua");
		DocumentUri core = DocumentUri.FromLocalPath(corePath);
		DocumentUri inner = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Engine", "Deep", "Inner.lua"));
		DocumentUri own = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Strings.lua"));

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		string[] Messages()
			=> [.. problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Select(static entry => entry.Message)];

		WorkspaceDiagnostic Report(string message)
			=> new(DiagnosticSeverity.Warning, message, new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)));

		// The server reports the files of the engine, and a file of the project; only the file of the project is listed.
		await Task.Run(() =>
		{
			created[0].RaiseWorkspaceDiagnosticsUpdated(core, [Report("problem in the engine file")]);
			created[0].RaiseWorkspaceDiagnosticsUpdated(inner, [Report("problem in a deeper engine file")]);
			created[0].RaiseWorkspaceDiagnosticsUpdated(own, [Report("own problem")]);
		});

		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("own problem"), "the problem of a file of the project is listed");
		CollectionAssert.DoesNotContain(Messages(), "problem in the engine file", "The workspace list does not show the engine's own files.");
		CollectionAssert.DoesNotContain(Messages(), "problem in a deeper engine file");

		// A file of the folder that the user opens has its own problems while it is open.
		EditorTab tab = (await documents.OpenAsync(corePath))!;

		await WpfTestHost.WaitUntilAsync(() => Messages().Contains("problem in the engine file"), "the problem of the open engine file is listed");
		CollectionAssert.DoesNotContain(Messages(), "problem in a deeper engine file", "Only the file that is open lists its problems.");

		// Closing the file hides them again.
		_ = await documents.Closer.CloseAsync(tab);
		await WpfTestHost.WaitUntilAsync(() => !Messages().Contains("problem in the engine file"), "the problems of the closed engine file are hidden");
		CollectionAssert.Contains(Messages(), "own problem");
	});

	[TestMethod]
	public void ABurstOfDocumentEvents_IsOnePublish_AndALaterEventHandsTheTrackerOnlyItsOwnDocument() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var problems = studio.Services.GetRequiredService<ProblemsService>();

		// The server of the binding starts with the first Lua file that opens.
		_ = await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));

		DocumentUri[] documents = [.. Enumerable.Range(0, 200).Select(i => DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, $"Many{i:D3}.lua")))];

		int Count()
			=> problems.Tracker.TotalCounts.Warnings;

		WorkspaceDiagnostic Report(string message)
			=> new(DiagnosticSeverity.Warning, message, new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)));

		(int publishesBefore, long entriesBefore, _) = problems.PublishStatistics;

		// An analysis of a whole project reports its documents one event each (a first analysis: 41 events for 4,000 problems); each document has two problems.
		await Task.Run(() =>
		{
			foreach (DocumentUri uri in documents)
				created[0].RaiseWorkspaceDiagnosticsUpdated(uri, [Report("first " + uri.LocalPath), Report("second " + uri.LocalPath)]);
		});

		await WpfTestHost.WaitUntilAsync(() => Count() == 400, "every problem of the burst is listed");

		(int publishes, long entries, _) = problems.PublishStatistics;

		Assert.IsTrue(publishes - publishesBefore <= 5, $"{publishes - publishesBefore} publishes for 200 events: every event rebuilt the list.");
		Assert.AreEqual(400, entries - entriesBefore, "Each document was handed to the tracker once.");

		// One document is analyzed again: only its problems go to the tracker, the rest stay as they were.
		(publishesBefore, entriesBefore, _) = problems.PublishStatistics;

		await Task.Run(() => created[0].RaiseWorkspaceDiagnosticsUpdated(documents[7], [Report("again")]));
		await WpfTestHost.WaitUntilAsync(() => Count() == 399, "the document has its new problem");

		(publishes, entries, _) = problems.PublishStatistics;

		Assert.AreEqual(1, publishes - publishesBefore);
		Assert.AreEqual(1, entries - entriesBefore, "The 398 problems of the other documents are not handed over again.");

		// A document that is no longer reported is emptied.
		await Task.Run(() => created[0].RaiseWorkspaceDiagnosticsUpdated(documents[7], []));
		await WpfTestHost.WaitUntilAsync(() => Count() == 398, "the document has no problem");
	});

	[TestMethod]
	public void ManyDiagnosticsOfALargeOpenFile_AreLocatedThroughOneLineIndex() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<ProbeProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var problems = studio.Services.GetRequiredService<ProblemsService>();
		string path = Path.Combine(studio.ScriptFolder, "Large.lua");
		string[] lines = [.. Enumerable.Range(0, 40000).Select(static i => $"local value{i:D5} = {i:D5} -- a line of a large file")];
		string text = string.Join("\r\n", lines) + "\r\n";

		File.WriteAllText(path, text);

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Level.lua"));
		_ = await documents.OpenAsync(path);

		DocumentUri uri = DocumentUri.FromLocalPath(path);
		int lineLength = lines[0].Length + 2;

		// 5,000 diagnostics, one at the start of every 8th line; the text of an open document is what places them.
		Diagnostic[] diagnostics = [.. Enumerable.Range(0, 5000).Select(i => new Diagnostic(DiagnosticSeverity.Warning, "w" + i, new TextRange(i * 8 * lineLength + 6, 5)))];
		var clock = System.Diagnostics.Stopwatch.StartNew();

		await Task.Run(() => created[0].RaiseDiagnosticsUpdated(uri, diagnostics));
		await WpfTestHost.WaitUntilAsync(() => problems.Tracker.TotalCounts.Warnings == 5000, "the diagnostics are listed", 30000);

		TimeSpan elapsed = clock.Elapsed;
		Nickelony.CodeKit.Editor.Problems.ProblemEntry last = problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Single(static entry => entry.Message == "w4999");

		Assert.AreEqual(4999 * 8, last.Range.Start.Line, "The offset became the line of the text.");
		Assert.AreEqual(6, last.Range.Start.Character);
		Assert.IsTrue(elapsed < TimeSpan.FromSeconds(1.5), $"Placing 5,000 diagnostics in a file of 40,000 lines took {elapsed.TotalSeconds:F1} s: a scan from the start of the text for each of them.");
	});

	/// <summary>A provider that records what the module does to it.</summary>
	internal sealed class ProbeProvider(string root) : FakeLanguageServerFeatureProvider
	{
		public string Root { get; } = root;

		public bool IsDisposed { get; private set; }

		/// <summary>
		/// Gets or sets a task that the asynchronous dispose waits for; <see langword="null"/> does not wait.
		/// </summary>
		public Task? DisposeGate { get; set; }

		private readonly List<string> _documentLog = [];

		/// <summary>
		/// Gets what the studio reported about the documents: <c>open</c>, <c>update</c>, <c>rename</c>, <c>close</c> and <c>saved</c>, the file name, and the text for the first two.
		/// </summary>
		public IReadOnlyList<string> DocumentLog
		{
			get
			{
				lock (_documentLog)
					return [.. _documentLog];
			}
		}

		public override void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
			=> Record($"open {Path.GetFileName(documentUri.LocalPath)} {documentText}");

		public override void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
			=> Record($"update {Path.GetFileName(documentUri.LocalPath)} {documentText}");

		public override void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null)
			=> Record($"rename {Path.GetFileName(oldDocumentUri.LocalPath)} {Path.GetFileName(newDocumentUri.LocalPath)}");

		public override void CloseDocument(DocumentUri documentUri)
			=> Record($"close {Path.GetFileName(documentUri.LocalPath)}");

		public override void MarkDocumentSaved(DocumentUri documentUri)
			=> Record($"saved {Path.GetFileName(documentUri.LocalPath)}");

		public override void Dispose()
			=> IsDisposed = true;

		public override async ValueTask DisposeAsync()
		{
			if (DisposeGate is { } gate)
				await gate.ConfigureAwait(false);

			IsDisposed = true;
		}

		private void Record(string entry)
		{
			lock (_documentLog)
				_documentLog.Add(entry);
		}
	}
}
