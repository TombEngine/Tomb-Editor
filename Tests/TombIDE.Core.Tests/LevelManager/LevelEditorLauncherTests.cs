using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// Opening a level in Tomb Editor, which Open Level of the Level Manager and the command of an agent share.
/// </summary>
[TestClass]
public class LevelEditorLauncherTests
{
	[TestMethod]
	public void ALevelIsOpenedWithTheFileThatItOpens_AndOneWithoutAFileStartsNothing()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");
		ProjectLevel level = Documents.ProjectOf(fixture).ListLevels()[0];
		string program = Path.Combine(workspace.Root, "ide", LevelEditorLauncher.ProgramName);
		var starter = new FakeProgramStarter();
		var launcher = new LevelEditorLauncher(new SuiteTools([program]), starter);

		LevelEditorStart start = launcher.Prepare(level);

		Assert.IsTrue(start.IsReady);
		Assert.AreEqual(LevelFiles.ResolveMain(level), start.File);
		Assert.AreEqual(0, starter.Programs.Count, "Preparing starts nothing.");
		Assert.IsTrue(launcher.Start(start));
		Assert.AreEqual(program, starter.Programs.Single().FileName);
		CollectionAssert.AreEqual(new[] { start.File }, starter.Programs.Single().Arguments);

		Assert.IsTrue(launcher.Start(start, newWindow: true));
		CollectionAssert.AreEqual(new[] { start.File, "--new-window" }, starter.Programs[1].Arguments, "The editor looks for the file in the first argument.");

		foreach (string file in Directory.GetFiles(level.Directory, "*.prj2"))
			File.Delete(file);

		LevelEditorStart empty = launcher.Prepare(level);

		Assert.AreNotEqual(LevelHealth.Ok, empty.Health);
		Assert.IsFalse(launcher.Start(empty));
		Assert.IsNull(new LevelEditorLauncher(new SuiteTools([]), starter).Prepare(level).Program);
		Assert.AreEqual(2, starter.Programs.Count);
	}
}
