using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombLib.LevelData;
using TombLib.Scripting;
using TombLib.Scripting.Integration;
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

		await router.Requests.RegisterLevelAsync(s_level);

		CollectionAssert.AreEqual(new[] { "register:Temple/temple/123/True" }, integration.Calls);
		CollectionAssert.AreEqual(new[] { "Register level Temple" }, router.Sink.Applied);
		Assert.AreEqual(1, router.ExternalChanges);
	}

	[TestMethod]
	public async Task RenameLevel_ReachesTheIntegration_AndTheEditIsAppliedOnce()
	{
		var integration = new FakeIntegration();
		Router router = Router.Create(integration);

		await router.Requests.RenameLevelAsync("Temple", "Palace");

		CollectionAssert.AreEqual(new[] { "rename:Temple>Palace" }, integration.Calls);
		CollectionAssert.AreEqual(new[] { "Rename level Temple to Palace" }, router.Sink.Applied);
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

		await router.Requests.RegisterLevelAsync(s_level);
		await router.Requests.RenameLevelAsync("a", "b");
		await router.Requests.AddPluginEntryAsync("p");
		await router.Requests.AddNgStringAsync("s");

		Assert.AreEqual(0, router.Sink.Applied.Count);
	}

	[TestMethod]
	public async Task AnEmptyEdit_IsNotApplied_AndRaisesNoExternalChange()
	{
		var integration = new FakeIntegration { EditIsEmpty = true };
		Router router = Router.Create(integration);

		await router.Requests.RegisterLevelAsync(s_level);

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
		services.AddScriptingStudioNext(new UiDispatcherStub());
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
		services.AddScoped<IScriptIntegrationFactory>(_ => new FakeFactory(integration));
		await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

		// The bundled profiles name no integration yet (phase 6), so the host answers with its default for a project without one.
		IScriptingStudioHost host = provider.GetRequiredService<IScriptingStudioHostFactory>().Create(new FakeProjectSource { GameVersion = TRVersion.Game.TR4 });

		LevelScriptStatus status = await host.Requests.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new LevelScriptStatus(false, false), status);
		Assert.AreEqual(0, integration.Calls.Count);
	}

	[TestMethod]
	public void TheHostRequests_AreTheRouterOfItsScope_NotTheApplicationsRelay()
	{
		// TombIDE registers its own IScriptingStudioRequests (the relay that ProjectMaster resolves) after the studio; the host must not answer with it,
		// or the relay forwards to itself.
		var relay = new RelayStub();
		var services = new ServiceCollection();
		services.AddScriptingStudioNext(new UiDispatcherStub());
		services.AddSingleton<TombLib.WPF.Services.Abstract.ILocalizationService, StubLocalization>();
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

		public int ExternalChanges { get; set; }

		public static Router Create(IEngineScriptIntegration? integration, params IStudioPluginsListener[] listeners)
			=> Create(integration, new RecordingSink(), listeners);

		public static Router Create(IEngineScriptIntegration? integration, IWorkspaceEditSink sink, params IStudioPluginsListener[] listeners)
			=> Build(integration, sink as RecordingSink ?? new RecordingSink(), sink, listeners);

		private static Router Build(IEngineScriptIntegration? integration, RecordingSink recording, IWorkspaceEditSink sink, IStudioPluginsListener[] listeners)
		{
			var profile = new ScriptEngineProfile(new("trng"), [], [], [], [], integration is null ? null : s_integrationId);
			var workspace = new ScriptWorkspace(@"C:\P", @"C:\P\Script", @"C:\P\Engine", profile, new ScriptResourceLocator(AppContext.BaseDirectory));
			IScriptIntegrationFactory[] factories = integration is null ? [] : [new FakeFactory(integration)];
			var scope = new ProjectScope();
			scope.Initialize(new FakeProjectSource());

			var router = new ScriptRequestRouter(workspace, factories, sink, listeners, scope, NullLogger<ScriptRequestRouter>.Instance);
			var result = new Router { Requests = router, Sink = recording };
			scope.ExternalContentChanged += (_, _) => result.ExternalChanges++;

			return result;
		}
	}

	private sealed class RelayStub : IScriptingStudioRequests
	{
		public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult(new LevelScriptStatus(true, true));

		public Task RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
			=> Task.CompletedTask;
	}

	private sealed class RecordingSink : IWorkspaceEditSink
	{
		public List<string> Applied { get; } = [];

		public Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken)
		{
			Applied.Add(description);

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
