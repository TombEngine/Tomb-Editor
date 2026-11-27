using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Wpf.Studio;
using TombLib.Scripting.Integration;
using CoreLevelStatus = TombIDE.Core.LevelManager.LevelScriptStatus;
using StudioLevelStatus = TombLib.Scripting.Integration.LevelScriptStatus;

namespace TombIDE.Wpf.Tests.Studio;

/// <summary>
/// What Core produces (<see cref="ScriptRegistration"/>, <see cref="PluginScriptRequest"/>) reaches the studio of the session as the studio's own requests, and what the studio reports comes
/// back as the Core type (plan step 8.1). Each session has a mapper over its own studio.
/// </summary>
[TestClass]
public class StudioRequestMapperTests
{
	[TestMethod]
	public async Task ALevelRegistration_BecomesTheLevelRegistrationOfTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio);

		await mapper.RegisterLevelAsync(new ScriptRegistration("Temple", "temple", 123, Horizon: true));

		LevelRegistration registered = studio.Registered.Single();

		Assert.AreEqual("Temple", registered.LevelName);
		Assert.AreEqual("temple", registered.DataFileName);
		Assert.AreEqual(123, registered.AmbientSoundId);
		Assert.IsTrue(registered.Horizon);
		Assert.IsNull(registered.Extras);
	}

	[TestMethod]
	public async Task TheStatusOfTheStudio_IsTheStatusOfCore()
	{
		var studio = new RecordingStudioRequests { Status = new StudioLevelStatus(ScriptEntryDefined: true, StringDefined: false) };
		var mapper = new StudioRequestMapper(studio);

		CoreLevelStatus status = await mapper.GetLevelStatusAsync("Temple");

		Assert.AreEqual(new CoreLevelStatus(true, false), status);
		CollectionAssert.AreEqual(new[] { "status Temple" }, studio.Calls);
	}

	[TestMethod]
	public async Task ARenameAndAPluginsChangedNotice_ReachTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio);

		await mapper.RenameLevelAsync("Temple", "Palace");
		await mapper.PluginsChangedAsync();

		CollectionAssert.AreEqual(new[] { "rename Temple Palace", "plugins changed" }, studio.Calls);
	}

	[TestMethod]
	public async Task ANewPlugin_IsNamedInTheScriptAndGetsItsString_InThatOrder()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio);

		await mapper.AddPluginAsync(new PluginScriptRequest("Plugin_Video"));

		CollectionAssert.AreEqual(new[] { "plugin entry Plugin_Video", "ng string Plugin_Video" }, studio.Calls);
	}

	[TestMethod]
	public async Task TheRequestsOfTwoSessions_ReachTheirOwnStudioAndNoOther()
	{
		var first = new RecordingStudioRequests();
		var second = new RecordingStudioRequests();
		var firstMapper = new StudioRequestMapper(first);
		var secondMapper = new StudioRequestMapper(second);

		await firstMapper.RegisterLevelAsync(new ScriptRegistration("In First", "first", 1, Horizon: false));
		await secondMapper.RenameLevelAsync("Old", "New");

		CollectionAssert.AreEqual(new[] { "register In First" }, first.Calls);
		CollectionAssert.AreEqual(new[] { "rename Old New" }, second.Calls);
	}

	[TestMethod]
	public async Task ACancellationToken_ReachesTheStudio()
	{
		var studio = new RecordingStudioRequests();
		var mapper = new StudioRequestMapper(studio);
		using var cancellation = new CancellationTokenSource();

		await mapper.RenameLevelAsync("A", "B", cancellation.Token);

		Assert.AreEqual(cancellation.Token, studio.LastToken);
	}

	private sealed class RecordingStudioRequests : IScriptingStudioRequests
	{
		public List<string> Calls { get; } = [];

		public List<LevelRegistration> Registered { get; } = [];

		public StudioLevelStatus Status { get; set; } = new(false, false);

		public CancellationToken LastToken { get; private set; }

		public Task<StudioLevelStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
		{
			Calls.Add("status " + levelName);

			return Task.FromResult(Status);
		}

		public Task RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
		{
			Registered.Add(level);
			Calls.Add("register " + level.LevelName);

			return Task.CompletedTask;
		}

		public Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		{
			LastToken = cancellationToken;
			Calls.Add($"rename {oldName} {newName}");

			return Task.CompletedTask;
		}

		public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
		{
			Calls.Add("plugin entry " + pluginName);

			return Task.CompletedTask;
		}

		public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
		{
			Calls.Add("ng string " + text);

			return Task.CompletedTask;
		}

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		{
			Calls.Add("plugins changed");

			return Task.CompletedTask;
		}
	}
}
