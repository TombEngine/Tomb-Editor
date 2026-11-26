using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// What each legacy project class resolves for a project folder: executable, engine root, scripts, launcher, validity and installed version.
/// Research items 3 to 11, 13 and 16 (plan step 0.4).
/// </summary>
[TestClass]
public class ProjectLayoutTests
{
	private static readonly Dictionary<string, ProjectLayout> s_expected = ExpectedResults.Load<Dictionary<string, ProjectLayout>>("project-layout.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void AProjectResolvesItsFilesAndFolders(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);

		ProjectLayout actual = LegacyProjects.Layout(fixture, LegacyProjects.Open(fixture));

		Assert.AreEqual(s_expected[key], actual);
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "TRX.exe|TR1X.exe|Tomb1Main.exe")]
	[DataRow(EngineIds.Tr2x, "TRX.exe|TR2X.exe")]
	public void TheTrxExecutableNameFollowsAPriorityOrder(string engineId, string namesInPriorityOrderText)
	{
		string[] namesInPriorityOrder = namesInPriorityOrderText.Split('|');

		// Item 4.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		foreach (string name in namesInPriorityOrder)
			FixtureProjects.WriteText(fixture.Root, "Engine/" + name);

		for (int i = 0; i < namesInPriorityOrder.Length; i++)
		{
			Assert.AreEqual(namesInPriorityOrder[i], project.EngineExecutableFileName);

			File.Delete(fixture.Absolute("Engine/" + namesInPriorityOrder[i]));
		}

		Assert.AreEqual("TRX.exe", project.EngineExecutableFileName, "With no executable at all the default name is used.");
		_ = Assert.ThrowsException<FileNotFoundException>(project.GetEngineExecutableFilePath);
	}

	[TestMethod]
	public void ATr3xProjectOnlyKnowsTheTrxExecutableName_KnownGap()
	{
		// TR3XGameProject has no list of names like the other TRX projects: an old TR3X.exe is not an engine executable.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr3x);

		// The rewrite does not know this name (all presets ship TRX.exe), so the fixture has no option for it: the executable is renamed here.
		File.Move(fixture.Absolute("Engine/TRX.exe"), fixture.Absolute("Engine/TR3X.exe"));
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.AreEqual("TRX.exe", project.EngineExecutableFileName);
		_ = Assert.ThrowsException<FileNotFoundException>(project.GetEngineExecutableFilePath);
	}

	[TestMethod]
	public void TheTenExecutableIsInTheFolderOfTheOperatingSystemBitness()
	{
		// Item 5: Bin/x64 on a 64-bit system when it exists, otherwise Bin/x86, and the engine folder itself when neither exists.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten);
		IGameProject project = LegacyProjects.Open(fixture);

		FixtureProjects.WriteText(fixture.Root, "Engine/Bin/x86/TombEngine.exe");

		Assert.AreEqual(Environment.Is64BitOperatingSystem ? "Engine/Bin/x64/TombEngine.exe" : "Engine/Bin/x86/TombEngine.exe",
			fixture.Relative(project.GetEngineExecutableFilePath()));

		Directory.Delete(fixture.Absolute("Engine/Bin/x64"), recursive: true);

		Assert.AreEqual("Engine/Bin/x86/TombEngine.exe", fixture.Relative(project.GetEngineExecutableFilePath()));

		Directory.Delete(fixture.Absolute("Engine/Bin"), recursive: true);
		FixtureProjects.WriteText(fixture.Root, "Engine/TombEngine.exe");

		Assert.AreEqual("Engine/TombEngine.exe", fixture.Relative(project.GetEngineExecutableFilePath()));
	}

	[TestMethod]
	public void AProjectWithoutAnEngineFolderUsesTheProjectFolderAsEngineRoot()
	{
		// The "legacy project structure" (plan section 2): no Engine folder, so the engine files are in the project folder.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true });
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.AreEqual(fixture.Root, project.GetEngineRootDirectoryPath());
		Assert.AreEqual(fixture.Absolute("tomb4.exe"), project.GetLauncherFilePath(), "With no launcher, the engine executable launches the game.");
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Gameflow.lua", "The project does not have a valid Gameflow.lua file.")]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Strings.lua", "Required file not found: Strings.lua")]
	[DataRow(EngineIds.Trle, "Script/Script.txt", "The project does not have a valid Script.txt file.")]
	[DataRow(EngineIds.Trle, "Script/English.txt", "Required file not found: English.txt")]
	[DataRow(EngineIds.Trng, "Script/Script.txt", "The project does not have a valid Script.txt file.")]
	[DataRow(EngineIds.Tr2Main, "Script/English.txt", "Required file not found: English.txt")]
	[DataRow(EngineIds.Tomb3, "Script/Script.txt", "The project does not have a valid Script.txt file.")]
	[DataRow(EngineIds.Tr1x, "Engine/cfg/TR1X_gameflow.json5", "The project does not have a valid gameflow file.")]
	[DataRow(EngineIds.Tr2x, "Engine/cfg/TR2X_gameflow.json5", "The project does not have a valid gameflow file.")]
	[DataRow(EngineIds.Tr3x, "Engine/cfg/TR3X_gameflow.json5", "The project does not have a valid gameflow file.")]
	public void AProjectWithoutItsMainScriptOrLanguageFileIsNotValid(string engineId, string fileToDelete, string expectedMessagePart)
	{
		// Item 10: the main script and the language file must exist.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.IsTrue(project.IsValid(out _));

		File.Delete(fixture.Absolute(fileToDelete));

		Assert.IsFalse(project.IsValid(out string message));
		StringAssert.Contains(message, expectedMessagePart);
	}

	[TestMethod]
	public void TheGeneralValidityChecksComeBeforeTheEngineSpecificOnes()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		Directory.Delete(fixture.Absolute("Levels"), recursive: true);
		Assert.IsFalse(project.IsValid(out string message));
		Assert.AreEqual("The project's Levels directory is missing.", message);

		Directory.Delete(fixture.Absolute("Script"), recursive: true);
		Assert.IsFalse(project.IsValid(out message));
		Assert.AreEqual("The project's Script directory is missing.", message);

		File.Delete(fixture.Absolute("Engine/tomb4.exe"));
		Directory.CreateDirectory(fixture.Absolute("Script"));
		Directory.CreateDirectory(fixture.Absolute("Levels"));
		Assert.IsFalse(project.IsValid(out message));
		Assert.AreEqual("The engine executable file could not be found.", message);
	}

	[TestMethod]
	public void AProjectFolderCalledEngineIsNotValid()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "Engine");
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.IsFalse(project.IsValid(out string message));
		Assert.AreEqual("Directory name cannot be \"Engine\".", message);
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public void TheDefaultLanguageFileOfAClassicProjectIsNamedAfterTheLanguage(string engineId)
	{
		// Item 9.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		project.DefaultGameLanguageName = "German";

		Assert.ThrowsException<FileNotFoundException>(project.GetDefaultGameLanguageFilePath);
		Assert.IsFalse(project.IsValid(out string message));
		StringAssert.Contains(message, "Required file not found: German.txt");

		FixtureProjects.WriteText(fixture.Root, "Script/German.txt");

		Assert.AreEqual("Script/German.txt", fixture.Relative(project.GetDefaultGameLanguageFilePath()));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Strings.lua")]
	[DataRow(EngineIds.Tr1x, "Engine/cfg/TR1X_gameflow.json5")]
	public void TheDefaultLanguageFileOfAnEngineWithOneLanguageFileDoesNotDependOnTheLanguageName(string engineId, string expected)
	{
		// Item 9: Strings.lua for the Tomb Engine, and the main script itself for the TRX engines.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		project.DefaultGameLanguageName = "German";

		Assert.AreEqual(expected, fixture.Relative(project.GetDefaultGameLanguageFilePath()));
	}

	[TestMethod]
	public void TheMainScriptOfATrxProjectIsTheFirstGameflowFileFoundBelowTheScriptFolder()
	{
		// Item 8: the first *gameflow.json5, searched recursively.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		IGameProject project = LegacyProjects.Open(fixture);

		File.Delete(fixture.Absolute("Engine/cfg/TR1X_gameflow.json5"));
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/deeper/custom_gameflow.json5");

		Assert.AreEqual("Engine/cfg/deeper/custom_gameflow.json5", fixture.Relative(project.MainScriptFilePath));
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public void ChangingTheScriptFolderOfAClassicProjectChecksTheScriptAndTheLanguageFile(string engineId)
	{
		// Item 11.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		FixtureProjects.WriteText(fixture.Root, "Other/Script.txt");

		var languageMissing = Assert.ThrowsException<FileNotFoundException>(() => project.SetScriptRootDirectory(fixture.Absolute("Other")));
		StringAssert.Contains(languageMissing.Message, "English.txt");

		var scriptMissing = Assert.ThrowsException<FileNotFoundException>(() => project.SetScriptRootDirectory(fixture.Absolute("Empty")));
		StringAssert.Contains(scriptMissing.Message, "Script.txt");

		Assert.AreEqual("Script", fixture.Relative(project.GetScriptRootDirectory()), "A rejected folder changes nothing.");

		FixtureProjects.WriteText(fixture.Root, "Other/English.txt");
		project.SetScriptRootDirectory(fixture.Absolute("Other"));

		Assert.AreEqual("Other", fixture.Relative(project.GetScriptRootDirectory()));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public void TheScriptFolderOfATenOrTrxProjectCannotBeChanged(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.IsFalse(project.SupportsCustomScriptPaths);
		_ = Assert.ThrowsException<NotSupportedException>(() => project.SetScriptRootDirectory(fixture.Absolute("Other")));
	}

	[TestMethod]
	public void ATrxProjectIgnoresTheScriptFolderOfItsProjectFile()
	{
		// The V1 file stores a script folder for every project, but only a classic project uses it.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);

		File.WriteAllText(fixture.TrprojPath, File.ReadAllText(fixture.TrprojPath).Replace(@"$(ProjectDirectory)\Engine\cfg", @"$(ProjectDirectory)\Elsewhere"));

		Assert.AreEqual("Engine/cfg", fixture.Relative(LegacyProjects.Open(fixture).GetScriptRootDirectory()));
	}

	[TestMethod]
	public void TheLauncherIsTheExecutableWhoseOriginalFileNameIsLaunchWhateverItsName()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		File.Move(fixture.Absolute("PLAY.exe"), fixture.Absolute("Start My Game.exe"));

		Assert.AreEqual("Start My Game.exe", fixture.Relative(project.GetLauncherFilePath()));
	}
}
