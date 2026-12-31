using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The level and plugin commands of an agent hold the project until they answer, as the pages do, and a cancellation that comes after the change neither leaves the scripts out nor hides the answer.
/// </summary>
[TestClass]
public class BusyProjectCommandsTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task ALevelThatIsMadeHoldsTheProject_AndACancelAfterItKeepsTheScriptsAndTheAnswer()
	{
		using var cancellation = new CancellationTokenSource();
		var gate = new TaskCompletionSource();
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		using var runner = new AgentCommandRunner(new LevelCommands(
			_parts.Shell,
			new HeldCreator(_parts.LevelServices.Creator, gate.Task, cancellation.Cancel),
			_parts.LevelServices.Importer,
			_parts.LevelServices.Levels,
			_parts.LevelServices.Renamer,
			_parts.Text));

		Task<LevelChangeResult> running = runner.ReadAsync<LevelChangeResult>(AgentCommandIds.CreateLevel, new CreateLevelArguments("Glass Observatory", AddToScript: true), cancellation.Token);

		Assert.IsTrue(session.HasOperation);
		Assert.IsFalse(await _parts.Shell.CloseSessionAsync(session));
		StringAssert.Contains(await runner.RefusedAsync(AgentCommandIds.DeleteLevel, new LevelArguments("Moss Garden")), "busy");

		gate.SetResult();

		LevelChangeResult created = await running;

		Assert.AreEqual("Glass Observatory", created.Level.Name);
		CollectionAssert.Contains(_scripts.Calls, "register Glass Observatory");
		Assert.IsFalse(session.HasOperation);
	}

	[TestMethod]
	public async Task AProjectThatCannotOpenBecauseTheProgramEndsSaysSo()
	{
		string file = _parts.CreateProject("Verdant Temple");

		Assert.IsTrue(await _parts.Shell.CloseAllToEndAsync());

		CommandUnavailableException refused = await Assert.ThrowsExceptionAsync<CommandUnavailableException>(() => ProjectCommands.OpenAsync(_parts.Shell, file, CancellationToken.None));

		Assert.AreEqual("TombIDE is being closed, so no project can be opened now.", refused.Message);
	}

	[TestMethod]
	public async Task APluginThatIsInstalledHoldsTheProject()
	{
		string source = Path.Combine(_parts.Workspace.Root, "downloaded", "Lanterns");

		_ = FixtureProjects.WriteText(source, "plugin_lanterns.dll", "dll");
		_ = FixtureProjects.WriteText(source, "plugin_lanterns.btn", "NAME#Lanterns");

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		var held = new GatedPluginService(_parts.Plugins.Inner);
		using var runner = new AgentCommandRunner(new PluginCommands(_parts.Shell, held, _parts.Text));

		Task<PluginChangeResult> running = runner.ReadAsync<PluginChangeResult>(AgentCommandIds.InstallPlugin, new InstallPluginArguments(source));

		await held.Started.Task;

		Assert.IsTrue(session.HasOperation);
		Assert.IsFalse(await _parts.Shell.CloseSessionAsync(session));

		held.Gate.SetResult();

		Assert.AreEqual("Lanterns", (await running).Plugin.Name);
		Assert.IsFalse(session.HasOperation);
	}

	// Waits before it makes the level, and tells when it is made.
	private sealed class HeldCreator(ILevelCreator inner, Task gate, Action made) : ILevelCreator
	{
		public Task<LevelCreationResult> CreateAsync(Project project, NewLevelRequest request, CancellationToken cancellationToken = default)
			=> CreateAsync(() => project, request, cancellationToken);

		public async Task<LevelCreationResult> CreateAsync(Func<Project> currentProject, NewLevelRequest request, CancellationToken cancellationToken = default)
		{
			await gate;

			LevelCreationResult result = await inner.CreateAsync(currentProject, request, cancellationToken);

			made();

			return result;
		}
	}
}
