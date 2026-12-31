using System.Text;

namespace TombIDE.Fixtures;

/// <summary>
/// Generates fixture projects: the folder layout that the legacy TombIDE creates for each engine, with stamped executables, script files, levels and a V1
/// <c>.trproj</c>. Everything is written in code into a <see cref="FixtureWorkspace"/>; nothing is checked in.
/// </summary>
public static class FixtureProjects
{
	public const string DefaultName = "Fixture Project";

	/// <summary>The <c>ProductVersion</c> of a current TRX executable.</summary>
	public const string TrxProductVersion = "TRX 1.12.3";

	/// <summary>The <c>ProductVersion</c> of an executable of the old single-game engine (<c>Tomb1Main.exe</c>), which has its own prefix.</summary>
	public const string OldSingleGameProductVersion = "TR1X 4.8.0.0";

	/// <summary>The <c>ProductVersion</c> of the old executable <c>TR2X.exe</c>, which has no prefix.</summary>
	public const string OldUnprefixedProductVersion = "2.3.0";

	public const string TenFileVersion = "1.7.2.0";
	public const string TrngProductVersion = "1, 3, 0, 5";

	/// <summary>The <c>FileVersion</c> of <c>TRNGCE.dll</c>, which numbers its versions in its own way.</summary>
	public const string TrngceFileVersion = "1, 0, 2, 0";

	/// <summary>The <c>ProductVersion</c> of <c>TRNGCE.dll</c>, which TombIDE does not read.</summary>
	public const string TrngceProductVersion = "9, 9, 9, 9";
	public const string Tr2MainProductVersion = "2.4.1";
	public const string Tomb3ProductVersion = "3.1.0";

	private const string ProjectDirectoryKey = "$(ProjectDirectory)";

	/// <summary>
	/// Generates a project of the given engine in a new subfolder of the workspace.
	/// </summary>
	public static FixtureProject Create(FixtureWorkspace workspace, string engineId, FixtureOptions options, string name = DefaultName)
	{
		string root = workspace.PathOf(name);
		string engineRoot = options.LegacyStructure ? string.Empty : "Engine/";

		Directory.CreateDirectory(root);

		(string executable, string scriptFolder) = Layout(engineId, options, engineRoot);

		WriteEngineFiles(root, engineId, options, engineRoot, executable);

		string? launcher = null;

		if (!options.LegacyStructure)
		{
			launcher = "PLAY.exe";
			VersionResource.WriteStampedFile(Path.Combine(root, launcher), originalFilename: "launch.exe");
		}

		Directory.CreateDirectory(Path.Combine(root, options.LevelsFolderName));

		if (engineId is EngineIds.Trng or EngineIds.Trngce)
			Directory.CreateDirectory(Path.Combine(root, "Plugins"));

		var levels = new List<FixtureLevel>
		{
			new("Moss Garden", options.LevelsFolderName + "/Moss Garden", "Moss Garden.prj2"),
			new("Salt Cellar", options.LevelsFolderName + "/Salt Cellar", null)
		};

		if (options.WithExternalLevel)
			levels.Add(new("Harbor Vault", "../External Levels/Harbor Vault", "Harbor Vault.prj2"));

		foreach (FixtureLevel level in levels)
			WriteLevel(Path.GetFullPath(Path.Combine(root, level.Folder)), level);

		var project = new FixtureProject
		{
			EngineId = engineId,
			Name = name,
			Root = root,
			Options = options,
			Levels = levels,
			ExecutablePath = executable,
			LauncherPath = launcher,
			ScriptFolder = scriptFolder
		};

		WriteV1Trproj(project);

		return project;
	}

	/// <summary>
	/// The <c>GameVersion</c> value that the V1 <c>.trproj</c> has for an engine. A TR1X project is stored as <c>TR1</c>.
	/// </summary>
	public static string V1GameVersion(string engineId) => engineId switch
	{
		EngineIds.Ten => "TombEngine",
		EngineIds.Trle => "TR4",
		EngineIds.Trng => "TRNG",
		EngineIds.Trngce => "TRNGCE",
		EngineIds.Tr1x => "TR1",
		EngineIds.Tr2x => "TR2X",
		EngineIds.Tr3x => "TR3X",
		EngineIds.Tr2Main => "TR2",
		EngineIds.Tomb3 => "TR3",
		_ => throw new ArgumentOutOfRangeException(nameof(engineId), engineId, "Unknown engine id.")
	};

	/// <summary>
	/// Writes a text file below <paramref name="root"/>, creating its folders.
	/// </summary>
	public static string WriteText(string root, string relativePath, string text = "fixture")
	{
		string path = Path.GetFullPath(Path.Combine(root, relativePath));

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text, new UTF8Encoding(false));

		return path;
	}

	private static (string Executable, string ScriptFolder) Layout(string engineId, FixtureOptions options, string engineRoot) => engineId switch
	{
		EngineIds.Ten => (engineRoot + (options.TenWithoutBin ? "TombEngine.exe" : "Bin/x64/TombEngine.exe"), engineRoot + "Scripts"),
		EngineIds.Trle or EngineIds.Trng or EngineIds.Trngce => (engineRoot + "tomb4.exe", options.CustomScriptFolder ?? "Script"),
		EngineIds.Tr2Main => (engineRoot + "Tomb2.exe", options.CustomScriptFolder ?? "Script"),
		EngineIds.Tomb3 => (engineRoot + "tomb3.exe", options.CustomScriptFolder ?? "Script"),
		EngineIds.Tr1x => (engineRoot + (options.LegacyExecutableName ? "Tomb1Main.exe" : "TRX.exe"), engineRoot + "cfg"),
		EngineIds.Tr2x => (engineRoot + (options.LegacyExecutableName ? "TR2X.exe" : "TRX.exe"), engineRoot + "cfg"),
		EngineIds.Tr3x => (engineRoot + "TRX.exe", engineRoot + "cfg"),
		_ => throw new ArgumentOutOfRangeException(nameof(engineId), engineId, "Unknown engine id.")
	};

	private static void WriteEngineFiles(string root, string engineId, FixtureOptions options, string engineRoot, string executable)
	{
		string executablePath = Path.Combine(root, executable);

		switch (engineId)
		{
			case EngineIds.Ten:
				VersionResource.WriteStampedFile(executablePath, fileVersion: TenFileVersion, productVersion: "1.7.2");
				WriteText(root, engineRoot + "Scripts/Gameflow.lua");
				WriteText(root, engineRoot + "Scripts/Strings.lua");
				WriteText(root, engineRoot + "Scripts/Settings.lua");
				WriteText(root, engineRoot + "Scripts/SystemStrings.lua");
				WriteText(root, engineRoot + "Scripts/Engine/Core.lua");
				break;

			case EngineIds.Trle:
			case EngineIds.Trng:
			case EngineIds.Trngce:
				WriteText(root, executable, "executable");
				WriteClassicScripts(root, options);

				// The community edition keeps the library of TRNG beside its own, so its detection has to prefer it over TRNG.
				if (engineId is EngineIds.Trng or EngineIds.Trngce)
					VersionResource.WriteStampedFile(Path.Combine(root, engineRoot + "Tomb_NextGeneration.dll"), productVersion: TrngProductVersion);

				if (engineId == EngineIds.Trngce)
					VersionResource.WriteStampedFile(Path.Combine(root, engineRoot + "TRNGCE.dll"), fileVersion: TrngceFileVersion, productVersion: TrngceProductVersion);

				break;

			case EngineIds.Tr2Main:
				WriteText(root, executable, "executable");
				VersionResource.WriteStampedFile(Path.Combine(root, engineRoot + "TR2Main.dll"), productVersion: Tr2MainProductVersion);
				WriteClassicScripts(root, options);
				break;

			case EngineIds.Tomb3:
				VersionResource.WriteStampedFile(executablePath, productVersion: Tomb3ProductVersion);
				WriteClassicScripts(root, options);
				break;

			default:
				WriteTrxFiles(root, engineId, options, engineRoot, executablePath);
				break;
		}
	}

	private static void WriteClassicScripts(string root, FixtureOptions options)
	{
		string folder = options.CustomScriptFolder ?? "Script";

		WriteText(root, folder + "/Script.txt");
		WriteText(root, folder + "/English.txt");
	}

	private static void WriteTrxFiles(string root, string engineId, FixtureOptions options, string engineRoot, string executablePath)
	{
		string productVersion = engineId switch
		{
			EngineIds.Tr1x when options.LegacyExecutableName => OldSingleGameProductVersion,
			EngineIds.Tr2x when options.LegacyExecutableName => OldUnprefixedProductVersion,
			_ => TrxProductVersion
		};

		VersionResource.WriteStampedFile(executablePath, productVersion: productVersion);

		string prefix = engineId switch
		{
			EngineIds.Tr1x => "TR1X",
			EngineIds.Tr2x => "TR2X",
			_ => "TR3X"
		};

		WriteText(root, engineRoot + "cfg/" + prefix + "_gameflow.json5");

		// The level data: the legacy detection tells the TRX engines apart by counting these files.
		string extension = engineId == EngineIds.Tr1x ? ".phd" : ".tr2";

		WriteText(root, engineRoot + "data/level1" + extension);
		WriteText(root, engineRoot + "data/level2" + extension);
	}

	private static void WriteLevel(string folder, FixtureLevel level)
	{
		Directory.CreateDirectory(folder);

		string startup = level.StartupFile is null
			? string.Empty
			: "\n\t<StartupFile>" + level.StartupFile + "</StartupFile>";

		WriteText(folder, "project.trlvl", "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<LevelProject xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" "
			+ "xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" FileFormatVersion=\"1.0\">\n\t<Name>" + level.Name + "</Name>" + startup + "\n</LevelProject>");

		WriteText(folder, level.StartupFile ?? level.Name + ".prj2", "level project");
	}

	private static void WriteV1Trproj(FixtureProject project)
	{
		var xml = new StringBuilder();

		xml.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n");
		xml.Append("<Project xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\n");
		xml.Append("\t<Name>").Append(project.Name).Append("</Name>\n");
		xml.Append("\t<GameVersion>").Append(V1GameVersion(project.EngineId)).Append("</GameVersion>\n");
		xml.Append("\t<LevelsPath>").Append(Key(project.Options.LevelsFolderName)).Append("</LevelsPath>\n");
		xml.Append("\t<ScriptPath>").Append(Key(project.ScriptFolder)).Append("</ScriptPath>\n");
		xml.Append("\t<LaunchFilePath>").Append(Key(project.LauncherPath ?? Path.GetFileName(project.ExecutablePath))).Append("</LaunchFilePath>\n");
		xml.Append("\t<Levels>\n");

		foreach (FixtureLevel level in project.Levels)
		{
			string folder = level.Folder.StartsWith("..", StringComparison.Ordinal)
				? Path.GetFullPath(Path.Combine(project.Root, level.Folder))
				: Key(level.Folder);

			xml.Append("\t\t<ProjectLevel>\n");
			xml.Append("\t\t\t<Name>").Append(level.Name).Append("</Name>\n");
			xml.Append("\t\t\t<FolderPath>").Append(folder).Append("</FolderPath>\n");
			xml.Append("\t\t\t<SpecificFile>").Append(level.StartupFile ?? "$(LatestFile)").Append("</SpecificFile>\n");
			xml.Append("\t\t</ProjectLevel>\n");
		}

		xml.Append("\t</Levels>\n");
		xml.Append("</Project>\n");

		File.WriteAllText(project.TrprojPath, xml.ToString(), new UTF8Encoding(false));
	}

	private static string Key(string relativePath)
		=> ProjectDirectoryKey + "\\" + relativePath.Replace('/', '\\');
}
