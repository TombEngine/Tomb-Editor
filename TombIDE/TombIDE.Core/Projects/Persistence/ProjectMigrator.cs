using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// Migrates a project file of the XML format of the older releases (V1) to the current JSON format. The migration goes one way: the project is written as
/// <c>&lt;sanitized project name&gt;.trproj</c> next to the old file, the old file is kept as <c>&lt;its file name&gt;.v1.bak</c>, and the JSON file is what the project
/// is saved to from then on. Nothing else is written: no level folder is touched.
/// </summary>
public sealed class ProjectMigrator
{
	private const string BackupSuffix = ".v1.bak";

	private readonly ProjectFileReader _reader;
	private readonly ProjectFileWriter _writer = new();

	/// <summary>
	/// Creates a migrator.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public ProjectMigrator(IEngineCatalog catalog)
		=> _reader = new ProjectFileReader(catalog);

	/// <summary>
	/// Migrates a V1 project file.
	/// </summary>
	/// <param name="path">The path of the V1 file.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new file is written.</param>
	/// <returns>What the migration did, for the user interface to announce.</returns>
	/// <exception cref="ProjectFileException">
	/// The file is not a readable V1 project file, or a file that is not the project file is in the way of the new name, or a file could not be written. A failed migration
	/// leaves the folder as it was.
	/// </exception>
	public async Task<ProjectMigrationResult> MigrateAsync(string path, CancellationToken cancellationToken = default)
	{
		string source = Path.GetFullPath(path);
		ProjectFileContent content = _reader.Read(source);

		if (content.Format != ProjectFileFormat.LegacyXml)
			throw new ProjectFileException(ProjectFileProblem.InvalidContent, source, "The project file " + Path.GetFileName(source) + " is not in the XML format of the older releases; there is nothing to migrate.");

		string folder = Path.GetDirectoryName(source) ?? string.Empty;
		string target = Path.Combine(folder, ProjectFileNames.FileNameFor(content.Document.Name));
		bool isRenamed = !string.Equals(source, target, StringComparison.OrdinalIgnoreCase);

		if (isRenamed && File.Exists(target))
		{
			throw new ProjectFileException(
				ProjectFileProblem.TargetExists,
				target,
				"The project file " + Path.GetFileName(target) + " already exists in the folder of " + Path.GetFileName(source) + ", so the project cannot be migrated to that name.");
		}

		string backup = FreeBackupPath(source);

		CopyOriginal(source, backup);

		try
		{
			await _writer.WriteAsync(target, content.Document, cancellationToken).ConfigureAwait(false);
		}
		catch
		{
			// The old file is still where it was; the copy of it is of no use.
			TryDelete(backup);

			throw;
		}

		var changes = new List<MigrationChange> { new(MigrationChangeKind.FormatConverted, "1", TrprojFormat.CurrentVersion.ToString(CultureInfo.InvariantCulture)) };

		if (isRenamed)
		{
			changes.Add(new(MigrationChangeKind.FileRenamed, Path.GetFileName(source), Path.GetFileName(target)));

			// The old file is now the backup. A file that cannot be removed is announced, not an error: the project is migrated.
			if (!TryDelete(source))
				changes.Add(new(MigrationChangeKind.OriginalNotRemoved, source));
		}

		changes.AddRange(content.Changes);

		return new(target, backup, content.Document, changes);
	}

	// The backup of "name.trproj" is "name.trproj.v1.bak"; when that is taken by an earlier migration it is "name.trproj.v1.2.bak" and so on.
	private static string FreeBackupPath(string source)
	{
		string backup = source + BackupSuffix;

		for (int number = 2; File.Exists(backup); number++)
			backup = source + ".v1." + number + ".bak";

		return backup;
	}

	private static void CopyOriginal(string source, string backup)
	{
		try
		{
			File.Copy(source, backup, overwrite: false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new ProjectFileException(ProjectFileProblem.WriteFailed, backup, "The backup " + Path.GetFileName(backup) + " of the old project file could not be written: " + exception.Message, innerException: exception);
		}
	}

	private static bool TryDelete(string path)
	{
		try
		{
			File.Delete(path);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}

/// <summary>
/// What the migration of a V1 project file did.
/// </summary>
/// <param name="ProjectFilePath">The path of the new project file, named after the sanitized project name. It is the file that the project is saved to from now on.</param>
/// <param name="BackupFilePath">The path of the old file, kept as <c>.v1.bak</c>.</param>
/// <param name="Document">The project, as the new file has it.</param>
/// <param name="Changes">What changed or could not be kept, in the order that a message lists it.</param>
public sealed record ProjectMigrationResult(string ProjectFilePath, string BackupFilePath, ProjectDocument Document, IReadOnlyList<MigrationChange> Changes);
