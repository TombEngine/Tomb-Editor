using System.IO.Compression;
using System.Text;

namespace TombIDE.Fixtures;

/// <summary>
/// Extra content for fixture projects: the game files that a release archive picks from, and the files and packages of an engine update.
/// </summary>
public static class FixtureContent
{
	/// <summary>The text of a file that an engine update seeded into a project and may replace.</summary>
	public const string OldText = "old";

	/// <summary>The text of every file inside the update packages.</summary>
	public const string NewText = "new";

	/// <summary>The text of a file that the user changed and an update must not touch.</summary>
	public const string UserText = "mine";

	/// <summary>
	/// The files of the engine folder that every engine's release archive rules are tried on: the union of what the rules name, plus some files that no rule names.
	/// The same set is written for every engine, so the archive of each engine shows what its rules take.
	/// </summary>
	public static readonly IReadOnlyList<string> GameFiles =
	[
		"splash.bmp", "splash.xml", "notes.txt", "debug.log",
		"COPYING.txt", "TR2Main.json", "data.bin", "load.bmp", "patches.bin", "patches.fpd", "script.dat", "other.dat", "extra.dll",
		"tomb3_ConfigTool.exe", "TR1X_ConfigTool.exe", "Tomb1Main_ConfigTool.exe", "TR2X_ConfigTool.exe", "TR1X.exe", "Tomb1Main.exe", "TR2X.exe",
		"audio/a.wav", "audio/cdaudio.wad", "data/level.bin", "pix/p.bmp", "music/m.mp3", "ExtraOptions/e.txt", "patches/p.bin",
		"cfg/shaders/s.glsl", "cfg/c.json5", "shaders/s.glsl", "game/g.bin", "modules/m.bin", "scripts/s.lua",
		"Bin/b.dll", "FMV/f.bin", "Screens/s.bmp", "Textures/t.png", "Saves/keep.txt", "Assets/asset.bin"
	];

	/// <summary>
	/// Writes <see cref="GameFiles"/> into the engine folder of the project.
	/// </summary>
	public static void AddGameFiles(FixtureProject project)
	{
		string engineRoot = project.Options.LegacyStructure ? project.Root : Path.Combine(project.Root, "Engine");

		foreach (string file in GameFiles)
			FixtureProjects.WriteText(engineRoot, file, "game file");
	}

	/// <summary>
	/// Writes the files that an engine update looks at into the project, with <see cref="OldText"/> as their text, plus the ones it must keep.
	/// </summary>
	public static void SeedForUpdate(FixtureProject project)
	{
		string root = project.Root;

		if (project.EngineId == EngineIds.Ten)
		{
			foreach (string file in new[]
			{
				"Engine/Bin/x64/TombEngine.exe", "Engine/Bin/x64/lib.dll", "Engine/Bin/x64/stale.dll",
				"Engine/Shaders/Bin/compiled.bin", "Engine/Shaders/Common.hlsl", "Engine/Shaders/Stale.hlsl",
				"Engine/Scripts/Engine/Core.lua", "Engine/Scripts/Engine/Removed.lua",
				"Engine/Scripts/SystemStrings.lua", "Engine/Scripts/Settings.lua"
			})
			{
				FixtureProjects.WriteText(root, file, OldText);
			}

			// A file the user owns. The update must not touch it.
			FixtureProjects.WriteText(root, "Engine/Scripts/Gameflow.lua", UserText);
			FixtureProjects.WriteText(root, "Engine/Scripts/Strings.lua", UserText);
			FixtureProjects.WriteText(root, "Engine/Audio/Existing.wav", UserText);

			return;
		}

		foreach (string file in new[] { "Engine/TRX.exe", "Engine/cfg/shaders/s.glsl", "Engine/cfg/shaders/stale.glsl", "Engine/Helper.exe" })
			FixtureProjects.WriteText(root, file, OldText);

		FixtureProjects.WriteText(root, "Engine/cfg/TR1X_gameflow.json5", UserText);
		FixtureProjects.WriteText(root, "Engine/data/level1.phd", UserText);
	}

	/// <summary>
	/// Writes the packages that an engine update reads: <c>TEN.zip</c>, <c>TR1.zip</c>, <c>TR2X.zip</c> and <c>TR3X.zip</c> into the presets folder, and
	/// <c>TEN External DLLs.zip</c> and <c>TEN Resources.zip</c> into the shared folder. Every entry has <see cref="NewText"/> as its text.
	/// </summary>
	public static void CreateUpdatePackages(string presetsDirectory, string sharedDirectory)
	{
		Directory.CreateDirectory(presetsDirectory);
		Directory.CreateDirectory(sharedDirectory);

		WriteZip(Path.Combine(presetsDirectory, "TEN.zip"),
		[
			"Engine/Bin/x64/TombEngine.exe", "Engine/Bin/x64/lib.dll",
			"Engine/Shaders/Common.hlsl", "Engine/Shaders/Bin/", "Engine/Shaders/New.hlsl",
			"Engine/Scripts/Engine/", "Engine/Scripts/Engine/Core.lua", "Engine/Scripts/Engine/Added.lua",
			"Engine/Scripts/SystemStrings.lua", "Engine/Scripts/Settings.lua", "Engine/Scripts/Gameflow.lua", "Engine/Scripts/Strings.lua",
			"Engine/Audio/Existing.wav"
		]);

		WriteZip(Path.Combine(sharedDirectory, "TEN External DLLs.zip"), ["Engine/Bin/x64/external.dll"]);
		WriteZip(Path.Combine(sharedDirectory, "TEN Resources.zip"), ["Engine/Audio/Existing.wav", "Engine/Audio/Added.wav", "Engine/Textures/default.png"]);

		string[] trxEntries =
		[
			"Engine/TRX.exe", "Engine/Helper.exe", "Engine/Other.exe",
			"Engine/cfg/shaders/s.glsl", "Engine/cfg/shaders/new.glsl", "Engine/cfg/TR1X_gameflow.json5", "Engine/data/level1.phd"
		];

		foreach (string archive in new[] { "TR1.zip", "TR2X.zip", "TR3X.zip" })
			WriteZip(Path.Combine(presetsDirectory, archive), trxEntries);
	}

	private static void WriteZip(string path, IEnumerable<string> entryNames)
	{
		using FileStream stream = File.Create(path);
		using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

		foreach (string entryName in entryNames)
		{
			ZipArchiveEntry entry = archive.CreateEntry(entryName);

			if (entryName.EndsWith('/'))
				continue;

			using Stream entryStream = entry.Open();
			entryStream.Write(Encoding.UTF8.GetBytes(NewText));
		}
	}
}
