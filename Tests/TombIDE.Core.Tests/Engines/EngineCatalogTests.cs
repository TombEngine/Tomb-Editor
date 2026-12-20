using TombIDE.Core.Engines;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// The engine catalog: each record is checked against the expected results of the shared
/// fixtures that the legacy code produced.
/// </summary>
[TestClass]
public class EngineCatalogTests
{
	private static readonly IEngineCatalog s_catalog = EngineCatalog.BuiltIn;

	public static IEnumerable<object[]> EngineIdRows
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestMethod]
	public void TheCatalogHasTheEightEnginesOfTheSharedFixtures()
	{
		CollectionAssert.AreEqual(EngineIds.All.ToList(), s_catalog.Engines.Select(static engine => engine.Id).ToList());
		CollectionAssert.AreEqual(EngineIds.All.ToList(), Core.Engines.EngineIds.All.ToList());
	}

	[TestMethod]
	public void LookingUpAnUnknownIdFindsNothing()
	{
		Assert.IsFalse(s_catalog.TryGet("tomb1main", out _));
		Assert.IsFalse(s_catalog.TryGet(null, out _));
		_ = Assert.ThrowsException<KeyNotFoundException>(() => s_catalog.Get("tr1"));
	}

	[TestMethod]
	public void TheNewProjectListPutsTrleLastAndLeavesOutTheEnginesThatAreNoLongerOffered()
	{
		// Tomb Engine first and TRLE last: TRLE is offered for its history, and a place near the top would read as a recommendation. TRNG Community Edition comes right above
		// TRNG. TR2Main and tomb3 stay in the catalog for existing projects, beside the engines of their game.
		string[] order = [EngineIds.Ten, EngineIds.Trngce, EngineIds.Trng, EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr2Main, EngineIds.Tr3x, EngineIds.Tomb3, EngineIds.Trle];

		CollectionAssert.AreEqual(order, s_catalog.Engines.OrderBy(static engine => engine.ListOrder).Select(static engine => engine.Id).ToArray());
		CollectionAssert.AreEqual(new[] { EngineIds.Tr2Main, EngineIds.Tomb3 }, s_catalog.Engines.Where(static engine => !engine.OfferedForNewProjects).Select(static engine => engine.Id).ToArray());
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void TheDataFileExtensionAndTheScriptOptionsMatchTheLayoutFixtures(string id)
	{
		var layouts = ExpectedResults.Load<Dictionary<string, ProjectLayout>>("project-layout.json");
		ProjectLayout expected = layouts[id];
		EngineDefinition engine = s_catalog.Get(id);

		Assert.AreEqual(expected.DataFileExtension, engine.DataFileExtension);
		Assert.AreEqual(expected.SupportsCustomScriptPaths, engine.Script.AllowsCustomFolder, "The custom script folder setting matches the fixture.");
		Assert.AreEqual(expected.SupportsPlugins, engine.Features.SupportsPlugins, "The plugin support matches the fixture.");
		Assert.AreEqual(expected.EngineExecutableFileName, engine.Executables.Names[0], "The first executable name is the current one.");
	}

	[TestMethod]
	public void TheExecutableNamesAreInPriorityOrderWithTheNamesOfOlderReleasesLast()
	{
		CollectionAssert.AreEqual(new[] { "TRX.exe", "TR1X.exe", "Tomb1Main.exe" }, s_catalog.Get(EngineIds.Tr1x).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "TRX.exe", "TR2X.exe" }, s_catalog.Get(EngineIds.Tr2x).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "TRX.exe" }, s_catalog.Get(EngineIds.Tr3x).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "Tomb2.exe" }, s_catalog.Get(EngineIds.Tr2Main).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "tomb3.exe" }, s_catalog.Get(EngineIds.Tomb3).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "tomb4.exe" }, s_catalog.Get(EngineIds.Trle).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "tomb4.exe" }, s_catalog.Get(EngineIds.Trng).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "tomb4.exe" }, s_catalog.Get(EngineIds.Trngce).Executables.Names.ToArray());
		CollectionAssert.AreEqual(new[] { "TombEngine.exe" }, s_catalog.Get(EngineIds.Ten).Executables.Names.ToArray());
	}

	[TestMethod]
	public void TheOldSingleGameNamesAreExtraNamesOfTheTr1xRecordAndNothingElse()
	{
		// Tomb1Main is not an engine: its names are names of tr1x.
		CollectionAssert.AreEqual(new[] { EngineIds.Tr1x }, s_catalog.WithExecutable("Tomb1Main.exe").Select(static engine => engine.Id).ToArray());
		CollectionAssert.AreEqual(new[] { EngineIds.Tr1x }, s_catalog.WithExecutable("tr1x.EXE").Select(static engine => engine.Id).ToArray());
		CollectionAssert.AreEqual(new[] { EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x }, s_catalog.WithExecutable("TRX.exe").Select(static engine => engine.Id).ToArray());
		CollectionAssert.AreEqual(new[] { EngineIds.Trle, EngineIds.Trng, EngineIds.Trngce }, s_catalog.WithExecutable("tomb4.exe").Select(static engine => engine.Id).ToArray());
		Assert.AreEqual(0, s_catalog.WithExecutable("Renamed.exe").Count);
		Assert.IsTrue(s_catalog.Get(EngineIds.Tr1x).Release.Files.Contains("Tomb1Main_ConfigTool.exe"));
		Assert.IsTrue(s_catalog.Get(EngineIds.Tr1x).Trx!.GameflowPrefixes.Contains("Tomb1Main"));
	}

	[TestMethod]
	public void OnlyTheTombEngineHasPlatformFoldersForItsExecutable()
	{
		PlatformFolders? platform = s_catalog.Get(EngineIds.Ten).Executables.Platform;

		Assert.AreEqual(new PlatformFolders("Bin/x64", "Bin/x86"), platform);
		Assert.AreEqual(1, s_catalog.Engines.Count(static engine => engine.Executables.Platform is not null));
	}

	[TestMethod]
	public void TheScriptLayoutOfEachFamily()
	{
		ScriptLayout ten = s_catalog.Get(EngineIds.Ten).Script;

		Assert.AreEqual("Scripts", ten.FixedFolder);
		Assert.AreEqual(new MainScriptRule("Gameflow.lua"), ten.MainScript);
		Assert.AreEqual(new LanguageFileRule(LanguageFileKind.Fixed, "Strings.lua"), ten.LanguageFile);

		foreach (string id in new[] { EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x })
		{
			ScriptLayout trx = s_catalog.Get(id).Script;

			Assert.AreEqual("cfg", trx.FixedFolder, id);
			Assert.AreEqual(new MainScriptRule("*gameflow.json5", SearchesSubfolders: true), trx.MainScript, id);
			Assert.AreEqual(new LanguageFileRule(LanguageFileKind.MainScript), trx.LanguageFile, id);
		}

		foreach (string id in new[] { EngineIds.Trle, EngineIds.Trng, EngineIds.Trngce, EngineIds.Tr2Main, EngineIds.Tomb3 })
		{
			ScriptLayout classic = s_catalog.Get(id).Script;

			Assert.IsNull(classic.FixedFolder, id);
			Assert.AreEqual("Script", classic.DefaultCustomFolder, id);
			Assert.AreEqual(new MainScriptRule("Script.txt"), classic.MainScript, id);
			Assert.AreEqual(new LanguageFileRule(LanguageFileKind.PerLanguage, "{0}.txt"), classic.LanguageFile, id);
		}
	}

	[TestMethod]
	public void OnlyTheNgEnginesHavePlugins_InTheSameLayout()
	{
		EngineDefinition[] withPlugins = [.. s_catalog.Engines.Where(static engine => engine.Features.SupportsPlugins)];

		CollectionAssert.AreEqual(new[] { EngineIds.Trng, EngineIds.Trngce }, withPlugins.Select(static engine => engine.Id).ToArray());
		Assert.IsTrue(withPlugins.All(static engine => engine.Features.PluginsFolder == "Plugins"));
		Assert.AreEqual(s_catalog.Get(EngineIds.Trng).Features.Plugins, s_catalog.Get(EngineIds.Trngce).Features.Plugins, "The community edition takes the plugins of TRNG.");
	}

	[TestMethod]
	public void EachEngineReadsItsVersionFromItsOwnSource()
	{
		Assert.AreEqual(new VersionSource { Field = VersionField.FileVersion }, s_catalog.Get(EngineIds.Ten).InstalledVersion);
		Assert.AreEqual(new VersionSource { Format = VersionFormat.Trx, LegacyPrefix = "TR1X " }, s_catalog.Get(EngineIds.Tr1x).InstalledVersion);
		Assert.AreEqual(new VersionSource { Format = VersionFormat.Trx }, s_catalog.Get(EngineIds.Tr2x).InstalledVersion);
		Assert.AreEqual(new VersionSource { Format = VersionFormat.Trx }, s_catalog.Get(EngineIds.Tr3x).InstalledVersion);
		Assert.AreEqual(new VersionSource { FileName = "TR2Main.dll" }, s_catalog.Get(EngineIds.Tr2Main).InstalledVersion);
		Assert.AreEqual(new VersionSource { FileName = "Tomb_NextGeneration.dll", Format = VersionFormat.SeparatorsNormalized }, s_catalog.Get(EngineIds.Trng).InstalledVersion);
		Assert.AreEqual(new VersionSource { FileName = "TRNGCE.dll", Field = VersionField.FileVersion, Format = VersionFormat.SeparatorsNormalized }, s_catalog.Get(EngineIds.Trngce).InstalledVersion);
		Assert.AreEqual(new VersionSource(), s_catalog.Get(EngineIds.Tomb3).InstalledVersion);
		Assert.AreEqual(new Version(1, 0), s_catalog.Get(EngineIds.Trle).InstalledVersion.Constant);
		Assert.IsFalse(s_catalog.Get(EngineIds.Trle).Features.ShowsVersionNumber, "TRLE shows its name, not a version.");
		Assert.AreEqual(8, s_catalog.Engines.Count(static engine => engine.Features.ShowsVersionNumber));
	}

	[TestMethod]
	public void OnlyTheNgEnginesHaveACompanionFileThatTellsThemFromTrle_AndTheCommunityEditionExtendsTrng()
	{
		Assert.AreEqual("Tomb_NextGeneration.dll", s_catalog.Get(EngineIds.Trng).Executables.CompanionFile);
		Assert.AreEqual("TRNGCE.dll", s_catalog.Get(EngineIds.Trngce).Executables.CompanionFile);
		Assert.AreEqual(EngineIds.Trng, s_catalog.Get(EngineIds.Trngce).Executables.Extends);
		Assert.AreEqual(2, s_catalog.Engines.Count(static engine => engine.Executables.CompanionFile is not null));
		Assert.AreEqual(1, s_catalog.Engines.Count(static engine => engine.Executables.Extends is not null));
	}

	[TestMethod]
	public void TheFeaturesOfEachEngine()
	{
		EngineFeatures ten = s_catalog.Get(EngineIds.Ten).Features;

		Assert.AreEqual("-debug", ten.DebugLaunchArgument, "The Tomb Engine launches with -debug.");
		Assert.IsTrue(ten.OpensScriptFolderInCodeEditor, "The Tomb Engine opens its script folder in the code editor.");
		Assert.IsTrue(ten.HorizonSetting, "The Tomb Engine has the horizon setting.");
		Assert.IsNull(ten.CompiledScriptFile);

		Assert.IsTrue(s_catalog.Get(EngineIds.Trng).Features.Flep, "TRNG has FLEP.");
		Assert.AreEqual(1, s_catalog.Engines.Count(static engine => engine.Features.Flep), "The community edition has no FLEP.");

		CollectionAssert.AreEqual(new[] { EngineIds.Ten }, s_catalog.Engines.Where(static engine => engine.Features.DebugLaunchArgument is not null).Select(static engine => engine.Id).ToArray());
		CollectionAssert.AreEqual(new[] { EngineIds.Trle, EngineIds.Trng, EngineIds.Trngce }, s_catalog.Engines.Where(static engine => engine.Images.Find("loading-screen")?.Locator is FixedFileLocator { Path: "load.bmp" }).Select(static engine => engine.Id).ToArray(), "The loading screen is load.bmp for TRLE and the NG engines.");
		CollectionAssert.AreEqual(new[] { EngineIds.Trle, EngineIds.Trng, EngineIds.Trngce }, s_catalog.Engines.Where(static engine => engine.Images.Find("title-logo")?.Locator is PakImageLocator).Select(static engine => engine.Id).ToArray(), "The title logo is the uklogo.pak of TRLE and the NG engines.");

		// The launch gate.
		Assert.AreEqual("script.dat", s_catalog.Get(EngineIds.Trle).Features.CompiledScriptFile);
		Assert.AreEqual("script.dat", s_catalog.Get(EngineIds.Trng).Features.CompiledScriptFile);
		Assert.AreEqual("script.dat", s_catalog.Get(EngineIds.Trngce).Features.CompiledScriptFile);
		Assert.AreEqual("data/tombpc.dat", s_catalog.Get(EngineIds.Tr2Main).Features.CompiledScriptFile);
		Assert.AreEqual("data/tombpc.dat", s_catalog.Get(EngineIds.Tomb3).Features.CompiledScriptFile);
		Assert.AreEqual(5, s_catalog.Engines.Count(static engine => engine.Features.CompiledScriptFile is not null));

		// The update button is enabled for the Tomb Engine and the TRX engines only.
		CollectionAssert.AreEqual(
			new[] { EngineIds.Ten, EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x },
			s_catalog.Engines.Where(static engine => engine.Update is not null).Select(static engine => engine.Id).ToArray());
	}

	[TestMethod]
	public void TheMusicPacksAndTheOriginalAudioFiles()
	{
		Assert.AreEqual("https://lostartefacts.dev/aux/tr1x/music.zip", s_catalog.Get(EngineIds.Tr1x).MusicPackUrl);
		Assert.AreEqual("https://lostartefacts.dev/aux/tr2x/music.zip", s_catalog.Get(EngineIds.Tr2x).MusicPackUrl);
		Assert.AreEqual(2, s_catalog.Engines.Count(static engine => engine.MusicPackUrl is not null));

		CollectionAssert.AreEqual(new[] { "cdaudio.dat", "cdaudio.mp3" }, s_catalog.Get(EngineIds.Tr2Main).OriginalAudioFiles.ToArray());
		CollectionAssert.AreEqual(new[] { "cdaudio.wad" }, s_catalog.Get(EngineIds.Tomb3).OriginalAudioFiles.ToArray());
		CollectionAssert.AreEqual(new[] { "cdaudio.wad" }, s_catalog.Get(EngineIds.Tr3x).OriginalAudioFiles.ToArray());
		Assert.AreEqual(3, s_catalog.Engines.Count(static engine => engine.OriginalAudioFiles.Count > 0));
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void TheLevelDefaultsMatchTheFeatureFixtures(string id)
	{
		EngineFeatureExpectation expected = ExpectedResults.Load<Dictionary<string, EngineFeatureExpectation>>("engine-features.json")[id];
		EngineDefinition engine = s_catalog.Get(id);

		Assert.AreEqual(expected.AmbientSoundId, engine.Levels.AmbientSoundId);
		Assert.AreEqual(expected.HorizonSetting, engine.Features.HorizonSetting);
		Assert.AreEqual(expected.IsTrxProject, engine.Trx is not null);
		Assert.AreEqual(expected.ScriptGeneration, Enum.IsDefined(engine.Levels.ScriptTarget), "Every engine registers its levels in a script");
	}

	[TestMethod]
	public void TheScriptTargetAndTheAudioFolder()
	{
		Assert.AreEqual(LevelScriptTarget.LuaFile, s_catalog.Get(EngineIds.Ten).Levels.ScriptTarget);

		foreach (string id in new[] { EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x })
		{
			Assert.AreEqual(LevelScriptTarget.GameflowFile, s_catalog.Get(id).Levels.ScriptTarget, id);
			Assert.AreEqual("music", s_catalog.Get(id).Levels.AudioFolder, id);
		}

		foreach (string id in new[] { EngineIds.Trle, EngineIds.Trng, EngineIds.Trngce, EngineIds.Tr2Main, EngineIds.Tomb3 })
		{
			Assert.AreEqual(LevelScriptTarget.ClassicScript, s_catalog.Get(id).Levels.ScriptTarget, id);
			Assert.AreEqual("audio", s_catalog.Get(id).Levels.AudioFolder, id);
		}

		Assert.AreEqual("audio", s_catalog.Get(EngineIds.Ten).Levels.AudioFolder);
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void TheLevelProjectSettingsMatchTheLevelSetupFixtures(string id)
	{
		LevelSetupExpectation expected = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json")[id];
		EngineDefinition engine = s_catalog.Get(id);

		Assert.AreEqual(expected.LevelFormat, engine.LevelFormat, "The level format is TR1X, never TR1.");
		Assert.AreEqual(expected.AggressiveTexturePacking, engine.Levels.TexturePacking?.Aggressive ?? false, "The texture packing matches the fixture.");

		if (engine.Levels.TexturePacking is { } packing)
			Assert.AreEqual(expected.TexturePadding, packing.Padding, "The texture padding matches the fixture.");

		// Only the Tomb Engine changes the Lua script setting of the level editor. The others have the level editor's default.
		string expectedLua = engine.Levels.LuaScriptFile ?? "$(ScriptDirectory)\\$(LevelName).lua";

		Assert.AreEqual(expected.TenLuaScriptFile, expectedLua);
		Assert.AreEqual(id == EngineIds.Ten ? "Assets/Wads/TombEngine.wad2" : null, engine.Levels.DefaultWad, "Only the Tomb Engine has a default wad.");
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void TheRenameEntriesMatchWhatTheRenameFixturesAllow(string id)
	{
		LevelRenameRule rule = ExpectedResults.Load<Dictionary<string, LevelRenameRule>>("level-rename.json")[id];
		LevelRenameEntries entries = s_catalog.Get(id).Levels.RenameEntries;

		// The four states are what the scripts already contain about the level: (script entry, language entry).
		(string State, bool Script, bool Language)[] states = [("both", true, true), ("languageOnly", false, true), ("scriptOnly", true, false), ("neither", false, false)];

		foreach ((string state, bool script, bool language) in states)
		{
			bool canRename = (!entries.HasFlag(LevelRenameEntries.Script) || script) && (!entries.HasFlag(LevelRenameEntries.Language) || language);

			Assert.AreEqual(rule.States[state].CanRenameScript, canRename, id + " " + state);
		}
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public void TheReleaseRulesShipWhatTheReleaseFixturesExpect(string id)
	{
		List<string> expected = ExpectedResults.Load<Dictionary<string, List<string>>>("release-archive.json")[id];
		EngineDefinition engine = s_catalog.Get(id);

		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(id);

		FixtureContent.AddGameFiles(fixture);

		string engineRoot = fixture.Absolute("Engine");
		var shipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (string file in Directory.EnumerateFiles(engineRoot, "*", SearchOption.AllDirectories))
		{
			string relative = Path.GetRelativePath(engineRoot, file).Replace('\\', '/');

			if (Ships(engine.Release, relative))
				shipped.Add("Engine/" + relative);
		}

		if (engine.Release.EmptySavesFolder)
			shipped.Add("Engine/saves/keep.me");

		shipped.Add("PLAY.exe"); // The launcher, which every fixture project has.

		CollectionAssert.AreEquivalent(
			expected.Select(static entry => entry.ToLowerInvariant()).ToList(),
			shipped.Select(static entry => entry.ToLowerInvariant()).ToList());
	}

	[TestMethod]
	public void TheUpdateRulesMatchTheGateFixtures()
	{
		var gates = ExpectedResults.Load<Dictionary<string, UpdateGate?>>("engine-update-gates.json");

		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			UpdateGate? gate = gates[engine.Id];

			if (gate is null)
			{
				Assert.IsNull(engine.Update, engine.Id);
				continue;
			}

			UpdateRules rules = engine.Update!;

			Assert.AreEqual(new Version(gate.Minimum), rules.MinimumAutoUpdateVersion, engine.Id);
			Assert.IsTrue(rules.CanUpdateFrom(new Version(gate.Minimum)), engine.Id);
			Assert.IsFalse(rules.CanUpdateFrom(new Version(gate.BelowMinimum)), engine.Id);

			// The block message is text for the UI; the catalog has its reason.
			UpdateBlockReason reason = gate.BlockReason.Contains("breaking changes", StringComparison.Ordinal) ? UpdateBlockReason.BreakingChanges : UpdateBlockReason.VersionTooOld;

			Assert.AreEqual(reason, rules.BelowMinimumReason, engine.Id);
		}
	}

	[TestMethod]
	public void TheUpdateOfTheTombEngineListsWhatItReplacesAndAddsSettingsWhenCrossingVersion16()
	{
		UpdateRules rules = s_catalog.Get(EngineIds.Ten).Update!;
		string[] always = ["Engine/Bin/", "Engine/Shaders/", "Engine/Scripts/Engine/", "Engine/Scripts/SystemStrings.lua"];

		CollectionAssert.AreEqual(always, rules.ListReplacedPaths(new Version(1, 5), new Version(1, 5, 1)).ToArray());
		CollectionAssert.AreEqual(always, rules.ListReplacedPaths(new Version(1, 6), new Version(1, 7)).ToArray());
		CollectionAssert.AreEqual(always.Append("Engine/Scripts/Settings.lua").ToArray(), rules.ListReplacedPaths(new Version(1, 5), new Version(1, 7)).ToArray());
		Assert.IsTrue(rules.AddsMissingResources);

		Assert.AreEqual("Shaders/Bin", rules.Paths.Single(static path => path.Pattern == "Shaders").DeleteFirst);
		Assert.AreEqual("Scripts/Engine", rules.Paths.Single(static path => path.Pattern == "Scripts/Engine").DeleteFirst);
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public void TheUpdateOfATrxEngineReplacesTheShadersAndTheExecutables(string id)
	{
		UpdateRules rules = s_catalog.Get(id).Update!;

		CollectionAssert.AreEqual(new[] { "Engine/cfg/shaders/", "Engine/TRX.exe" }, rules.ListReplacedPaths(new Version(1, 12), new Version(1, 13)).ToArray());
		CollectionAssert.AreEqual(new[] { "cfg/shaders", "*.exe" }, rules.Paths.Select(static path => path.Pattern).ToArray());
		Assert.IsFalse(rules.AddsMissingResources);
	}

	[TestMethod]
	public void TheScriptProfileIdOfEachEngine()
	{
		string[] expected = ["ten", "tr4", "trng", "trngce", "trx", "trx", "trx", "tr2", "tr3"];

		CollectionAssert.AreEqual(expected, EngineIds.All.Select(id => s_catalog.Get(id).ScriptProfile).ToArray());
	}

	[TestMethod]
	public void EveryEngineHasUsableData()
	{
		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			Assert.IsFalse(string.IsNullOrWhiteSpace(engine.DisplayName), engine.Id);
			Assert.IsTrue(engine.DataFileExtension.StartsWith('.'), engine.Id);
			Assert.IsTrue(engine.Executables.Names.Count > 0, engine.Id);
			Assert.IsTrue(engine.Release.Folders.Count > 0 && engine.Release.Files.Count > 0, engine.Id);
			Assert.AreEqual(engine.Script.AllowsCustomFolder, engine.Script.DefaultCustomFolder is not null, engine.Id);
		}

		Assert.AreEqual(s_catalog.Engines.Count, s_catalog.Engines.Select(static engine => engine.DisplayName).Distinct().Count());
	}

	// The rules of a release archive: a folder is shipped whole, a file by its path, and a glob matches the files of the engine folder itself.
	private static bool Ships(ReleaseLayout layout, string relativePath)
	{
		string[] segments = relativePath.Split('/');

		if (segments.Length > 1 && layout.Folders.Contains(segments[0], StringComparer.OrdinalIgnoreCase))
			return true;

		if (layout.Files.Contains(relativePath, StringComparer.OrdinalIgnoreCase))
			return true;

		return segments.Length == 1 && layout.Globs.Any(glob => relativePath.EndsWith(glob.TrimStart('*'), StringComparison.OrdinalIgnoreCase));
	}
}
