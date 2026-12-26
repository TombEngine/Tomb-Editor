using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// Reads a <c>.trproj</c> file of either format. It only reads: a file of the XML format of the older releases is turned into a document in memory and nothing is written
/// to disk, so reading a project never changes it (see <see cref="ProjectMigrator"/> for the migration).
/// </summary>
public sealed class ProjectFileReader
{
	private readonly IEngineCatalog _catalog;

	/// <summary>
	/// Creates a reader.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public ProjectFileReader(IEngineCatalog catalog)
		=> _catalog = catalog;

	/// <summary>
	/// Reads a project file.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <returns>The document and the format of the file.</returns>
	/// <exception cref="ProjectFileException">The file cannot be read, is not a project file, has a format version that is not read, or names an unknown engine.</exception>
	public ProjectFileContent Read(string path)
	{
		string text = ReadText(path);

		if (TrprojFormat.DetectFormat(text) == ProjectFileFormat.LegacyXml)
		{
			ProjectFileContent legacy = LegacyTrprojReader.Read(path, text, _catalog);

			// A migration writes what the reader returns, so what the reader would reject in a JSON file it must not return from an XML one either.
			Validate(path, legacy.Document);

			return legacy;
		}

		return new(ReadJson(path, text), ProjectFileFormat.Json, TrprojFormat.CurrentVersion, []);
	}

	private static string ReadText(string path)
	{
		try
		{
			return File.ReadAllText(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new ProjectFileException(ProjectFileProblem.Unreadable, path, "The project file " + Path.GetFileName(path) + " cannot be read: " + exception.Message, innerException: exception);
		}
	}

	private ProjectDocument ReadJson(string path, string text)
	{
		int version = ReadFormatVersion(path, text);

		if (version != TrprojFormat.CurrentVersion)
		{
			string reason = version > TrprojFormat.CurrentVersion
				? "was saved by a newer version of the IDE"
				: "has a format that was never released";

			throw new ProjectFileException(
				ProjectFileProblem.UnsupportedFormatVersion,
				path,
				"The project file " + Path.GetFileName(path) + " has the format version " + version + " and " + reason + ". This version reads the format version " + TrprojFormat.CurrentVersion + ".",
				version);
		}

		TrprojFile file;

		try
		{
			file = JsonSerializer.Deserialize(text, TrprojJsonContext.Default.TrprojFile) ?? throw new JsonException("The file is empty.");
		}
		catch (JsonException exception)
		{
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + Path.GetFileName(path) + " is not valid: " + exception.Message, innerException: exception);
		}

		ProjectDocument document = file.ToDocument()
			?? throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + Path.GetFileName(path) + " has a required value that is null.");

		Validate(path, document);

		return document;
	}

	// The format version is read before the rest, so that a file of a newer format is reported as that and not as a file with members that are not known.
	private static int ReadFormatVersion(string path, string text)
	{
		try
		{
			using JsonDocument json = JsonDocument.Parse(text);

			if (json.RootElement.ValueKind == JsonValueKind.Object
				&& json.RootElement.TryGetProperty("formatVersion", out JsonElement version)
				&& version.ValueKind == JsonValueKind.Number
				&& version.TryGetDecimal(out decimal number)
				&& number == decimal.Truncate(number)
				&& number is >= int.MinValue and <= int.MaxValue)
			{
				return (int)number;
			}

			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + Path.GetFileName(path) + " has no format version.");
		}
		catch (JsonException exception)
		{
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + Path.GetFileName(path) + " is not JSON or XML: " + exception.Message, innerException: exception);
		}
	}

	private void Validate(string path, ProjectDocument document)
	{
		string fileName = Path.GetFileName(path);

		if (!_catalog.TryGet(document.Engine, out _))
			throw new ProjectFileException(ProjectFileProblem.UnknownEngine, path, "The project file " + fileName + " names the engine '" + document.Engine + "', which this version does not know.");

		if (string.IsNullOrWhiteSpace(document.Name))
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " has no project name.");

		if (document.Languages.Count == 0 || document.Languages.Any(string.IsNullOrWhiteSpace) || string.IsNullOrWhiteSpace(document.DefaultLanguage))
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " has no languages.");

		if (document.Languages.Distinct(StringComparer.Ordinal).Count() != document.Languages.Count)
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " lists a language twice.");

		string?[] paths = [document.LevelsFolder, document.ScriptFolder, document.PluginsFolder, .. document.Levels.Select(static level => level.Folder)];

		if (paths.Any(static stored => stored is not null && string.IsNullOrWhiteSpace(stored)) || document.Levels.Any(static level => string.IsNullOrWhiteSpace(level.Name)))
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " has an empty name or path.");

		// The paths of the file have forward slashes, so that it reads the same everywhere (StoredPath).
		if (paths.Any(static stored => stored is not null && stored.Contains('\\', StringComparison.Ordinal)))
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " has a path with a backslash; the paths of the format have forward slashes.");

		// The startup file is the name of a file in the level folder, not a path.
		if (document.Levels.Any(static level => level.StartupFile is { } startupFile && (string.IsNullOrWhiteSpace(startupFile) || startupFile.AsSpan().IndexOfAny('/', '\\') >= 0)))
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, path, "The project file " + fileName + " has a startup file that is empty or has a folder in it.");
	}
}

/// <summary>
/// What a project file holds, and in which format it was.
/// </summary>
/// <param name="Document">The project.</param>
/// <param name="Format">The format of the file that was read. A <see cref="ProjectFileFormat.LegacyXml"/> file is migrated before it is saved (see <see cref="ProjectMigrator"/>).</param>
/// <param name="FormatVersion">The format version of the file that was read.</param>
/// <param name="Changes">What turning the old format into a document changed or could not keep; empty for a file of the current format.</param>
public sealed record ProjectFileContent(ProjectDocument Document, ProjectFileFormat Format, int FormatVersion, IReadOnlyList<MigrationChange> Changes);
