using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
	private readonly Func<string, ProjectDocument, CancellationToken, Task> _writeProject;

	/// <summary>
	/// Creates a migrator.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public ProjectMigrator(IEngineCatalog catalog)
		: this(catalog, new ProjectFileWriter().WriteAsync)
	{ }

	// The tests replace the write to show what the migration does with its backup when the write fails in a way that the real writer cannot be made to fail.
	internal ProjectMigrator(IEngineCatalog catalog, Func<string, ProjectDocument, CancellationToken, Task> writeProject)
	{
		_reader = new ProjectFileReader(catalog);
		_writeProject = writeProject;
	}

	/// <summary>
	/// Migrates a V1 project file.
	/// </summary>
	/// <param name="path">The path of the V1 file.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new file is written.</param>
	/// <returns>
	/// What the migration did, for the user interface to announce. When the old file has a project file of the new format beside it already (an earlier migration that
	/// could not remove the old file), nothing is written and the result is the project file that is there, with <see cref="MigrationChangeKind.AlreadyMigrated"/>.
	/// </returns>
	/// <exception cref="ProjectFileException">
	/// The file is not a readable V1 project file, or a file that is not a project file is in the way of the new name, or a file could not be written. A migration that
	/// failed for certain leaves the folder as it was. When it is not certain whether the new file took effect (<see cref="ProjectFileProblem.WriteStateUnknown"/>), the
	/// backup of the old file is kept.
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
			return FindMigratedProject(source, target);

		string backup = FreeBackupPath(source);

		WriteBackup(source, backup);

		try
		{
			await _writeProject(target, content.Document, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is OperationCanceledException or ProjectFileException { Problem: not ProjectFileProblem.WriteStateUnknown })
		{
			// The new file was not published, so the old file is still where it was and the copy of it is of no use. When it is not known whether the new file took effect
			// the copy is kept: after an in-place migration it can be all that is left of the old content.
			TryDelete(backup);

			throw;
		}

		var changes = new List<MigrationChange> { new(MigrationChangeKind.FormatConverted, "1", TrprojFormat.CurrentVersion.ToString(CultureInfo.InvariantCulture)) };

		if (isRenamed)
		{
			changes.Add(new(MigrationChangeKind.FileRenamed, Path.GetFileName(source), Path.GetFileName(target)));

			// The old file is now the backup. A file that cannot be removed (it is read-only) is announced, not an error: the project is migrated.
			if (!TryDelete(source))
				changes.Add(new(MigrationChangeKind.OriginalNotRemoved, source));
		}

		changes.AddRange(content.Changes);

		return new(target, backup, content.Document, changes);
	}

	// The name of the new file is taken. It is fine when it is the project that an earlier migration wrote (which could not remove the old file, so the old file is still
	// being opened): the answer is that project. Another file in the way is an error.
	private ProjectMigrationResult FindMigratedProject(string source, string target)
	{
		ProjectFileContent existing;

		try
		{
			existing = _reader.Read(target);
		}
		catch (ProjectFileException exception)
		{
			throw new ProjectFileException(
				ProjectFileProblem.TargetExists,
				target,
				"The project file " + Path.GetFileName(target) + " already exists in the folder of " + Path.GetFileName(source) + " and is not a project file, so the project cannot be migrated to that name.",
				innerException: exception);
		}

		if (existing.Format != ProjectFileFormat.Json)
		{
			throw new ProjectFileException(
				ProjectFileProblem.TargetExists,
				target,
				"The project file " + Path.GetFileName(target) + " already exists in the folder of " + Path.GetFileName(source) + " and is not in the current format, so the project cannot be migrated to that name.");
		}

		return new(target, null, existing.Document, [new(MigrationChangeKind.AlreadyMigrated, Path.GetFileName(source), Path.GetFileName(target))]);
	}

	// The backup of "name.trproj" is "name.trproj.v1.bak"; when that is taken by an earlier migration it is "name.trproj.v1.2.bak" and so on.
	private static string FreeBackupPath(string source)
	{
		string backup = source + BackupSuffix;

		for (int number = 2; File.Exists(backup); number++)
			backup = source + ".v1." + number + ".bak";

		return backup;
	}

	// The copy is made through a stream and flushed to disk before the new file is published: the backup must be there when the new file replaces the old one. It is a new
	// file, so it is never read-only, whatever the old file is (File.Copy would keep the attribute, and a read-only backup cannot be deleted again).
	private static void WriteBackup(string source, string backup)
	{
		FileStream? output = null;

		try
		{
			using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);

			output = new FileStream(backup, FileMode.CreateNew, FileAccess.Write, FileShare.None);

			using (output)
			{
				input.CopyTo(output);
				output.Flush(flushToDisk: true);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A backup that is only partly written is of no use. A backup that was never created (the name is taken) is somebody else's file.
			if (output is not null)
				TryDelete(backup);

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
/// <param name="ProjectFilePath">The path of the project file, named after the sanitized project name. It is the file that the project is saved to from now on.</param>
/// <param name="BackupFilePath">The path of the old file, kept as <c>.v1.bak</c>; <see langword="null"/> when the project was already migrated and nothing was written.</param>
/// <param name="Document">The project, as the project file has it.</param>
/// <param name="Changes">What changed or could not be kept, in the order that a message lists it.</param>
public sealed record ProjectMigrationResult(string ProjectFilePath, string? BackupFilePath, ProjectDocument Document, IReadOnlyList<MigrationChange> Changes)
{
	/// <summary>Whether the project was migrated before, so that this call wrote nothing and the user interface opens <see cref="ProjectFilePath"/>.</summary>
	public bool IsAlreadyMigrated => Changes.Any(static change => change.Kind == MigrationChangeKind.AlreadyMigrated);
}
