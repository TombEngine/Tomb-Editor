using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// Reads the XML <c>.trproj</c> of the older releases (format version 1) into a <see cref="ProjectDocument"/>. It only reads: the legacy reader wrote a
/// <c>project.trlvl</c> into the folder of every listed level, and this one writes nothing.
/// </summary>
/// <remarks>
/// The V1 file has the elements <c>Name</c>, <c>GameVersion</c>, <c>LevelsPath</c>, <c>ScriptPath</c>, <c>LaunchFilePath</c> and a list of <c>ProjectLevel</c> with
/// <c>Name</c>, <c>DataFileName</c>, <c>FolderPath</c> and <c>SpecificFile</c>. A path in it starts with <c>$(ProjectDirectory)</c> when it is inside the project folder
/// and is absolute otherwise. <c>LaunchFilePath</c> and <c>DataFileName</c> are known and not kept: the launcher of a project is always derived from its files, and no release uses a
/// data file name, so the migration says nothing about either.
/// </remarks>
internal static class LegacyTrprojReader
{
	private const string ProjectDirectoryKey = "$(ProjectDirectory)";
	private const string LatestFileKey = "$(LatestFile)";

	private static readonly string[] s_projectElements = ["Name", "GameVersion", "LevelsPath", "ScriptPath", "LaunchFilePath", "Levels"];
	private static readonly string[] s_levelElements = ["Name", "DataFileName", "FolderPath", "SpecificFile"];

	// The characters that a file or folder name cannot have, without the separators.
	private static readonly char[] s_invalidNameCharacters = [.. Path.GetInvalidFileNameChars().Where(static character => character is not ('\\' or '/'))];

	public static ProjectFileContent Read(string path, string text, IEngineCatalog catalog)
	{
		string fileName = Path.GetFileName(path);
		XElement root = Parse(path, text);

		if (root.Name.LocalName == "GameProject")
		{
			throw new ProjectFileException(
				ProjectFileProblem.UnsupportedFormatVersion,
				path,
				"The project file " + fileName + " is in an XML format with the version 2, which was never released.",
				2);
		}

		if (root.Name.LocalName != "Project")
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " is not a project file: its root is " + root.Name.LocalName + ".");

		string projectFolder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
		var changes = new List<MigrationChange>();

		string gameVersion = root.Element("GameVersion")?.Value.Trim() ?? string.Empty;

		if (!LegacyGameVersions.TryGetEngineId(gameVersion, out string? engineId) || !catalog.TryGet(engineId, out EngineDefinition? engine))
		{
			throw new ProjectFileException(
				ProjectFileProblem.UnknownEngine,
				path,
				"The project file " + fileName + " has the game version '" + gameVersion + "', which this version does not know. It knows " + string.Join(", ", LegacyGameVersions.Values) + ".");
		}

		changes.Add(new(MigrationChangeKind.EngineMapped, gameVersion, engineId));

		string name = root.Element("Name")?.Value.Trim() ?? string.Empty;

		if (name.Length == 0)
		{
			name = Path.GetFileName(projectFolder);

			if (name.Length == 0)
				name = ProjectFileNames.FallbackName;

			changes.Add(new(MigrationChangeKind.NameTakenFromFolder, null, name));
		}

		string? scriptPath = ConvertPath(root.Element("ScriptPath")?.Value, projectFolder, path);

		if (!engine.Script.AllowsCustomFolder && scriptPath is not null)
		{
			// The legacy Save always wrote the script folder, so for an engine that fixes it the value is the fixed folder itself. It is only worth a message when it is not.
			if (!IsFixedScriptFolder(scriptPath, engine.Script))
				changes.Add(new(MigrationChangeKind.ScriptFolderIgnored, scriptPath, null));

			scriptPath = null;
		}

		changes.AddRange(UnknownElements(root, s_projectElements));

		var document = new ProjectDocument
		{
			Name = name,
			Engine = engine.Id,
			LevelsFolder = ConvertPath(root.Element("LevelsPath")?.Value, projectFolder, path) ?? ProjectFolderNames.Levels,
			ScriptFolder = scriptPath,
			Levels = ReadLevels(root, projectFolder, changes)
		};

		return new(document, ProjectFileFormat.LegacyXml, TrprojFormat.LegacyXmlVersion, changes);
	}

	// The fixed script folder is in the engine folder: Engine/cfg in a project with an Engine folder, and cfg in one without.
	private static bool IsFixedScriptFolder(string stored, ScriptLayout script)
		=> script.FixedFolder is { } fixedFolder
			&& (string.Equals(stored, fixedFolder, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(stored, ProjectFolderNames.Engine + "/" + fixedFolder, StringComparison.OrdinalIgnoreCase));

	private static XElement Parse(string path, string text)
	{
		var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

		try
		{
			using var reader = XmlReader.Create(new StringReader(text), settings);

			return XDocument.Load(reader).Root ?? throw new XmlException("The file has no content.");
		}
		catch (XmlException exception)
		{
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + Path.GetFileName(path) + " is not valid XML: " + exception.Message, innerException: exception);
		}
	}

	private static List<LevelEntry> ReadLevels(XElement root, string projectFolder, List<MigrationChange> changes)
	{
		var levels = new List<LevelEntry>();

		foreach (XElement level in root.Element("Levels")?.Elements("ProjectLevel") ?? [])
		{
			string name = level.Element("Name")?.Value.Trim() ?? string.Empty;

			// A level with no folder, or with one that cannot be a path, is not kept.
			if (!TryConvertPath(level.Element("FolderPath")?.Value, projectFolder, out string? stored) || stored is not { } folder)
			{
				changes.Add(new(MigrationChangeKind.LevelDropped, name, null));
				continue;
			}

			changes.AddRange(UnknownElements(level, s_levelElements));

			if (name.Length == 0)
			{
				string folderName = Path.GetFileName(StoredPath.Resolve(folder, projectFolder));

				name = folderName.Length > 0 ? folderName : folder;
			}

			levels.Add(new(name, folder, ConvertStartupFile(level.Element("SpecificFile")?.Value, changes)));
		}

		return levels;
	}

	// The latest file is no value in the new format. A name with a folder in it (a hand-edited file) cannot be stored, since the startup file is a file in the level folder:
	// only its file name is kept, and the change is announced.
	private static string? ConvertStartupFile(string? value, List<MigrationChange> changes)
	{
		string? specificFile = value?.Trim();

		if (string.IsNullOrEmpty(specificFile) || specificFile == LatestFileKey)
			return null;

		if (specificFile.AsSpan().IndexOfAny('/', '\\') < 0)
			return specificFile;

		string fileName = specificFile[(specificFile.LastIndexOfAny(['/', '\\']) + 1)..].Trim();

		changes.Add(new(MigrationChangeKind.LevelStartupFileNormalized, specificFile, fileName.Length == 0 ? null : fileName));

		return fileName.Length == 0 ? null : fileName;
	}

	private static IEnumerable<MigrationChange> UnknownElements(XElement element, string[] known)
		=> element.Elements().Where(child => !known.Contains(child.Name.LocalName)).Select(static child => new MigrationChange(MigrationChangeKind.UnknownValueIgnored, child.Name.LocalName));

	// A path of the V1 file is decoded the way that the legacy code decodes it: a value that starts with $(ProjectDirectory) has every $(ProjectDirectory) in it replaced
	// by the project folder, with nothing trimmed and nothing added. The legacy writer encoded the project folder as a text prefix, so "$(ProjectDirectory) Assets" is the
	// folder "<project folder> Assets" next to the project folder and "$(ProjectDirectory)2\x" is "<project folder>2\x"; a separator after the key is not a rule. A value
	// without the key is an absolute path (a relative one is taken relative to the project folder). The result becomes the stored form of the new file.
	private static bool TryConvertPath(string? value, string projectFolder, out string? stored)
	{
		string path = value?.Trim() ?? string.Empty;

		stored = null;

		if (path.Length == 0)
			return true;

		string decoded = path.StartsWith(ProjectDirectoryKey, StringComparison.Ordinal) ? path.Replace(ProjectDirectoryKey, projectFolder, StringComparison.Ordinal) : path;

		try
		{
			string full = Path.GetFullPath(decoded, projectFolder);

			if (!HasOnlyUsableNames(full))
				return false;

			stored = StoredPath.From(full, projectFolder);

			return true;
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return false;
		}
	}

	// GetFullPath accepts a second drive letter in the middle of a path (the key twice in a value), which no file system does.
	private static bool HasOnlyUsableNames(string fullPath)
	{
		string names = fullPath[(Path.GetPathRoot(fullPath)?.Length ?? 0)..];

		return names.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).All(static name => name.IndexOfAny(s_invalidNameCharacters) < 0);
	}

	// A value that cannot be a path (the key twice in a value, which decodes to a second drive letter in the middle of the path) makes the whole file invalid.
	private static string? ConvertPath(string? value, string projectFolder, string filePath)
		=> TryConvertPath(value, projectFolder, out string? stored)
			? stored
			: throw new ProjectFileException(
				ProjectFileProblem.InvalidContent,
				filePath,
				"The project file " + Path.GetFileName(filePath) + " has the path '" + value?.Trim() + "', which is not a valid path.");
}
