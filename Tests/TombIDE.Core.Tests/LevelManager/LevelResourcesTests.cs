using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// The resource files of a level (plan step 3.4b, [LEVEL-RESOURCES]): the textures, wads and imported geometry that its main <c>.prj2</c> file names.
/// </summary>
[TestClass]
public class LevelResourcesTests
{
	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private Project CreateProject()
		=> Documents.ProjectOf(_workspace.CreateProject(EngineIds.Ten));

	// A level whose project file names a texture in its folder, a second texture that is not there, and the wad of the level editor.
	private string WriteLevelWithResources(Project project, string levelName, bool withWad)
	{
		string folder = Path.Combine(project.LevelsDirectory, levelName);
		string prj2 = Path.Combine(folder, levelName + ".prj2");
		string texture = Path.Combine(folder, "wall.png");
		string missingTexture = Path.Combine(folder, "gone.png");

		_ = Directory.CreateDirectory(folder);
		File.Copy(Path.Combine(RepositoryResources.AssetsDirectory, "Textures", "default.png"), texture, overwrite: true);
		File.Copy(texture, missingTexture, overwrite: true);

		Level level = Level.CreateSimpleLevel();

		level.Settings.LevelFilePath = prj2;
		level.Settings.Textures.Add(new LevelTexture(level.Settings, texture));
		level.Settings.Textures.Add(new LevelTexture(level.Settings, missingTexture));

		if (withWad)
			_ = level.Settings.LoadWad(Path.Combine(RepositoryResources.AssetsDirectory, "Wads", "TombEngine.wad2"));

		Prj2Writer.SaveToPrj2(prj2, level);
		File.Delete(missingTexture);

		return prj2;
	}

	[TestMethod]
	public async Task TheResourcesAreGroupedAndOnlyThoseThatAreThereAreListed()
	{
		Project project = CreateProject();
		string prj2 = WriteLevelWithResources(project, "Resourceful", withWad: true);
		var level = new ProjectLevel("Resourceful", Path.GetDirectoryName(prj2) ?? string.Empty, null, IsListed: true, IsExternal: false);

		LevelResourceList resources = await LevelResources.ReadAsync(level);

		CollectionAssert.AreEqual(new[] { Path.Combine(level.Directory, "wall.png") }, resources.Textures.ToArray(), "The texture that is not there is left out");
		Assert.AreEqual(1, resources.Wads.Count);
		StringAssert.EndsWith(resources.Wads[0], "TombEngine.wad2");
		Assert.AreEqual(0, resources.ImportedGeometry.Count);
		Assert.IsFalse(resources.IsEmpty);
	}

	[TestMethod]
	public async Task AFileThatIsNamedIsReadInPlaceOfTheMainFile()
	{
		Project project = CreateProject();
		string withResources = WriteLevelWithResources(project, "Resourceful", withWad: false);
		string empty = Prj2Fixtures.Write(Path.Combine(project.LevelsDirectory, "Resourceful", "Plain.prj2"));
		var level = new ProjectLevel("Resourceful", Path.GetDirectoryName(withResources) ?? string.Empty, "Plain.prj2", IsListed: true, IsExternal: false);

		LevelResourceList ofMainFile = await LevelResources.ReadAsync(level);
		LevelResourceList ofNamedFile = await LevelResources.ReadAsync(level, withResources);

		Assert.IsTrue(ofMainFile.IsEmpty, "The level opens Plain.prj2, which names nothing");
		Assert.AreEqual(1, ofNamedFile.Textures.Count);
		Assert.IsNotNull(empty);
	}

	[TestMethod]
	public async Task ALevelWithoutAFileOrWithAFileThatCannotBeReadHasNoResources()
	{
		Project project = CreateProject();
		string folder = Path.Combine(project.LevelsDirectory, "Broken");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "Broken.prj2"), "not a level");

		var broken = new ProjectLevel("Broken", folder, null, IsListed: true, IsExternal: false);
		var none = new ProjectLevel("None", Path.Combine(project.LevelsDirectory, "None"), null, IsListed: true, IsExternal: false);

		Assert.IsTrue((await LevelResources.ReadAsync(broken)).IsEmpty);
		Assert.IsTrue((await LevelResources.ReadAsync(none)).IsEmpty);
	}

	[TestMethod]
	public async Task TheListingKeepsTheFilesThatAreGoneSoThatTheTabCanMarkThem()
	{
		Project project = CreateProject();
		string prj2 = WriteLevelWithResources(project, "Resourceful", withWad: true);
		var level = new ProjectLevel("Resourceful", Path.GetDirectoryName(prj2) ?? string.Empty, null, IsListed: true, IsExternal: false);
		LevelResourceListing listing = await LevelResources.ListAsync(level);

		Assert.AreEqual(2, listing.Textures.Count);
		Assert.IsTrue(listing.Textures.Single(static file => file.Path.EndsWith("wall.png", StringComparison.Ordinal)).Exists);
		Assert.IsFalse(listing.Textures.Single(static file => file.Path.EndsWith("gone.png", StringComparison.Ordinal)).Exists);
		Assert.AreEqual(1, listing.Wads.Count);
		Assert.IsFalse(listing.IsEmpty);
		Assert.IsTrue((await LevelResources.ListAsync(level, Path.Combine(level.Directory, "missing.prj2"))).IsEmpty);
	}
}
