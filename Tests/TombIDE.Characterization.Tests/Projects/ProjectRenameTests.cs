using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// Project rename of the legacy code (<c>IGameProject.Rename</c> followed by <c>Save</c>, as the rename form does it). The project file keeps the name of the
/// engine executable whatever the project is called (research item 16); the rewrite names it after the project (plan section 2, flagged in section 6), so this
/// is the expected value of the legacy behaviour. Plan step 0.4.
/// </summary>
[TestClass]
public class ProjectRenameTests
{
	private static readonly Dictionary<string, ProjectLayout> s_layouts = ExpectedResults.Load<Dictionary<string, ProjectLayout>>("project-layout.json");

	public static IEnumerable<object[]> EngineKeys
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void RenamingTheProjectWithItsFolderKeepsTheExecutableBasedProjectFileName(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);
		string newRoot = Path.Combine(fixture.Parent, "Renamed Project");

		project.Rename("Renamed Project", renameDirectory: true);
		project.Save();

		Assert.AreEqual("Renamed Project", project.Name);
		Assert.AreEqual(newRoot, project.DirectoryPath);
		Assert.IsFalse(Directory.Exists(fixture.Root));

		string[] projectFiles = Directory.GetFiles(newRoot, "*.trproj");

		CollectionAssert.AreEqual(new[] { Path.Combine(newRoot, s_layouts[engineId].TrprojFileName) }, projectFiles);
	}

	[TestMethod]
	public void ARenamedProjectReadsBackWithItsNewNameAndMovedPaths()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng);
		IGameProject project = LegacyProjects.Open(fixture);
		string newRoot = Path.Combine(fixture.Parent, "Renamed Project");

		project.Rename("Renamed Project", renameDirectory: true);
		project.Save();

		IGameProject reread = GameProjectBase.FromTrproj(Path.Combine(newRoot, "tomb4.trproj"));

		Assert.AreEqual("Renamed Project", reread.Name);
		Assert.AreEqual(Path.Combine(newRoot, "Levels"), reread.LevelsDirectoryPath);
		Assert.AreEqual(Path.Combine(newRoot, "Script"), reread.GetScriptRootDirectory());
		Assert.AreEqual(Path.Combine(newRoot, "Plugins"), reread.PluginsDirectoryPath);

		// The external level is not in the project folder, so its path does not move.
		Assert.IsTrue(reread.GetAllValidLevelProjects().Any(level => level.DirectoryPath == Path.Combine(fixture.Parent, "External Levels", "Harbor Vault")));
	}

	[TestMethod]
	public void RenamingTheProjectWithoutItsFolderOnlyChangesTheName()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		project.Rename("Renamed Project", renameDirectory: false);
		project.Save();

		Assert.AreEqual("Renamed Project", project.Name);
		Assert.AreEqual(fixture.Root, project.DirectoryPath);
		Assert.AreEqual("Renamed Project", GameProjectBase.FromTrproj(fixture.TrprojPath).Name);
		Assert.AreEqual(1, Directory.GetFiles(fixture.Root, "*.trproj").Length);
	}

	[TestMethod]
	public void TheProjectFileIsNotRenamedByRenamingTheProject_KnownGap()
	{
		// Plan section 2: the rewrite names the file after the project and renames it with the project.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		project.Rename("Renamed Project", renameDirectory: false);
		project.Save();

		Assert.IsFalse(File.Exists(fixture.Absolute("Renamed Project.trproj")));
		Assert.IsTrue(File.Exists(fixture.Absolute("tomb4.trproj")));
	}
}
