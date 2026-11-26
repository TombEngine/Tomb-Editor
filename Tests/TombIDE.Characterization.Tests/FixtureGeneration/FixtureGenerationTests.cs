using System.Diagnostics;
using TombIDE.Fixtures;

namespace TombIDE.Characterization.Tests.FixtureGeneration;

/// <summary>
/// The fixture generator itself (plan step 0.3): every engine gets a project folder with the files the engine code looks for, and a stamped executable
/// has the version fields that it was given.
/// </summary>
[TestClass]
public class FixtureGenerationTests
{
	public static IEnumerable<object[]> Engines
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestMethod]
	[DynamicData(nameof(Engines))]
	public void EveryEngineGetsAProjectFolderWithAnExecutableLevelsAndAV1File(string engineId)
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject project = workspace.CreateProject(engineId);

		Assert.IsTrue(File.Exists(project.Absolute(project.ExecutablePath)), "executable");
		Assert.IsTrue(File.Exists(project.TrprojPath), "project file");
		Assert.IsTrue(Directory.Exists(project.Absolute(project.ScriptFolder)), "script folder");
		Assert.AreEqual("PLAY.exe", project.LauncherPath);
		Assert.AreEqual(3, project.Levels.Count);

		foreach (FixtureLevel level in project.Levels)
			Assert.IsTrue(File.Exists(Path.Combine(project.Absolute(level.Folder), "project.trlvl")), level.Name);
	}

	[TestMethod]
	public void TheLauncherHasTheOriginalFileNameThatTheDetectionLooksFor()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject project = workspace.CreateProject(EngineIds.Trle);

		Assert.AreEqual("launch.exe", FileVersionInfo.GetVersionInfo(project.Absolute("PLAY.exe")).OriginalFilename);
	}

	[TestMethod]
	public void AStampedFileHasTheVersionFieldsItWasGiven()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("stamped.exe");

		VersionResource.WriteStampedFile(path, fileVersion: "3.4.5.6", productVersion: "TRX 7.8.9", originalFilename: "original.exe");

		FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);

		Assert.AreEqual("3.4.5.6", info.FileVersion);
		Assert.AreEqual("TRX 7.8.9", info.ProductVersion);
		Assert.AreEqual("original.exe", info.OriginalFilename);
	}

	[TestMethod]
	public void AStampedFileWithOnlyAProductVersionStillReadsIt()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("stamped.dll");

		VersionResource.WriteStampedFile(path, productVersion: "1, 3, 0, 5");

		Assert.AreEqual("1, 3, 0, 5", FileVersionInfo.GetVersionInfo(path).ProductVersion);
	}

	[TestMethod]
	public void TheTenExecutableCarriesItsFileVersion()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject project = workspace.CreateProject(EngineIds.Ten);

		Assert.AreEqual(FixtureProjects.TenFileVersion, FileVersionInfo.GetVersionInfo(project.Absolute(project.ExecutablePath)).FileVersion);
	}

	[TestMethod]
	public void ALegacyStructureProjectHasNoEngineFolderAndNoLauncher()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject project = workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true });

		Assert.IsFalse(Directory.Exists(project.Absolute("Engine")));
		Assert.IsNull(project.LauncherPath);
		Assert.IsFalse(File.Exists(project.Absolute("PLAY.exe")));
		Assert.IsTrue(File.Exists(project.Absolute("tomb4.exe")));
	}

	[TestMethod]
	public void ATrngProjectHasTheNextGenerationLibraryAndAPluginsFolder()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProject project = workspace.CreateProject(EngineIds.Trng);

		Assert.IsTrue(File.Exists(project.Absolute("Engine/Tomb_NextGeneration.dll")));
		Assert.IsTrue(Directory.Exists(project.Absolute("Plugins")));
	}

	[TestMethod]
	public void DisposingTheWorkspaceDeletesEverythingInIt()
	{
		string root;

		using (var workspace = new FixtureWorkspace())
		{
			root = workspace.Root;
			_ = workspace.CreateProject(EngineIds.Tomb3);
			Assert.IsTrue(Directory.Exists(root));
		}

		Assert.IsFalse(Directory.Exists(root));
	}

	[TestMethod]
	public void TwoWorkspacesNeverShareAFolder()
	{
		using var first = new FixtureWorkspace();
		using var second = new FixtureWorkspace();

		Assert.AreNotEqual(first.Root, second.Root);
	}
}
