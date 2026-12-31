using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// The engine and project detection over the shared fixtures. Where the legacy code had a known gap, the expected value is the corrected one and
/// the test names the legacy test that it supersedes.
/// </summary>
[TestClass]
public class EngineDetectionTests
{
	private static readonly Dictionary<string, DetectionResult> s_expected = ExpectedResults.Load<Dictionary<string, DetectionResult>>("detection.json");
	private static readonly ProjectDetector s_projects = new(EngineCatalog.BuiltIn);
	private static readonly EngineDetector s_engines = new(EngineCatalog.BuiltIn);

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void AFolderIsDetectedAsTheExpectedProject(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		// The tr3x scenario is the legacy known gap (the expected file records tr2x, "never tr3x"): Core detects the engine that the scenario is.
		DetectionResult expected = s_expected[key].KnownGap is null ? s_expected[key] : s_expected[key] with { Engine = Scenarios.EngineOf(key) };

		var actual = new DetectionResult(
			detected.Engine.Engine!,
			fixture.Relative(detected.Engine.ExecutablePath!),
			fixture.Relative(detected.Launcher!),
			detected.Name,
			fixture.Relative(detected.LevelsDirectory!),
			fixture.Relative(detected.ScriptDirectory!),
			detected.PluginsDirectory is null ? null : fixture.Relative(detected.PluginsDirectory),
			s_expected[key].KnownGap);

		Assert.AreEqual(expected, actual);
		Assert.AreEqual(DetectionOutcome.Detected, detected.Engine.Outcome);
		Assert.AreEqual(0, detected.Issues.Count);
	}

	[TestMethod]
	public void ATr3xProjectIsDetectedAsTr3x()
	{
		// Supersedes GameProjectIdentifierTests.ATr3xProjectIsDetectedAsTr2x_KnownGap (GameProjectIdentifier.cs:327).
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr3x);

		EngineDetection detection = s_engines.DetectFromFolder(fixture.Root);

		Assert.AreEqual(EngineIds.Tr3x, detection.Engine);
		Assert.IsNotNull(s_expected[EngineIds.Tr3x].KnownGap, "The expected file still flags the gap.");
	}

	[TestMethod]
	public void ATr3xProjectHasTheTrxExecutableAndNoOtherName()
	{
		// As in the legacy code (GameProjectIdentifierTests.AnOldTr3xExecutableNameIsNotAnEngineExecutable_KnownGap): all presets ship Engine/TRX.exe and there is no
		// evidence that a TR3X.exe ever existed, so the name is not made up.
		using var workspace = new FixtureWorkspace();
		string executable = workspace.PathOf("TR3X.exe");

		Assert.AreEqual(0, EngineCatalog.BuiltIn.WithExecutable("TR3X.exe").Count);
		Assert.AreEqual(DetectionOutcome.NotFound, s_engines.DetectFromExecutable(executable).Outcome);
		CollectionAssert.AreEqual(new[] { "TRX.exe" }, EngineCatalog.BuiltIn.Get(EngineIds.Tr3x).Executables.Names.ToArray());
	}

	[TestMethod]
	public void ACustomScriptFolderIsFoundByItsMainScript()
	{
		// Supersedes GameProjectIdentifierTests.ACustomScriptFolderIsNotFoundByTheDetection_KnownGap.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" });

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual("Custom Scripts", fixture.Relative(detected.ScriptDirectory!));
		Assert.AreEqual(0, detected.Issues.Count);
	}

	[TestMethod]
	public void TwoFoldersWithAMainScriptAreNotGuessed()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" });

		FixtureProjects.WriteText(fixture.Root, "Other Scripts/Script.txt");

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.IsNull(detected.ScriptDirectory);
		CollectionAssert.AreEqual(new[] { DetectionIssue.ScriptFolderNotFound }, detected.Issues.ToArray());
	}

	[TestMethod]
	public void TheDefaultScriptFolderIsPreferredOverAFolderThatHasAMainScript()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Other Scripts/Script.txt");

		Assert.AreEqual("Script", fixture.Relative(s_projects.Detect(fixture.Root).ScriptDirectory!));
	}

	[TestMethod]
	[DataRow(EngineIds.Trle, "Script")]
	[DataRow(EngineIds.Trng, "Script")]
	[DataRow(EngineIds.Tr2Main, "Script")]
	[DataRow(EngineIds.Tomb3, "Script")]
	public void ADetectedScriptFolderOfAClassicEngineIsAlwaysStoredEvenWhenItIsTheDefaultOne(string engine, string expected)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engine);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual(expected, detected.ScriptFolder);
		Assert.AreEqual(Path.Combine(fixture.Root, expected), detected.ScriptDirectory);
	}

	[TestMethod]
	public void ACustomScriptFolderIsStoredAsFound()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" });

		Assert.AreEqual("Custom Scripts", s_projects.Detect(fixture.Root).ScriptFolder);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public void AnEngineThatFixesItsScriptFolderStoresNoScriptFolder(string engine)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engine);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.IsNotNull(detected.ScriptDirectory);
		Assert.IsNull(detected.ScriptFolder);
	}

	[TestMethod]
	public void TheDefaultScriptFolderInTheEngineFolderIsFoundStoredAndResolvedByTheProjectToo()
	{
		// The detection and Project.ScriptDirectory used to disagree: the detection looked in the engine folder as well, and a project without a stored folder only looked in
		// the project folder. Both ask ProjectStructure now.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		Directory.Move(fixture.Absolute("Script"), fixture.Absolute("Engine/Script"));

		DetectedProject detected = s_projects.Detect(fixture.Root);
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(EngineIds.Trle);

		Assert.AreEqual("Engine/Script", detected.ScriptFolder);
		Assert.AreEqual(fixture.Absolute("Engine/Script"), detected.ScriptDirectory);

		// With the stored folder, and without it.
		var withFolder = new Project(fixture.Absolute("X.trproj"), new ProjectDocument { Name = "X", Engine = EngineIds.Trle, ScriptFolder = detected.ScriptFolder }, engine);
		var withoutFolder = new Project(fixture.Absolute("X.trproj"), new ProjectDocument { Name = "X", Engine = EngineIds.Trle }, engine);

		Assert.AreEqual(fixture.Absolute("Engine/Script"), withFolder.ScriptDirectory);
		Assert.AreEqual(fixture.Absolute("Engine/Script"), withoutFolder.ScriptDirectory);
		Assert.IsNull(withoutFolder.FindProblem(), "The folder that the detection found is a project that opens");
	}

	[TestMethod]
	public void TheDefaultScriptFolderInTheProjectFolderWinsOverTheOneInTheEngineFolderForBoth()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Engine/Script/Script.txt");

		DetectedProject detected = s_projects.Detect(fixture.Root);
		var project = new Project(fixture.Absolute("X.trproj"), new ProjectDocument { Name = "X", Engine = EngineIds.Trle }, EngineCatalog.BuiltIn.Get(EngineIds.Trle));

		Assert.AreEqual(fixture.Absolute("Script"), detected.ScriptDirectory);
		Assert.AreEqual(fixture.Absolute("Script"), project.ScriptDirectory);
	}

	[TestMethod]
	public void AProjectWithNoDefaultScriptFolderAnywhereExpectsItInTheProjectFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		Directory.Delete(fixture.Absolute("Script"), recursive: true);

		var project = new Project(fixture.Absolute("X.trproj"), new ProjectDocument { Name = "X", Engine = EngineIds.Trle }, EngineCatalog.BuiltIn.Get(EngineIds.Trle));

		Assert.AreEqual(fixture.Absolute("Script"), project.ScriptDirectory);
		Assert.AreEqual(ProjectProblem.ScriptFolderMissing, project.FindProblem());
	}

	[TestMethod]
	[DataRow(EngineIds.Trle, "Script/Script.txt")]
	[DataRow(EngineIds.Tr2Main, "Script/Script.txt")]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Gameflow.lua")]
	[DataRow(EngineIds.Tr1x, "Engine/cfg/TR1X_gameflow.json5")]
	public void AScriptFolderWithoutTheMainScriptIsReportedTheSameWayWhetherTheEngineFixesTheFolderOrNot(string engine, string mainScript)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engine);

		File.Delete(fixture.Absolute(mainScript));

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.IsNotNull(detected.ScriptDirectory, "The folder is still the script folder");
		CollectionAssert.AreEqual(new[] { DetectionIssue.MainScriptMissing }, detected.Issues.ToArray());
	}

	[TestMethod]
	public void AnEmptyFolderIsNotFoundAndDoesNotThrow()
	{
		// Supersedes GameProjectIdentifierTests.AnEmptyFolderFailsWithANullReferenceException_KnownGap.
		using var workspace = new FixtureWorkspace();

		DetectedProject detected = s_projects.Detect(workspace.Root);

		Assert.AreEqual(DetectionOutcome.NotFound, detected.Engine.Outcome);
		Assert.IsNull(detected.Engine.Engine);
		Assert.IsNull(detected.ScriptDirectory);
		Assert.IsNull(detected.Launcher);
		CollectionAssert.AreEqual(new[] { DetectionIssue.EngineNotFound, DetectionIssue.LevelsFolderNotFound }, detected.Issues.ToArray());
		Assert.AreEqual(DetectionOutcome.NotFound, s_engines.DetectFromFolder(workspace.PathOf("missing")).Outcome);
	}

	[TestMethod]
	public void DetectionNeverWritesToTheFolder()
	{
		foreach (string key in s_expected.Keys)
		{
			using var workspace = new FixtureWorkspace();
			FixtureProject fixture = Scenarios.Create(workspace, key);
			string[] before = Scenarios.Snapshot(workspace.Root);

			_ = s_projects.Detect(fixture.Root);

			CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root), key);
		}
	}

	[TestMethod]
	[DataRow("Tomb1Main.exe", EngineIds.Tr1x)]
	[DataRow("TR1X.exe", EngineIds.Tr1x)]
	[DataRow("TR2X.exe", EngineIds.Tr2x)]
	[DataRow("Tomb2.exe", EngineIds.Tr2Main)]
	[DataRow("tomb3.exe", EngineIds.Tomb3)]
	[DataRow("tomb4.exe", EngineIds.Trle)]
	[DataRow("TombEngine.exe", EngineIds.Ten)]
	[DataRow("TOMB4.EXE", EngineIds.Trle)]
	public void TheEngineIsDetectedFromTheExecutableName(string executableName, string expected)
	{
		using var workspace = new FixtureWorkspace();

		EngineDetection detection = s_engines.DetectFromExecutable(workspace.PathOf(executableName));

		Assert.AreEqual(DetectionOutcome.Detected, detection.Outcome);
		Assert.AreEqual(expected, detection.Engine);
	}

	[TestMethod]
	public void TrxExeAloneIsAmbiguousBetweenTheThreeGames()
	{
		// The legacy code called a TRX.exe with no data folder TR1 (GameProjectIdentifier.cs:344). Nothing says that, so Core asks.
		using var workspace = new FixtureWorkspace();

		EngineDetection detection = s_engines.DetectFromExecutable(workspace.PathOf("TRX.exe"));

		Assert.AreEqual(DetectionOutcome.Ambiguous, detection.Outcome);
		Assert.IsNull(detection.Engine);
		CollectionAssert.AreEqual(new[] { EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x }, detection.Candidates.ToArray());
	}

	[TestMethod]
	public void AnUnknownExecutableNameIsNotFound()
	{
		using var workspace = new FixtureWorkspace();

		EngineDetection detection = s_engines.DetectFromExecutable(workspace.PathOf("Renamed.exe"));

		Assert.AreEqual(DetectionOutcome.NotFound, detection.Outcome);
		Assert.AreEqual(workspace.PathOf("Renamed.exe"), detection.ExecutablePath);
	}

	[TestMethod]
	[DataRow(true, false, EngineIds.Trng)]
	[DataRow(false, false, EngineIds.Trle)]
	[DataRow(false, true, EngineIds.Trngce)]
	[DataRow(true, true, EngineIds.Trngce)]
	public void Tomb4IsTrngWhenTheNextGenerationLibraryIsNextToIt_AndTheCommunityEditionWhenItsLibraryIs(bool withTrngLibrary, bool withCeLibrary, string expected)
	{
		using var workspace = new FixtureWorkspace();

		if (withTrngLibrary)
			FixtureProjects.WriteText(workspace.Root, "Tomb_NextGeneration.dll");

		if (withCeLibrary)
			FixtureProjects.WriteText(workspace.Root, "TRNGCE.dll");

		EngineDetection detection = s_engines.DetectFromExecutable(workspace.PathOf("tomb4.exe"));

		Assert.AreEqual(DetectionOutcome.Detected, detection.Outcome, "The community edition extends TRNG, so the two libraries side by side are no ambiguity.");
		Assert.AreEqual(expected, detection.Engine);
	}

	[TestMethod]
	[DataRow(-1, -1, null, "tr1x tr2x tr3x")]
	[DataRow(0, 0, null, "tr1x tr2x tr3x")]
	[DataRow(2, 0, EngineIds.Tr1x, null)]
	[DataRow(1, 1, null, "tr1x tr2x tr3x")]
	[DataRow(3, 2, EngineIds.Tr1x, null)]
	[DataRow(0, 1, null, "tr2x tr3x")]
	[DataRow(1, 2, null, "tr2x tr3x")]
	[DataRow(0, 9, null, "tr2x tr3x")]
	public void TrxExeIsNarrowedByWhichLevelFilesThereAreMoreOf(int phdFiles, int tr2Files, string? expectedEngine, string? expectedCandidates)
	{
		// -1 means that there is no data folder at all; with no files that say anything, all three games remain. The legacy code answered TR1 for -1, 0 and 1/1, and TR2X
		// for the .tr2 cases; the second and third game have the same level files, so Core keeps both.
		using var workspace = new FixtureWorkspace();

		if (phdFiles >= 0)
		{
			Directory.CreateDirectory(workspace.PathOf("data"));

			for (int i = 0; i < phdFiles; i++)
				FixtureProjects.WriteText(workspace.Root, "data/level" + i + ".phd");

			for (int i = 0; i < tr2Files; i++)
				FixtureProjects.WriteText(workspace.Root, "data/level" + i + ".tr2");
		}

		EngineDetection detection = s_engines.DetectFromExecutable(workspace.PathOf("TRX.exe"));

		if (expectedEngine is not null)
		{
			Assert.AreEqual(expectedEngine, detection.Engine);
			return;
		}

		Assert.AreEqual(DetectionOutcome.Ambiguous, detection.Outcome);
		Assert.AreEqual(expectedCandidates, string.Join(' ', detection.Candidates));
	}

	[TestMethod]
	[DataRow("cfg/tr1/gameflow.json5", EngineIds.Tr1x)]
	[DataRow("cfg/tr2/gameflow.json5", EngineIds.Tr2x)]
	[DataRow("cfg/tr3/gameflow.json5", EngineIds.Tr3x)]
	[DataRow("cfg/TR2X_gameflow.json5", EngineIds.Tr2x)]
	[DataRow("cfg/TR3X_gameflow.json5", EngineIds.Tr3x)]
	[DataRow("cfg/Tomb1Main_gameflow.json5", EngineIds.Tr1x)]
	public void TheGameflowFileTellsTheTrxGameAndItBeatsTheLevelFiles(string gameflowFile, string expected)
	{
		// The current releases keep the gameflow of the game in cfg/<game>/ (the tracked presets), the older ones have a prefix on the file name. The .phd files would say
		// the first game for every case, so the gameflow file must win.
		using var workspace = new FixtureWorkspace();

		FixtureProjects.WriteText(workspace.Root, "TRX.exe");
		FixtureProjects.WriteText(workspace.Root, gameflowFile);
		FixtureProjects.WriteText(workspace.Root, "data/a.phd");
		FixtureProjects.WriteText(workspace.Root, "data/b.phd");

		Assert.AreEqual(expected, s_engines.DetectFromFolder(workspace.Root).Engine);
	}

	[TestMethod]
	public void ARealTrxLayoutWithTheGameFolderIsDetectedAsTheProjectOfThatGame()
	{
		// The layout of the tracked presets: Engine/TRX.exe, Engine/cfg/tr3/gameflow.json5 and Engine/data/title.tr2, with the launcher beside the Engine folder.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr3x);

		File.Delete(fixture.Absolute("Engine/cfg/TR3X_gameflow.json5"));
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/tr3/gameflow.json5");

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual(EngineIds.Tr3x, detected.Engine.Engine);
		Assert.AreEqual("Engine/cfg", fixture.Relative(detected.ScriptDirectory!));
		Assert.AreEqual(0, detected.Issues.Count);
	}

	[TestMethod]
	public void TheAmbiguousTrxGamesStillGiveTheScriptFolderTheyAgreeOn()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr2x);

		File.Delete(fixture.Absolute("Engine/cfg/TR2X_gameflow.json5"));
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/custom_gameflow.json5");

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual(DetectionOutcome.Ambiguous, detected.Engine.Outcome);
		CollectionAssert.AreEqual(new[] { EngineIds.Tr2x, EngineIds.Tr3x }, detected.Engine.Candidates.ToArray());
		Assert.AreEqual("Engine/cfg", fixture.Relative(detected.ScriptDirectory!));
		CollectionAssert.AreEqual(new[] { DetectionIssue.EngineAmbiguous }, detected.Issues.ToArray());
	}

	[TestMethod]
	public void TheEngineFolderIsSearchedBeforeTheProjectFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Tomb2.exe");

		EngineDetection detection = s_engines.DetectFromFolder(fixture.Root);

		Assert.AreEqual("Engine/tomb4.exe", fixture.Relative(detection.ExecutablePath!));
		Assert.AreEqual(EngineIds.Trle, detection.Engine);
	}

	[TestMethod]
	public void TheProjectFolderIsSearchedWhenThereIsNoEngineFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tomb3, new FixtureOptions { LegacyStructure = true });

		EngineDetection detection = s_engines.DetectFromFolder(fixture.Root);

		Assert.AreEqual("tomb3.exe", fixture.Relative(detection.ExecutablePath!));
		Assert.AreEqual(EngineIds.Tomb3, detection.Engine);
	}

	[TestMethod]
	public void TheTombEngineExecutableIsFoundBelowAPlatformFolderOfTheProjectFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten, new FixtureOptions { LegacyStructure = true });

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual("Bin/x64/TombEngine.exe", fixture.Relative(detected.Engine.ExecutablePath!));
		Assert.AreEqual("Scripts", fixture.Relative(detected.ScriptDirectory!));
		Assert.IsTrue(detected.IsLegacyStructure);
	}

	[TestMethod]
	public void ATrxProjectWithoutItsCfgFolderHasNoScriptFolderAndAnIssue()
	{
		// The legacy code threw DirectoryNotFoundException (ATrxProjectWithoutItsCfgFolderFailsTheScriptFolderSearch); Core reports it.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);

		Directory.Delete(fixture.Absolute("Engine/cfg"), recursive: true);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.IsNull(detected.ScriptDirectory);
		CollectionAssert.AreEqual(new[] { DetectionIssue.ScriptFolderNotFound }, detected.Issues.ToArray());
	}

	[TestMethod]
	public void ATenProjectWithoutGameflowLuaHasItsScriptFolderAndAnIssue()
	{
		// The legacy code threw an Exception that names Gameflow.lua (ATenProjectWithoutGameflowLuaFailsTheScriptFolderSearch); Core reports it.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten);

		File.Delete(fixture.Absolute("Engine/Scripts/Gameflow.lua"));

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual("Engine/Scripts", fixture.Relative(detected.ScriptDirectory!));
		CollectionAssert.AreEqual(new[] { DetectionIssue.MainScriptMissing }, detected.Issues.ToArray());
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	public void OnlyATrngProjectHasAPluginsFolder(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);

		Assert.IsNull(s_projects.Detect(fixture.Root).PluginsDirectory);
	}

	[TestMethod]
	public void TheLevelsFolderIsPreferredOverTheMapsFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { LevelsFolderName = "maps" });

		Directory.CreateDirectory(fixture.Absolute("Levels"));

		Assert.AreEqual("Levels", fixture.Relative(s_projects.Detect(fixture.Root).LevelsDirectory!));
	}

	[TestMethod]
	public void TheLauncherIsTheExecutableWhoseOriginalFileNameIsLaunchWhateverItsName()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.Move(fixture.Absolute("PLAY.exe"), fixture.Absolute("Start My Game.exe"));

		Assert.AreEqual("Start My Game.exe", fixture.Relative(s_projects.Detect(fixture.Root).Launcher!));
	}

	[TestMethod]
	public void AProjectWithoutAnEngineFolderAndWithoutALauncherHasTheLegacyStructure()
	{
		// A layout property of the project, unrelated to the age of the engine.
		using var workspace = new FixtureWorkspace();
		FixtureProject modern = workspace.CreateProject(EngineIds.Tr1x, new FixtureOptions { LegacyExecutableName = true }, "Modern");
		FixtureProject legacy = workspace.CreateProject(EngineIds.Ten, new FixtureOptions { LegacyStructure = true }, "Old");

		Assert.IsFalse(ProjectStructure.Read(modern.Root).IsLegacy, "A very old engine in the current layout is not the legacy structure.");
		Assert.IsTrue(ProjectStructure.Read(legacy.Root).IsLegacy);
		Assert.AreEqual(legacy.Root, ProjectStructure.Read(legacy.Root).EngineRoot);
		Assert.AreEqual(modern.Absolute("Engine"), ProjectStructure.Read(modern.Root).EngineRoot);

		// Either part is enough to make it not legacy.
		File.Move(modern.Absolute("PLAY.exe"), modern.Absolute("PLAY.bak"));
		Assert.IsFalse(ProjectStructure.Read(modern.Root).IsLegacy, "The Engine folder is still there.");

		Directory.Move(modern.Absolute("Engine"), modern.Absolute("Eng"));
		Assert.IsTrue(ProjectStructure.Read(modern.Root).IsLegacy);

		FixtureProjects.WriteText(legacy.Root, "PLAY.exe");
		Assert.IsFalse(ProjectStructure.Read(legacy.Root).IsLegacy, "A launcher is enough.");
	}

	[TestMethod]
	public void ALegacyGameVersionOfAV1FileMapsToTheEngineId()
	{
		string[] versions = [.. LegacyGameVersions.Values.Order(StringComparer.Ordinal)];

		CollectionAssert.AreEqual(new[] { "TR1", "TR2", "TR2X", "TR3", "TR3X", "TR4", "TRNG", "TRNGCE", "TombEngine" }, versions);

		foreach (string engineId in EngineIds.All)
			Assert.IsTrue(EngineCatalog.BuiltIn.TryGet(engineId, out _));

		Assert.IsTrue(LegacyGameVersions.TryGetEngineId("TR1", out string? tr1));
		Assert.AreEqual(EngineIds.Tr1x, tr1, "TR1 is the TR1X engine; no executable check");
		Assert.IsTrue(LegacyGameVersions.TryGetEngineId("TR4", out string? tr4));
		Assert.AreEqual(EngineIds.Trle, tr4);
		Assert.IsTrue(LegacyGameVersions.TryGetEngineId(" TombEngine ", out string? ten));
		Assert.AreEqual(EngineIds.Ten, ten);
		Assert.IsFalse(LegacyGameVersions.TryGetEngineId("Unknown", out _));
		Assert.IsFalse(LegacyGameVersions.TryGetEngineId("tr1", out _), "The values are case sensitive, like the enum of the XML serializer");
		Assert.IsFalse(LegacyGameVersions.TryGetEngineId(null, out _));

		var seen = new HashSet<string>();

		foreach (string version in LegacyGameVersions.Values)
		{
			LegacyGameVersions.TryGetEngineId(version, out string? engine);
			Assert.IsTrue(seen.Add(engine!), version + " maps to an engine of its own");
		}

		CollectionAssert.AreEquivalent(EngineIds.All.ToList(), seen.ToList());
	}
}
