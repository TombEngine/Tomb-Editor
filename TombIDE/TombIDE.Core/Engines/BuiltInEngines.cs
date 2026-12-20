using System;
using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// The data of the built-in engines. Each value has its source in the legacy code.
/// </summary>
public static class BuiltInEngines
{
	// The common files of every release archive.
	private static readonly string[] s_commonReleaseFiles = ["splash.bmp", "splash.xml"];

	// The audio that the classic level editor engines (TRLE and the NG engines) and the Tomb Engine share, relative to the templates folder.
	private const string SharedTr4TenAudio = "Shared/TR4-TEN Shared Audio.zip";

	// The 32-bit and 64-bit executable folders of the Tomb Engine.
	private static readonly PlatformFolders s_tenPlatform = new("Bin/x64", "Bin/x86");

	// The plugins of the NG engines: TRNG and its community edition take the same plugins.
	private static readonly PluginLayout s_ngPlugins = new()
	{
		DllPattern = "plugin_*.dll",
		ScriptPattern = "plugin_*.script",
		NameFileExtension = ".btn",
		NameLinePrefix = "NAME#",
		TextDescriptionExtension = ".txt",
		MarkdownDescriptionExtension = ".md",
		LegacyArchiveName = "plugins.parc",
		DownloadSources = [new("Community forum thread", "https://www.tombraiderforums.com/showpost.php?p=7636390")]
	};

	/// <summary>All built-in engines, in the order of <see cref="EngineIds.All"/>.</summary>
	public static readonly IReadOnlyList<EngineDefinition> All =
	[
		CreateTombEngine(),
		CreateTrle(),
		CreateTrng(),
		CreateTrngCe(),
		CreateTr1x(),
		CreateTr2x(),
		CreateTr3x(),
		CreateTr2Main(),
		CreateTomb3()
	];

	private static EngineDefinition CreateTombEngine() => new()
	{
		Id = EngineIds.Ten,
		DisplayName = "Tomb Engine",
		LevelBadge = "TEN_LVL",
		LevelFormat = "TombEngine",
		ScriptProfile = "ten",
		DataFileExtension = ".ten",
		ListOrder = 1,
		Executables = new(["TombEngine.exe"], s_tenPlatform),
		Script = new()
		{
			FixedFolder = "Scripts",
			MainScript = new("Gameflow.lua"),
			LanguageFile = new(LanguageFileKind.Fixed, "Strings.lua")
		},
		InstalledVersion = new() { Field = VersionField.FileVersion },
		Features = new()
		{
			HorizonSetting = true,
			DebugLaunchArgument = "-debug",
			OpensScriptFolderInCodeEditor = true
		},
		Images = EngineImageSlots.TombEngine(),
		Levels = new()
		{
			AmbientSoundId = 110,
			ScriptTarget = LevelScriptTarget.LuaFile,
			RenameEntries = LevelRenameEntries.Language,
			AudioFolder = "audio",
			DefaultWad = "Assets/Wads/TombEngine.wad2",
			LuaScriptFile = "$(ScriptDirectory)\\Levels\\$(LevelName).lua"
		},
		Install = new()
		{
			PresetArchive = "TEN.zip",
			Layers = [SharedTr4TenAudio, "Shared/TEN External DLLs.zip", "Shared/TEN Resources.zip", "Sounds/TEN.zip"],
			LauncherIcon = "Defaults/Game Icons/TombEngine.ico"
		},
		Release = new(
			["Audio", "Bin", "Data", "FMV", "Screens", "Scripts", "Shaders", "Textures"],
			[.. s_commonReleaseFiles, "TombEngine.exe"],
			["*.dll"]),
		Update = new(
			new Version(1, 0, 9),
			UpdateBlockReason.VersionTooOld,
			[
				new("Bin", "Engine/Bin/"),
				new("Shaders", "Engine/Shaders/", DeleteFirst: "Shaders/Bin"),
				new("Scripts/Engine", "Engine/Scripts/Engine/", DeleteFirst: "Scripts/Engine"),
				new("Scripts/SystemStrings.lua", "Engine/Scripts/SystemStrings.lua"),
				new("Scripts/Settings.lua", "Engine/Scripts/Settings.lua", WhenCrossing: new Version(1, 6))
			])
		{
			ReplacingLayers = ["Shared/TEN External DLLs.zip"],
			MissingResourceLayers = ["Shared/TEN Resources.zip"]
		}
	};

	private static EngineDefinition CreateTrle() => new()
	{
		Id = EngineIds.Trle,
		DisplayName = "TRLE",
		LevelBadge = "TR4_LVL",
		LevelFormat = "TR4",
		ScriptProfile = "tr4",
		DataFileExtension = ".tr4",
		ListOrder = 9, // Last: TRLE is offered for its history, not as a recommendation.
		Executables = new(["tomb4.exe"]),
		Script = ClassicScript(),
		InstalledVersion = new() { Constant = new Version(1, 0) },
		Features = new()
		{
			HorizonSetting = true,
			ShowsVersionNumber = false,
			CompiledScriptFile = "script.dat"
		},
		Images = EngineImageSlots.Classic(),
		Levels = Tr4Levels(),
		Install = Tr4Install("TR4.zip", "Defaults/Game Icons/TR4.ico"),
		Release = Tr4Release(),
		Logs = ClassicLogs()
	};

	private static EngineDefinition CreateTrng() => new()
	{
		Id = EngineIds.Trng,
		DisplayName = "TRNG",
		LevelBadge = "TRNG_LVL",
		LevelFormat = "TRNG",
		ScriptProfile = "trng",
		DataFileExtension = ".tr4",
		ListOrder = 3,
		Executables = new(["tomb4.exe"], CompanionFile: "Tomb_NextGeneration.dll"),
		Script = ClassicScript(),
		InstalledVersion = new() { FileName = "Tomb_NextGeneration.dll", Format = VersionFormat.SeparatorsNormalized },
		Features = NgFeatures() with { Flep = true },
		Images = EngineImageSlots.Classic(),
		Levels = Tr4Levels(),
		Install = Tr4Install("TRNG.zip", "Defaults/Game Icons/TRNG.ico") with { FlepArchive = "Extras/FLEP.zip" },
		Release = Tr4Release(),
		Logs = ClassicLogs()
	};

	// TRNG Community Edition: the TR4 level, the script and the plugins of TRNG, with a library of its own and Lua files beside the script. Its package is not bundled.
	private static EngineDefinition CreateTrngCe() => new()
	{
		Id = EngineIds.Trngce,
		DisplayName = "TRNG Community Edition",
		LevelBadge = "TRNGCE_LVL",
		LevelFormat = "TRNGCE",
		ScriptProfile = "trngce",
		DataFileExtension = ".tr4",
		ListOrder = 2,
		Executables = new(["tomb4.exe"], CompanionFile: "TRNGCE.dll", Extends: EngineIds.Trng),
		Script = ClassicScript(),
		InstalledVersion = new() { FileName = "TRNGCE.dll", Field = VersionField.FileVersion, Format = VersionFormat.SeparatorsNormalized },
		Features = NgFeatures(),
		Images = EngineImageSlots.Classic(),
		Levels = Tr4Levels(),
		Install = Tr4Install("TRNGCE.zip", "Defaults/Game Icons/TRNG.ico") with { DownloadedSeparately = true },
		Release = Tr4Release(),
		Logs = ClassicLogs()
	};

	private static EngineDefinition CreateTr1x() => CreateTrx(
		EngineIds.Tr1x,
		"TR1X",
		"TR1X",
		".phd",
		ambientSoundId: 57,
		listOrder: 4,
		executableNames: ["TRX.exe", "TR1X.exe", "Tomb1Main.exe"], // TR1X.exe and Tomb1Main.exe are the names of older releases.
		new("tr1", ["TR1X", "Tomb1Main"]),
		legacyVersionPrefix: "TR1X ",
		musicPackUrl: "https://lostartefacts.dev/aux/tr1x/music.zip", // Hard-coded on purpose.
		originalAudioFiles: [],
		levelBadge: "TR1_LVL",
		pictures: new("legal.webp", "title.webp"),
		install: new() { PresetArchive = "TR1.zip", Layers = ["Sounds/TR1.zip"], LauncherIcon = "Defaults/Game Icons/TR1.ico", CreatedFolders = ["music"] }); // The legacy icon is named after the game version, which is TR1 for a TR1X project.

	private static EngineDefinition CreateTr2x() => CreateTrx(
		EngineIds.Tr2x,
		"TR2X",
		"TR2X",
		".tr2",
		ambientSoundId: 29,
		listOrder: 5,
		executableNames: ["TRX.exe", "TR2X.exe"],
		new("tr2", ["TR2X"]),
		legacyVersionPrefix: null,
		musicPackUrl: "https://lostartefacts.dev/aux/tr2x/music.zip",
		originalAudioFiles: [],
		levelBadge: "TR2_LVL",
		pictures: new("legal_eu.webp", "title_eu.webp"),
		install: new() { PresetArchive = "TR2X.zip", Layers = ["Sounds/TR2.zip"], LauncherIcon = "Defaults/Game Icons/TR2X.ico", CreatedFolders = ["music"] });

	private static EngineDefinition CreateTr3x() => CreateTrx(
		EngineIds.Tr3x,
		"TR3X",
		"TR3X",
		".tr2",
		ambientSoundId: 34,
		listOrder: 7,
		executableNames: ["TRX.exe"],
		new("tr3", ["TR3X"]),
		legacyVersionPrefix: null,
		musicPackUrl: null,
		originalAudioFiles: ["cdaudio.wad"],
		levelBadge: "TR3_LVL",
		pictures: new("legal_eu.webp", "title_eu.webp"),
		install: new() { PresetArchive = "TR3X.zip", Layers = ["Sounds/TR3.zip"], LauncherIcon = "Defaults/Game Icons/TR3X.ico", CreatedFolders = ["audio"] });

	private static EngineDefinition CreateTr2Main() => new()
	{
		Id = EngineIds.Tr2Main,
		DisplayName = "TR2Main",
		LevelBadge = "TR2_LVL",
		LevelFormat = "TR2",
		ScriptProfile = "tr2",
		DataFileExtension = ".tr2",
		ListOrder = 6,
		OfferedForNewProjects = false, // Existing projects keep working; new ones are not created.
		Executables = new(["Tomb2.exe"]),
		Script = ClassicScript(),
		InstalledVersion = new() { FileName = "TR2Main.dll" },
		Features = new() { CompiledScriptFile = "data/tombpc.dat" },
		Levels = new()
		{
			AmbientSoundId = 33,
			ScriptTarget = LevelScriptTarget.ClassicScript,
			RenameEntries = LevelRenameEntries.Script,
			AudioFolder = "audio",
			TexturePacking = new(true, 1)
		},
		OriginalAudioFiles = ["cdaudio.dat", "cdaudio.mp3"],
		Install = new() { PresetArchive = "TR2.zip", LauncherIcon = "Defaults/Game Icons/TR2.ico", CreatedFolders = ["audio"] },
		Release = new(
			["audio", "data", "ExtraOptions", "music", "pix"],
			[.. s_commonReleaseFiles, "COPYING.txt", "Tomb2.exe", "TR2Main.json"],
			["*.dll"])
	};

	private static EngineDefinition CreateTomb3() => new()
	{
		Id = EngineIds.Tomb3,
		DisplayName = "tomb3",
		LevelBadge = "TR3_LVL",
		LevelFormat = "TR3",
		ScriptProfile = "tr3",
		DataFileExtension = ".tr2",
		ListOrder = 8,
		OfferedForNewProjects = false,
		Executables = new(["tomb3.exe"]),
		Script = ClassicScript(),
		InstalledVersion = new(),
		Features = new() { CompiledScriptFile = "data/tombpc.dat" },
		Levels = new()
		{
			AmbientSoundId = 28,
			ScriptTarget = LevelScriptTarget.ClassicScript,
			RenameEntries = LevelRenameEntries.Script,
			AudioFolder = "audio",
			TexturePacking = new(true, 1)
		},
		OriginalAudioFiles = ["cdaudio.wad"],
		Install = new() { PresetArchive = "TR3.zip", LauncherIcon = "Defaults/Game Icons/TR3.ico", CreatedFolders = ["audio"] },
		Release = new(
			["data", "pix"],
			[.. s_commonReleaseFiles, "audio/cdaudio.wad", "data.bin", "tomb3.exe", "tomb3_ConfigTool.exe"],
			["*.dll"],
			EmptySavesFolder: true)
	};

	// The pictures of a TRX package that the game flow names: the legal screen and the menu image, file names in Engine/data/images.
	private sealed record TrxPictures(string Legal, string Menu);

	// The three games of the TRX engine are one executable with a different game folder.
	private static EngineDefinition CreateTrx(
		string id,
		string displayName,
		string levelFormat,
		string dataFileExtension,
		int ambientSoundId,
		int listOrder,
		string[] executableNames,
		TrxIdentity identity,
		string? legacyVersionPrefix,
		string? musicPackUrl,
		string[] originalAudioFiles,
		string levelBadge,
		TrxPictures pictures,
		InstallLayout install) => new()
		{
			Install = install,
			Id = id,
			DisplayName = displayName,
			LevelBadge = levelBadge,
				LevelFormat = levelFormat,
			ScriptProfile = "trx",
			DataFileExtension = dataFileExtension,
			ListOrder = listOrder,
			MusicPackUrl = musicPackUrl,
			OriginalAudioFiles = originalAudioFiles,
			Trx = identity,
			Images = EngineImageSlots.Trx(identity.GameFolder, "Presets/" + install.PresetArchive, pictures.Legal, pictures.Menu),
			Executables = new(executableNames),
			Script = new()
			{
				FixedFolder = "cfg",
				MainScript = new("*gameflow.json5", SearchesSubfolders: true),
				LanguageFile = new(LanguageFileKind.MainScript)
			},
			InstalledVersion = new() { Format = VersionFormat.Trx, LegacyPrefix = legacyVersionPrefix },
			Levels = new()
			{
				AmbientSoundId = ambientSoundId,
				ScriptTarget = LevelScriptTarget.GameflowFile,
				RenameEntries = LevelRenameEntries.Script,
				AudioFolder = "music",
				TexturePacking = new(true, 1)
			},
			Release = new(
				["audio", "music", "cfg", "data", "shaders", "game", "modules", "scripts"],
				[
					.. s_commonReleaseFiles,
					"TRX.exe", "TR1X.exe", "Tomb1Main.exe", "TR1X_ConfigTool.exe", "Tomb1Main_ConfigTool.exe", "TR2X.exe", "TR2X_ConfigTool.exe"
				],
				[]),
			Update = new(
				new Version(1, 12, 0),
				UpdateBlockReason.BreakingChanges,
				[
					new("cfg/shaders", "Engine/cfg/shaders/"),
					new("*.exe", "Engine/TRX.exe")
				])
		};

	// The script layout of the classic engines: a script folder that the user chooses, Script.txt, and one file per language.
	private static ScriptLayout ClassicScript() => new()
	{
		DefaultCustomFolder = "Script",
		MainScript = new("Script.txt"),
		LanguageFile = new(LanguageFileKind.PerLanguage, "{0}.txt")
	};

	// The features of the NG engines (TRNG and its community edition): the plugins, the horizon setting and the compiled script.
	private static EngineFeatures NgFeatures() => new()
	{
		PluginsFolder = "Plugins",
		Plugins = s_ngPlugins,
		HorizonSetting = true,
		CompiledScriptFile = "script.dat"
	};

	// What a new level of a TR4 engine (TRLE and the NG engines) gets.
	private static LevelDefaults Tr4Levels() => new()
	{
		AmbientSoundId = 110,
		ScriptTarget = LevelScriptTarget.ClassicScript,
		RenameEntries = LevelRenameEntries.Both,
		AudioFolder = "audio"
	};

	// The classic level editor engines (TRLE and the NG engines) share the files of the game, the audio and the sounds.
	private static InstallLayout Tr4Install(string presetArchive, string launcherIcon) => new()
	{
		PresetArchive = presetArchive,
		Layers = ["Shared/TR4-TRNG Shared Files.zip", SharedTr4TenAudio, "Sounds/TR4-TRNG.zip"],
		LauncherIcon = launcherIcon
	};

	// What the classic engines write besides the common logs: the crash dumps and the lists of the extraction of the patched executable (the legacy Delete Logs looked for these in every engine).
	private static LogLayout ClassicLogs() => LogLayout.StandardWith(
		["db_patches_crash.bin", "DETECTED CRASH.txt", "LastExtraction.lst"],
		["Last_Crash_*.txt", "Last_Crash_*.mem", "*_warm_up_log.txt"]);

	private static ReleaseLayout Tr4Release() => new(
		["audio", "data", "pix", "patches"],
		[.. s_commonReleaseFiles, "load.bmp", "patches.bin", "patches.fpd", "tomb4.exe"],
		["*.dll", "*.dat"]);
}
