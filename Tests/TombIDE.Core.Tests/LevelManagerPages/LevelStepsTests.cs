using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The changes of the levels with what belongs to them: the list of the Level Manager shows the change before the step ends, and scripts that fail leave the level changed.
/// </summary>
[TestClass]
public class LevelStepsTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;
	private LevelSteps _steps = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
		_steps = new LevelSteps(_parts.LevelServices.Creator, _parts.LevelServices.Importer, _parts.LevelServices.Levels, _parts.LevelServices.Renamer);
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task ANewLevelIsInTheListAndInTheScripts()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		(LevelCreationResult result, ScriptStepResult scripts) = await _steps.CreateAsync(session, Request("Glass Observatory", inScript: true));

		Assert.AreEqual(ScriptStepKind.Done, scripts.Kind);
		CollectionAssert.Contains(_scripts.Calls, "register Glass Observatory");
		Assert.IsTrue(Rows(session).Any(row => row.Level.Directory == result.Level.Directory));
	}

	[TestMethod]
	public async Task ALevelThatStaysOutOfTheScriptsAsksNothingOfThem()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		(_, ScriptStepResult scripts) = await _steps.CreateAsync(session, Request("Glass Observatory", inScript: false));

		Assert.AreEqual(ScriptStepKind.NotNeeded, scripts.Kind);
		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("register", StringComparison.Ordinal)));
	}

	[TestMethod]
	public async Task ScriptsThatFailLeaveTheLevelAndGiveTheReason()
	{
		_scripts.RegisterFailure = new IOException("The script is in use.");

		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		(LevelCreationResult result, ScriptStepResult scripts) = await _steps.CreateAsync(session, Request("Glass Observatory", inScript: true));

		Assert.AreEqual(ScriptStepKind.Failed, scripts.Kind);
		Assert.AreSame(_scripts.RegisterFailure, scripts.Failure);
		Assert.IsTrue(session.Session.Project.ListLevels().Any(level => level.Directory == result.Level.Directory));
	}

	[TestMethod]
	public async Task ANameThatIsTakenChangesNothingAndReachesTheCaller()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		int before = session.Session.Project.ListLevels().Count;
		string taken = session.Session.Project.ListLevels()[0].Name;

		_ = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _steps.CreateAsync(session, Request(taken, inScript: true)));

		Assert.AreEqual(before, session.Session.Project.ListLevels().Count);
		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("register", StringComparison.Ordinal)));
	}

	[TestMethod]
	public async Task ARenamedLevelIsRenamedInTheScriptsToo()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		ProjectLevel level = session.Session.Project.ListLevels()[0];

		(LevelRenameResult result, ScriptStepResult scripts) = await _steps.RenameAsync(session, level, new LevelRenameRequest("Old Harbor", RenameFolder: false, RenameScriptEntries: true));

		Assert.AreEqual("Old Harbor", result.NewName);
		Assert.AreEqual(ScriptStepKind.Done, scripts.Kind);
		CollectionAssert.Contains(_scripts.Calls, $"rename {level.Name} Old Harbor");
		Assert.IsTrue(Rows(session).Any(static row => row.Level.Name == "Old Harbor"));
	}

	private static NewLevelRequest Request(string name, bool inScript)
		=> new() { Name = name, DataFileName = "observatory", GenerateScript = inScript, AmbientSoundId = 0, EnableHorizon = false };

	private static IEnumerable<LevelRowViewModel> Rows(ProjectSessionViewModel session)
		=> ((LevelManagerPageViewModel)session.GetPage(ShellPageIds.Levels)!).List.AllRows;
}
