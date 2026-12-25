using TombIDE.Agent;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombIDE.Tests.Agent;

/// <summary>
/// Opening a level in Tomb Editor for an agent: the answer names the running editor that has the level, and the switch of its agents is read and never changed.
/// </summary>
[TestClass]
public class LevelEditorCommandsTests
{
	private ShellParts _parts = null!;
	private AgentCommandRunner _runner = null!;
	private AgentInstanceRegistry _instances = null!;
	private AgentSwitchState _switch;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_instances = new AgentInstanceRegistry(Path.Combine(_parts.Workspace.Root, AgentInstanceRegistry.FolderName));
		_switch = AgentSwitchState.On;
		_runner = new AgentCommandRunner(new LevelEditorCommands(_parts.Shell, new LevelEditorLauncher(_parts.LevelServices.Tools, _parts.Starter), new AgentInstanceLookup(_instances, _ => _switch, TimeProvider.System)));

		string program = _parts.LevelServices.Tools.Paths[0];

		_ = Directory.CreateDirectory(Path.GetDirectoryName(program) ?? string.Empty);
		File.WriteAllText(program, "program");
	}

	[TestCleanup]
	public void Delete()
	{
		_runner.Dispose();
		_parts.Dispose();
	}

	[TestMethod]
	public async Task TheEditorThatOpensTheLevelIsNamed_AndIsNotStartedAgain()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		string file = LevelFiles.ResolveMain(session.Session.Project.ListLevels()[0]) ?? throw new AssertFailedException("No level file.");

		_parts.Starter.OnStart = () => _instances.Publish(AgentInstance.OfCurrentProcess("tombeditor.abc123", AgentTools.TombEditorId, file));

		OpenInTombEditorResult opened = await _runner.ReadAsync<OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden"));

		Assert.AreEqual(LevelEditorAccess.Ready, opened.Access);
		Assert.AreEqual("tombeditor.abc123", opened.Instance);
		Assert.AreEqual(file, opened.File);
		Assert.IsTrue(opened.Started);
		Assert.IsFalse(opened.AlreadyOpen);

		OpenInTombEditorResult again = await _runner.ReadAsync<OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden"));

		Assert.IsTrue(again.AlreadyOpen);
		Assert.AreEqual("tombeditor.abc123", again.Instance);
		Assert.AreEqual(1, _parts.Starter.Programs.Count);
	}

	[TestMethod]
	public async Task ALevelOpensInAWindowOfItsOwn_WhenTheAgentAsksForOne()
	{
		_ = await _parts.OpenAsync("Verdant Temple");
		_switch = AgentSwitchState.Off;

		_ = await _runner.ReadAsync<OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden"));
		_ = await _runner.ReadAsync<OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden", NewWindow: true));

		CollectionAssert.DoesNotContain(_parts.Starter.Programs[0].Arguments, "--new-window");
		CollectionAssert.Contains(_parts.Starter.Programs[1].Arguments, "--new-window");
	}

	[TestMethod]
	public async Task WithTheAgentsOfTheEditorOff_TheLevelOpensForTheUserOnly()
	{
		_ = await _parts.OpenAsync("Verdant Temple");
		_switch = AgentSwitchState.Off;

		OpenInTombEditorResult opened = await _runner.ReadAsync<OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden"));

		Assert.AreEqual(LevelEditorAccess.AgentsOff, opened.Access);
		Assert.IsNull(opened.Instance);
		Assert.IsTrue(opened.Started);
	}

	[TestMethod]
	public async Task ALevelWithoutAFile_OrAnEditorThatDoesNotStart_IsRefused()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		_parts.Starter.Failure = new IOException("blocked");

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden")), "could not be started");

		Directory.Delete(session.Session.Project.ListLevels()[0].Directory, recursive: true);

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.OpenLevelInTombEditor, new OpenInTombEditorArguments("Moss Garden")), nameof(LevelHealth.FolderMissing));
	}
}
