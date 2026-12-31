using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombIDE.ScriptingStudio.Tests.Automation;

[TestClass]
public class ScriptRequestRouterTests
{
	private static readonly LevelRegistration s_level = new("Temple", "temple", 123, Horizon: true);

	[TestMethod]
	public async Task GetLevelStatus_ReachesTheIntegrationOfTheProfile()
	{
		var integration = new FakeIntegration { Status = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: false) };
		Router router = Router.Create(integration);

		LevelScriptStatus status = await router.Requests.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new LevelScriptStatus(true, false), status);
		CollectionAssert.AreEqual(new[] { "status:Temple" }, integration.Calls);
	}

	[TestMethod]
	public async Task GetLevelStatus_WithoutAnIntegration_ReportsNothingDefined()
	{
		Router router = Router.Create(integration: null);

		LevelScriptStatus status = await router.Requests.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new LevelScriptStatus(false, false), status);
	}

	[TestMethod]
	public async Task RegisterLevel_ReachesTheIntegration_AndTheEditIsAppliedOnce()
	{
		var integration = new FakeIntegration();
		Router router = Router.Create(integration);

		Assert.IsTrue(await router.Requests.RegisterLevelAsync(s_level));

		CollectionAssert.AreEqual(new[] { "register:Temple/temple/123/True" }, integration.Calls);
		CollectionAssert.AreEqual(new[] { "Register level Temple" }, router.Sink.Applied);
		Assert.AreEqual(1, router.ExternalChanges);
	}

	[TestMethod]
	public async Task RenameLevel_ReachesTheIntegration_AndTheEditIsAppliedOnce()
	{
		var integration = new FakeIntegration();
		Router router = Router.Create(integration);

		Assert.IsTrue(await router.Requests.RenameLevelAsync("Temple", "Palace"));

		CollectionAssert.AreEqual(new[] { "rename:Temple>Palace" }, integration.Calls);
		CollectionAssert.AreEqual(new[] { "Rename level Temple to Palace" }, router.Sink.Applied);
	}

	[TestMethod]
	public async Task RemoveLevel_ReachesTheIntegration_AndTheEditIsAppliedOnce()
	{
		var integration = new FakeIntegration();
		Router router = Router.Create(integration);

		Assert.IsTrue(await router.Requests.RemoveLevelAsync("Temple"));

		CollectionAssert.AreEqual(new[] { "remove:Temple" }, integration.Calls);
		CollectionAssert.AreEqual(new[] { "Remove level Temple" }, router.Sink.Applied);
	}

	[TestMethod]
	public async Task RemoveLevel_OfANameThatTwoLevelsOfARealScriptHave_ChangesNothingAndSaysSo()
	{
		const string Block = "[Level]\r\nName= Temple\r\nLevel= DATA\\TEMPLE, 1\r\n";

		string root = Path.Combine(Path.GetTempPath(), "Project");
		string script = Path.Combine(root, "Script", "Script.txt");
		var snapshots = new FakeSnapshots();
		var profile = new ScriptEngineProfile(new("tr4"), [], [], [], [], s_integrationId);
		var workspace = new ScriptWorkspace(root, Path.Combine(root, "Script"), Path.Combine(root, "Engine"), profile, new ScriptResourceLocator(AppContext.BaseDirectory)) { MainScriptFile = script };
		Router router = Router.Create(new IrisScriptIntegration(workspace, snapshots));

		snapshots.Files[script] = Block + "\r\n" + Block;

		Assert.IsFalse((await router.Requests.CheckLevelChangesAsync("Temple")).CanRemove);
		Assert.IsFalse(await router.Requests.RemoveLevelAsync("Temple"));
		Assert.AreEqual(0, router.Sink.Applied.Count);

		snapshots.Files[script] = Block;

		Assert.AreEqual((true, true), await router.Requests.CheckLevelChangesAsync("Temple"));
		Assert.AreEqual((false, false), await router.Requests.CheckLevelChangesAsync("Palace"));
		Assert.AreEqual(0, router.Sink.Applied.Count, "The changes are only worked out.");
		Assert.IsTrue(await router.Requests.RemoveLevelAsync("Temple"));
		Assert.AreEqual(1, router.Sink.Applied.Count);
	}

	[TestMethod]
	public async Task ACheckOfALevelThatCannotBeRemoved_LogsNothing_AndTheRemovalDoes()
	{
		string root = Path.Combine(Path.GetTempPath(), "Project");
		string script = Path.Combine(root, "gameflow.json5");
		var snapshots = new FakeSnapshots();
		var workspace = new ScriptWorkspace(root, root, root, new ScriptEngineProfile(new("trx"), [], [], [], [], s_integrationId), new ScriptResourceLocator(AppContext.BaseDirectory)) { MainScriptFile = script };
		var log = new CapturingLoggerProvider();
		Router router = Router.Create(new TrxScriptIntegration(workspace, snapshots, log.CreateLogger("integration")), log);

		snapshots.Files[script] = "{\n\"levels\": [\n{\"title\": \"Temple\"},\n{\"title\": \"Temple\"},\n]\n}\n";

		Assert.AreEqual((true, false), await router.Requests.CheckLevelChangesAsync("Temple"));
		Assert.AreEqual(0, log.Entries.Count(static entry => entry.Level >= LogLevel.Information));

		Assert.IsFalse(await router.Requests.RemoveLevelAsync("Temple"));
		StringAssert.Contains(log.Entries.Single(static entry => entry.Level == LogLevel.Warning).Message, "Temple");
	}

	[TestMethod]
	public async Task PluginEntryAndNgString_ReachTheOptionalTrngInterface()
	{
		var integration = new FakeIntegration();
		Router router = Router.Create(integration);

		await router.Requests.AddPluginEntryAsync("Plugin_Video");
		await router.Requests.AddNgStringAsync("Plugin_Video");

		CollectionAssert.AreEqual(new[] { "plugin:Plugin_Video", "ngString:Plugin_Video" }, integration.Calls);
		Assert.AreEqual(2, router.Sink.Applied.Count);
	}

	[TestMethod]
	public async Task PluginEntry_ForAnIntegrationWithoutTheTrngInterface_ChangesNothing()
	{
		var integration = new PlainIntegration();
		Router router = Router.Create(integration);

		await router.Requests.AddPluginEntryAsync("Plugin_Video");
		await router.Requests.AddNgStringAsync("Plugin_Video");

		Assert.AreEqual(0, router.Sink.Applied.Count);
		Assert.AreEqual(0, router.ExternalChanges);
	}

	[TestMethod]
	public async Task RegisterRenamePlugin_WithoutAnIntegration_ChangeNothingAndThrowNothing()
	{
		Router router = Router.Create(integration: null);

		Assert.IsFalse(await router.Requests.RegisterLevelAsync(s_level));
		Assert.IsFalse(await router.Requests.RenameLevelAsync("a", "b"));
		Assert.AreEqual((false, false), await router.Requests.CheckLevelChangesAsync("a"));
		await router.Requests.AddPluginEntryAsync("p");
		await router.Requests.AddNgStringAsync("s");

		Assert.AreEqual(0, router.Sink.Applied.Count);
	}

	[TestMethod]
	public async Task AnEmptyEdit_IsNotApplied_AndRaisesNoExternalChange()
	{
		var integration = new FakeIntegration { EditIsEmpty = true };
		Router router = Router.Create(integration);

		Assert.IsFalse(await router.Requests.RegisterLevelAsync(s_level));
		Assert.IsFalse(await router.Requests.RenameLevelAsync("Temple", "Palace"));

		Assert.AreEqual(0, router.Sink.Applied.Count);
		Assert.AreEqual(0, router.ExternalChanges);
	}

	[TestMethod]
	public async Task PluginsChanged_ReachesEveryListenerInOrder()
	{
		var calls = new List<string>();
		Router router = Router.Create(new FakeIntegration(), new RecordingListener("catalog", calls), new RecordingListener("diagnostics", calls));

		await router.Requests.PluginsChangedAsync();

		CollectionAssert.AreEqual(new[] { "catalog", "diagnostics" }, calls);
	}

	[TestMethod]
	public async Task AFailingSink_FailsTheRequest()
	{
		Router router = Router.Create(new FakeIntegration(), sink: new UnavailableWorkspaceEditSink());

		await Assert.ThrowsExceptionAsync<NotSupportedException>(() => router.Requests.RegisterLevelAsync(s_level));
	}

	[TestMethod]
	public async Task TheProjectScope_ResolvesTheRouterAsTheRequestsOfTheHost()
	{
		var integration = new FakeIntegration();
		var services = new ServiceCollection();
		services.AddStudioTestOptions();
		services.AddScriptingStudio(new UiDispatcherStub());
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddSingleton(WpfTestHost.Themes);
		services.AddScoped<IScriptIntegrationFactory>(_ => new FakeFactory(integration));
		await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

		// The bundled TR4 profile names its own integration, not the fake one, so the fake factory is never asked and the request gets the real answer for a project without the level.
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource { GameVersion = TRVersion.Game.TR4 });

		LevelScriptStatus status = await host.Requests.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new LevelScriptStatus(false, false), status);
		Assert.AreEqual(0, integration.Calls.Count);
	}

	[TestMethod]
	public async Task ChangeText_AppliesTheReplacementsThatTheCallerWorkedOutFromTheCurrentTextInOneEdit()
	{
		Router router = Router.Create(integration: null);

		router.Snapshots.Files[@"C:\P\Engine\cfg\gameflow.json5"] = "{\r\n  \"main_menu_picture\": \"title.webp\",\r\n}";

		string? seen = null;

		bool changed = await router.Requests.ChangeTextAsync(
			@"C:\P\Engine\cfg\gameflow.json5",
			text =>
			{
				seen = text;

				int offset = text.IndexOf("title.webp", StringComparison.Ordinal);

				return [new ScriptTextChange(offset, "title.webp".Length, "title.png")];
			},
			"Rename the picture");

		Assert.IsTrue(changed);
		Assert.AreEqual("{\r\n  \"main_menu_picture\": \"title.webp\",\r\n}", seen);
		CollectionAssert.AreEqual(new[] { "Rename the picture" }, router.Sink.Applied);
		TextDocumentEdit document = router.Sink.Edits.Single().DocumentEdits.Single();
		TextEdit edit = document.TextEdits.Single();

		Assert.AreEqual("title.png", edit.NewText);
		Assert.AreEqual(new TextPosition(1, 24), edit.Range.Start);
		Assert.AreEqual(new TextPosition(1, 34), edit.Range.End);
		Assert.AreEqual(1, router.ExternalChanges, "The studio draws attention to the file that changed in the background.");
	}

	[TestMethod]
	public async Task ChangeText_OfAFileThatIsNotThere_OrACallerThatRefuses_ChangesNothing()
	{
		Router router = Router.Create(integration: null);

		router.Snapshots.Files[@"C:\P\a.txt"] = "text";

		bool missing = await router.Requests.ChangeTextAsync(@"C:\P\none.txt", _ => [new ScriptTextChange(0, 1, "x")], "Change");
		bool refused = await router.Requests.ChangeTextAsync(@"C:\P\a.txt", _ => null, "Change");
		bool nothing = await router.Requests.ChangeTextAsync(@"C:\P\a.txt", _ => [], "Change");

		Assert.IsFalse(missing);
		Assert.IsFalse(refused);
		Assert.IsTrue(nothing, "The file says what it should already.");
		Assert.AreEqual(0, router.Sink.Applied.Count);
	}

	[TestMethod]
	public async Task HasUnsavedChanges_AsksTheSourceOfTheDocuments_AndAnUnknownFileHasNone()
	{
		Router router = Router.Create(integration: null);

		router.Snapshots.Unsaved.Add(@"C:\P\Script\Gameflow.lua");

		Assert.IsTrue(await router.Requests.HasUnsavedChangesAsync(@"C:\P\Script\Gameflow.lua"));
		Assert.IsFalse(await router.Requests.HasUnsavedChangesAsync(@"C:\P\Script\Strings.lua"), "A file that is saved, or not open, has no unsaved changes.");
	}

	[TestMethod]
	public async Task OpenAt_JumpsTheWayAGoToDefinitionDoes_ToTheZeroBasedPlaceInTheFile()
	{
		Router router = Router.Create(integration: null);

		bool opened = await router.Requests.OpenAtAsync(@"C:\P\Script\Gameflow.lua", line: 41, column: 6);

		Assert.IsTrue(opened);

		NavigationTarget target = router.Navigation.Targets.Single();

		Assert.AreEqual(DocumentUri.FromLocalPath(@"C:\P\Script\Gameflow.lua"), target.Document);
		Assert.AreEqual(new TextPositionRange(new TextPosition(41, 6), new TextPosition(41, 6)), target.Range, "The caret goes there and nothing is selected.");
	}

	[TestMethod]
	public async Task OpenAt_OfAFileThatCannotBeOpened_SaysSo_AndANegativePlaceIsRefused()
	{
		Router router = Router.Create(integration: null);

		router.Navigation.Result = false;

		Assert.IsFalse(await router.Requests.OpenAtAsync(@"C:\P\gone.lua", 0, 0));
		await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => router.Requests.OpenAtAsync(@"C:\P\a.lua", -1, 0));
	}

	[TestMethod]
	public void TheHostRequests_AreTheRouterOfItsScope_NotTheApplicationsRelay()
	{
		// TombIDE registers its own IScriptingStudioRequests (the relay that the shell resolves) after the studio; the host must not answer with it,
		// or the relay forwards to itself.
		var relay = new RelayStub();
		var services = new ServiceCollection();
		services.AddStudioTestOptions();
		services.AddScriptingStudio(new UiDispatcherStub());
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddSingleton(WpfTestHost.Themes);
		services.AddSingleton<IScriptingStudioRequests>(relay);
		using ServiceProvider provider = services.BuildServiceProvider();

		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource());

		Assert.AreNotSame(relay, host.Requests);
		Assert.IsInstanceOfType(host.Requests, typeof(ScriptRequestRouter));
	}

	private static readonly ScriptIntegrationId s_integrationId = new("fake");

	private sealed class Router
	{
		public required IScriptingStudioRequests Requests { get; init; }

		public required RecordingSink Sink { get; init; }

		public required FakeSnapshots Snapshots { get; init; }

		public required RecordingNavigation Navigation { get; init; }

		public int ExternalChanges { get; set; }

		public static Router Create(IEngineScriptIntegration? integration, params IStudioPluginsListener[] listeners)
			=> Create(integration, new RecordingSink(), listeners);

		public static Router Create(IEngineScriptIntegration integration, CapturingLoggerProvider log)
			=> Build(integration, new RecordingSink(), new RecordingSink(), [], log);

		public static Router Create(IEngineScriptIntegration? integration, IWorkspaceEditSink sink, params IStudioPluginsListener[] listeners)
			=> Build(integration, sink as RecordingSink ?? new RecordingSink(), sink, listeners);

		private static Router Build(IEngineScriptIntegration? integration, RecordingSink recording, IWorkspaceEditSink sink, IStudioPluginsListener[] listeners, CapturingLoggerProvider? log = null)
		{
			var profile = new ScriptEngineProfile(new("trng"), [], [], [], [], integration is null ? null : s_integrationId);
			var workspace = new ScriptWorkspace(@"C:\P", @"C:\P\Script", @"C:\P\Engine", profile, new ScriptResourceLocator(AppContext.BaseDirectory));
			IScriptIntegrationFactory[] factories = integration is null ? [] : [new FakeFactory(integration)];
			var scope = new ProjectScope();
			scope.Initialize(new FakeProjectSource());

			var snapshots = new FakeSnapshots();
			var navigation = new RecordingNavigation();
			var router = new ScriptRequestRouter(workspace, factories, sink, listeners, scope, snapshots, navigation, LoggerFactory.Create(builder => builder.AddProvider(log ?? new CapturingLoggerProvider())).CreateLogger<ScriptRequestRouter>());
			var result = new Router { Requests = router, Sink = recording, Snapshots = snapshots, Navigation = navigation };
			scope.ExternalContentChanged += (_, _) => result.ExternalChanges++;

			return result;
		}
	}

	private sealed class RelayStub : IScriptingStudioRequests
	{
		public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult(new LevelScriptStatus(true, true));

		public Task<bool> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult((true, true));

		public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task<bool> ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public Task<bool> OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);
	}

	private sealed class RecordingNavigation : INavigationService
	{
		public List<NavigationTarget> Targets { get; } = [];

		public bool Result { get; set; } = true;

		public Task<bool> GoToAsync(NavigationTarget target, NavigationOptions? options = null, CancellationToken cancellationToken = default)
		{
			Targets.Add(target);

			return Task.FromResult(Result);
		}
	}

	private sealed class FakeSnapshots : IDocumentSnapshotSource, IUnsavedDocumentSource
	{
		public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

		/// <summary>The files that are open with unsaved changes.</summary>
		public HashSet<string> Unsaved { get; } = new(StringComparer.OrdinalIgnoreCase);

		public Task<bool> HasUnsavedChangesAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult(Unsaved.Contains(filePath));

		public Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<ITextSnapshot?>(Files.TryGetValue(filePath, out string? text) ? new StringTextSnapshot(text) : null);
	}

	private sealed class RecordingSink : IWorkspaceEditSink
	{
		public List<string> Applied { get; } = [];

		public List<WorkspaceEdit> Edits { get; } = [];

		public Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken)
		{
			Applied.Add(description);
			Edits.Add(edit);

			return Task.CompletedTask;
		}
	}

	private sealed class RecordingListener(string name, List<string> calls) : IStudioPluginsListener
	{
		public Task OnPluginsChangedAsync(CancellationToken cancellationToken)
		{
			calls.Add(name);

			return Task.CompletedTask;
		}
	}

	private sealed class FakeFactory(IEngineScriptIntegration integration) : IScriptIntegrationFactory
	{
		public ScriptIntegrationId Id => s_integrationId;

		public IEngineScriptIntegration Create(ScriptWorkspace workspace)
			=> integration;
	}

	private class PlainIntegration : IEngineScriptIntegration
	{
		public List<string> Calls { get; } = [];

		public bool EditIsEmpty { get; init; }

		public LevelScriptStatus Status { get; init; } = new(false, false);

		public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
		{
			Calls.Add("status:" + levelName);

			return Task.FromResult(Status);
		}

		public Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken)
		{
			Calls.Add($"register:{level.LevelName}/{level.DataFileName}/{level.AmbientSoundId}/{level.Horizon}");

			return Task.FromResult(Edit());
		}

		public Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
		{
			Calls.Add($"rename:{oldName}>{newName}");

			return Task.FromResult(Edit());
		}

		public Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
		{
			Calls.Add("remove:" + levelName);

			return Task.FromResult(Edit());
		}

		protected WorkspaceEdit Edit()
			=> EditIsEmpty ? new WorkspaceEdit([]) : new WorkspaceEdit([new CreateFile(DocumentUri.FromLocalPath(@"C:\P\Script\New.txt"))]);
	}

	private sealed class FakeIntegration : PlainIntegration, ITrngScriptIntegration
	{
		public Task<WorkspaceEdit> AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken)
		{
			Calls.Add("plugin:" + pluginName);

			return Task.FromResult(Edit());
		}

		public Task<WorkspaceEdit> AddNgStringAsync(string text, CancellationToken cancellationToken)
		{
			Calls.Add("ngString:" + text);

			return Task.FromResult(Edit());
		}
	}
}
