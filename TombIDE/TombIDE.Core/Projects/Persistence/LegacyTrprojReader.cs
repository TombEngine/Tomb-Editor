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
/// and is absolute otherwise.
/// </remarks>
internal static class LegacyTrprojReader
{
	private const string ProjectDirectoryKey = "$(ProjectDirectory)";
	private const string LatestFileKey = "$(LatestFile)";

	private static readonly string[] s_projectElements = ["Name", "GameVersion", "LevelsPath", "ScriptPath", "LaunchFilePath", "Levels"];
	private static readonly string[] s_levelElements = ["Name", "DataFileName", "FolderPath", "SpecificFile"];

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
			changes.Add(new(MigrationChangeKind.NameTakenFromFolder, null, name));
		}

		string? scriptPath = ConvertPath(root.Element("ScriptPath")?.Value, projectFolder);

		if (!engine.Script.AllowsCustomFolder && scriptPath is not null)
		{
			changes.Add(new(MigrationChangeKind.ScriptFolderIgnored, scriptPath, null));
			scriptPath = null;
		}

		changes.AddRange(UnknownElements(root, s_projectElements));

		var document = new ProjectDocument
		{
			Name = name,
			Engine = engine.Id,
			LevelsFolder = ConvertPath(root.Element("LevelsPath")?.Value, projectFolder) ?? ProjectFolderNames.Levels,
			ScriptFolder = scriptPath,
			PluginsFolder = engine.Features.PluginsFolder,
			LaunchFile = ConvertPath(root.Element("LaunchFilePath")?.Value, projectFolder),
			Levels = ReadLevels(root, projectFolder, changes)
		};

		return new(document, ProjectFileFormat.LegacyXml, TrprojFormat.LegacyXmlVersion, changes);
	}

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

			if (ConvertPath(level.Element("FolderPath")?.Value, projectFolder) is not { } folder)
			{
				changes.Add(new(MigrationChangeKind.LevelDropped, name, null));
				continue;
			}

			if (level.Element("DataFileName")?.Value is { } dataFileName && !string.IsNullOrWhiteSpace(dataFileName))
				changes.Add(new(MigrationChangeKind.LevelDataFileNameDropped, name, dataFileName.Trim()));

			changes.AddRange(UnknownElements(level, s_levelElements));

			string? specificFile = level.Element("SpecificFile")?.Value.Trim();

			levels.Add(new(
				name.Length == 0 ? Path.GetFileName(folder) : name,
				folder,
				string.IsNullOrEmpty(specificFile) || specificFile == LatestFileKey ? null : specificFile));
		}

		return levels;
	}

	private static IEnumerable<MigrationChange> UnknownElements(XElement element, string[] known)
		=> element.Elements().Where(child => !known.Contains(child.Name.LocalName)).Select(static child => new MigrationChange(MigrationChangeKind.UnknownValueIgnored, child.Name.LocalName));

	// A path of the V1 file is $(ProjectDirectory) and a relative path, or an absolute path. Both become the stored form of the new file.
	private static string? ConvertPath(string? value, string projectFolder)
	{
		string path = value?.Trim() ?? string.Empty;

		if (path.Length == 0)
			return null;

		if (path.StartsWith(ProjectDirectoryKey, StringComparison.Ordinal))
			path = path[ProjectDirectoryKey.Length..].TrimStart('\\', '/');

		if (path.Length == 0)
			path = ".";

		return StoredPath.From(Path.GetFullPath(path, projectFolder), projectFolder);
	}
}
