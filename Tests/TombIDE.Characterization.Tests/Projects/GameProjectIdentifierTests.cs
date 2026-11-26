using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.NewStructure.Implementations;
using TombLib.LevelData;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// The engine detection of the project import (<see cref="GameProjectIdentifier"/>): the engine from the executable name, the folders that it searches, and
/// where it expects the launcher, the levels, the scripts and the plugins. Research items 17 to 24 (plan step 0.4). Where today's result is wrong for the
/// fixture's engine, the expected value is today's and the expected-results file has a <c>knownGap</c> note.
/// </summary>
[TestClass]
public class GameProjectIdentifierTests
{
	private static readonly Dictionary<string, DetectionResult> s_expected = ExpectedResults.Load<Dictionary<string, DetectionResult>>("detection.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void AFolderIsDetectedAsTheExpectedProject(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);

		GameProjectDTO detected = GameProjectIdentifier.GetProjectFromDirectory(fixture.Root);

		var actual = new DetectionResult(
			LegacyEngines.IdOf(detected.GameVersion),
			fixture.Relative(detected.EngineExecutableFilePath),
			fixture.Relative(detected.LauncherExecutableFilePath),
			detected.ProjectName,
			fixture.Relative(detected.LevelsDirectoryPath),
			fixture.Relative(detected.ScriptDirectoryPath),
			detected.PluginsDirectoryPath is null ? null : fixture.Relative(detected.PluginsDirectoryPath),
			s_expected[key].KnownGap);

		Assert.AreEqual(s_expected[key], actual);
	}

	[TestMethod]
	public void ATr3xProjectIsDetectedAsTr2x_KnownGap()
	{
		// GameProjectIdentifier.cs:327 - TRX.exe is told apart by counting level files, and tr3x has no branch.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr3x);

		GameProjectIdentifier.FindEngineExecutable(fixture.Root, out TRVersion.Game version);

		Assert.AreEqual(TRVersion.Game.TR2X, version);
		Assert.IsNotNull(s_expected[EngineIds.Tr3x].KnownGap);
	}

	[TestMethod]
	public void ACustomScriptFolderIsNotFoundByTheDetection_KnownGap()
	{
		// The detection only looks for a folder called Script, so the script directory is null and the import has to ask for it.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" });

		Assert.IsNull(GameProjectIdentifier.FindScriptDirectory(fixture.Root));
	}

	[TestMethod]
	public void AnEmptyFolderFailsWithANullReferenceException_KnownGap()
	{
		// The documentation promises a FileNotFoundException; the engine name switch receives null instead.
		using var workspace = new FixtureWorkspace();

		_ = Assert.ThrowsException<NullReferenceException>(() => GameProjectIdentifier.GetProjectFromDirectory(workspace.Root));
	}

	[TestMethod]
	public void AnOldTr3xExecutableNameIsNotAnEngineExecutable_KnownGap()
	{
		// TR3X.exe is a name of TR3XGameProject, but not one of the names that the detection searches for.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr3x);

		// The rewrite does not know this name (all presets ship TRX.exe), so the fixture has no option for it: the executable is renamed here.
		File.Move(fixture.Absolute("Engine/TRX.exe"), fixture.Absolute("Engine/TR3X.exe"));

		_ = Assert.ThrowsException<NullReferenceException>(() => GameProjectIdentifier.GetProjectFromDirectory(fixture.Root));
		Assert.IsFalse(GameProjectIdentifier.IsValidEngineExecutable(fixture.Absolute("Engine/TR3X.exe")));
	}

	[TestMethod]
	public void TheEngineFolderIsSearchedBeforeTheProjectFolder()
	{
		// Item 18: Engine, then Engine/Bin/xNN, then Bin/xNN, then the folder itself.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Tomb2.exe");

		string found = GameProjectIdentifier.FindEngineExecutable(fixture.Root, out TRVersion.Game version);

		Assert.AreEqual("Engine/tomb4.exe", fixture.Relative(found));
		Assert.AreEqual(TRVersion.Game.TR4, version);
	}

	[TestMethod]
	public void TheProjectFolderIsSearchedWhenThereIsNoEngineFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tomb3, new FixtureOptions { LegacyStructure = true });

		string found = GameProjectIdentifier.FindEngineExecutable(fixture.Root, out TRVersion.Game version);

		Assert.AreEqual("tomb3.exe", fixture.Relative(found));
		Assert.AreEqual(TRVersion.Game.TR3, version);
	}

	[TestMethod]
	[DataRow("Tomb1Main.exe", TRVersion.Game.TR1)]
	[DataRow("TR1X.exe", TRVersion.Game.TR1)]
	[DataRow("TR2X.exe", TRVersion.Game.TR2X)]
	[DataRow("TR3X.exe", TRVersion.Game.TR3X)]
	[DataRow("TRX.exe", TRVersion.Game.TR1)]
	[DataRow("Tomb2.exe", TRVersion.Game.TR2)]
	[DataRow("tomb3.exe", TRVersion.Game.TR3)]
	[DataRow("tomb4.exe", TRVersion.Game.TR4)]
	[DataRow("TombEngine.exe", TRVersion.Game.TombEngine)]
	[DataRow("TOMB4.EXE", TRVersion.Game.TR4)]
	public void TheEngineIsDetectedFromTheExecutableName(string executableName, TRVersion.Game expected)
	{
		// Item 17. TRX.exe is TR1 here because there is no data folder to count (item 23).
		using var workspace = new FixtureWorkspace();

		Assert.AreEqual(expected, GameProjectIdentifier.GetGameVersionFromExecutable(workspace.PathOf(executableName)));
	}

	[TestMethod]
	public void AnUnknownExecutableNameIsNotSupported()
	{
		using var workspace = new FixtureWorkspace();

		_ = Assert.ThrowsException<NotSupportedException>(() => GameProjectIdentifier.GetGameVersionFromExecutable(workspace.PathOf("Renamed.exe")));
	}

	[TestMethod]
	[DataRow(true, TRVersion.Game.TRNG)]
	[DataRow(false, TRVersion.Game.TR4)]
	public void Tomb4IsTrngWhenTheNextGenerationLibraryIsNextToIt(bool withLibrary, TRVersion.Game expected)
	{
		// Item 22.
		using var workspace = new FixtureWorkspace();

		if (withLibrary)
			FixtureProjects.WriteText(workspace.Root, "Tomb_NextGeneration.dll");

		Assert.AreEqual(expected, GameProjectIdentifier.GetGameVersionFromExecutable(workspace.PathOf("tomb4.exe")));
	}

	[TestMethod]
	[DataRow(-1, -1, TRVersion.Game.TR1)]
	[DataRow(0, 0, TRVersion.Game.TR1)]
	[DataRow(2, 0, TRVersion.Game.TR1)]
	[DataRow(1, 1, TRVersion.Game.TR1)]
	[DataRow(3, 2, TRVersion.Game.TR1)]
	[DataRow(0, 1, TRVersion.Game.TR2X)]
	[DataRow(1, 2, TRVersion.Game.TR2X)]
	[DataRow(0, 9, TRVersion.Game.TR2X)]
	public void TrxExeIsTr1OrTr2xByWhichLevelFilesThereAreMoreOf(int phdFiles, int tr2Files, TRVersion.Game expected)
	{
		// Item 23: -1 means that there is no data folder at all.
		using var workspace = new FixtureWorkspace();

		if (phdFiles >= 0)
		{
			Directory.CreateDirectory(workspace.PathOf("data"));

			for (int i = 0; i < phdFiles; i++)
				FixtureProjects.WriteText(workspace.Root, "data/level" + i + ".phd");

			for (int i = 0; i < tr2Files; i++)
				FixtureProjects.WriteText(workspace.Root, "data/level" + i + ".tr2");
		}

		Assert.AreEqual(expected, GameProjectIdentifier.GetGameVersionFromExecutable(workspace.PathOf("TRX.exe")));
	}

	[TestMethod]
	[DataRow("Tomb1Main.exe", true)]
	[DataRow("TR1X.exe", true)]
	[DataRow("TR2X.exe", true)]
	[DataRow("TRX.exe", true)]
	[DataRow("Tomb2.exe", true)]
	[DataRow("tomb3.exe", true)]
	[DataRow("tomb4.exe", true)]
	[DataRow("TombEngine.exe", true)]
	[DataRow("trx.EXE", true)]
	[DataRow("TR3X.exe", false)]
	[DataRow("PLAY.exe", false)]
	[DataRow("tomb4.dll", false)]
	public void OnlyTheKnownExecutableNamesAreEngineExecutables(string fileName, bool expected)
	{
		Assert.AreEqual(expected, GameProjectIdentifier.IsValidEngineExecutable(@"C:\Games\My Game\Engine\" + fileName));
	}

	[TestMethod]
	[DataRow(TRVersion.Game.TR1)]
	[DataRow(TRVersion.Game.TR2X)]
	[DataRow(TRVersion.Game.TR3X)]
	public void AnyScriptFolderIsValidForATrxEngine(TRVersion.Game game)
	{
		// Item 21: the TRX file names are about to change, so the check passes for now.
		using var workspace = new FixtureWorkspace();

		Assert.IsTrue(GameProjectIdentifier.IsValidScriptDirectory(workspace.Root, game));
	}

	[TestMethod]
	public void ATenScriptFolderNeedsGameflowLuaAtItsTopLevel()
	{
		using var workspace = new FixtureWorkspace();

		FixtureProjects.WriteText(workspace.Root, "sub/Gameflow.lua");
		FixtureProjects.WriteText(workspace.Root, "Script.txt");

		Assert.IsFalse(GameProjectIdentifier.IsValidScriptDirectory(workspace.Root, TRVersion.Game.TombEngine));

		FixtureProjects.WriteText(workspace.Root, "GAMEFLOW.LUA");

		Assert.IsTrue(GameProjectIdentifier.IsValidScriptDirectory(workspace.Root, TRVersion.Game.TombEngine));
	}

	[TestMethod]
	[DataRow(TRVersion.Game.TR2)]
	[DataRow(TRVersion.Game.TR3)]
	[DataRow(TRVersion.Game.TR4)]
	[DataRow(TRVersion.Game.TRNG)]
	public void AClassicScriptFolderNeedsScriptTxtAtItsTopLevel(TRVersion.Game game)
	{
		using var workspace = new FixtureWorkspace();

		FixtureProjects.WriteText(workspace.Root, "sub/Script.txt");
		FixtureProjects.WriteText(workspace.Root, "Gameflow.lua");

		Assert.IsFalse(GameProjectIdentifier.IsValidScriptDirectory(workspace.Root, game));

		FixtureProjects.WriteText(workspace.Root, "script.TXT");

		Assert.IsTrue(GameProjectIdentifier.IsValidScriptDirectory(workspace.Root, game));
	}

	[TestMethod]
	public void ATrxProjectWithoutItsCfgFolderFailsTheScriptFolderSearch()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);

		Directory.Delete(fixture.Absolute("Engine/cfg"), recursive: true);

		_ = Assert.ThrowsException<DirectoryNotFoundException>(() => GameProjectIdentifier.FindScriptDirectory(fixture.Root));
	}

	[TestMethod]
	public void ATenProjectWithoutGameflowLuaFailsTheScriptFolderSearch()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten);

		File.Delete(fixture.Absolute("Engine/Scripts/Gameflow.lua"));

		var exception = Assert.ThrowsException<Exception>(() => GameProjectIdentifier.FindScriptDirectory(fixture.Root));

		StringAssert.Contains(exception.Message, "Gameflow.lua");
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	public void OnlyATrngProjectHasAPluginsFolder(string engineId)
	{
		// Item 24.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);

		Assert.IsNull(GameProjectIdentifier.FindPluginsDirectory(fixture.Root));
	}

	[TestMethod]
	public void TheLevelsFolderIsPreferredOverTheMapsFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { LevelsFolderName = "maps" });

		Directory.CreateDirectory(fixture.Absolute("Levels"));

		Assert.AreEqual("Levels", fixture.Relative(GameProjectIdentifier.FindLevelsDirectory(fixture.Root)));
	}
}
