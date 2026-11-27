using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Extraction;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Projects;

/// <summary>
/// Renames a project (plan step 3.3). The name is kept as the user typed it. The project file is named after the sanitized name and is renamed with it (the legacy IDE kept the
/// name of the engine executable), and the project folder is renamed too when the user wants it, after the sanitized name.
/// </summary>
public sealed class ProjectRenamer : IProjectRenamer
{
	private readonly ProjectFileWriter _writer = new();

	/// <inheritdoc/>
	public async Task<ProjectRenameResult> RenameAsync(Project project, string newName, bool renameFolder, CancellationToken cancellationToken = default)
	{
		string name = ProjectNameRules.Require(newName);
		bool nameChanged = !string.Equals(name, project.Name, StringComparison.Ordinal);
		string oldRoot = project.Root;
		string newRoot = renameFolder ? FindNewRoot(oldRoot, ProjectFileNames.Sanitize(name)) : oldRoot;
		bool folderRenamed = !string.Equals(newRoot, oldRoot, StringComparison.Ordinal);
		string newFileName = ProjectFileNames.FileNameFor(name);
		bool fileRenamed = !string.Equals(Path.GetFileName(project.FilePath), newFileName, StringComparison.Ordinal);

		// Nothing is renamed when only the folder was asked for, and it already has the name; the project file follows the name only when the name changes.
		if (!nameChanged && !folderRenamed)
			return new ProjectRenameResult(project, NameChanged: false, FolderRenamed: false, OldFileLeftBehind: null);

		if (!nameChanged)
		{
			newFileName = Path.GetFileName(project.FilePath);
			fileRenamed = false;
		}

		// Another project file of that name in the folder would be replaced by this project and then lost.
		if (fileRenamed && !string.Equals(Path.GetFileName(project.FilePath), newFileName, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(oldRoot, newFileName)))
			throw new ProjectChangeException(ProjectChangeProblem.FileExists, Path.Combine(oldRoot, newFileName), "A project file with the name " + newFileName + " is already in " + oldRoot + ".");

		if (folderRenamed)
			MoveFolder(oldRoot, newRoot);

		ProjectDocument document = Rebase(project.Document with { Name = name }, oldRoot, newRoot);
		string oldFile = Path.Combine(newRoot, Path.GetFileName(project.FilePath));
		string newFile = Path.Combine(newRoot, newFileName);

		try
		{
			await WriteNewFileAsync(oldFile, newFile, document, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			if (folderRenamed)
				TryMoveBack(newRoot, oldRoot);

			throw new ProjectChangeException(ProjectChangeProblem.WriteFailed, newFile, "The project file " + newFileName + " could not be written: " + exception.Message, exception);
		}
		catch (OperationCanceledException)
		{
			if (folderRenamed)
				TryMoveBack(newRoot, oldRoot);

			throw;
		}

		string? leftBehind = fileRenamed && !string.Equals(oldFile, newFile, StringComparison.OrdinalIgnoreCase) && !TryDelete(oldFile) ? oldFile : null;

		return new ProjectRenameResult(project.WithFile(newFile, document), nameChanged, folderRenamed, leftBehind);
	}

	private static string FindNewRoot(string oldRoot, string folderName)
	{
		string parent = Path.GetDirectoryName(oldRoot) ?? string.Empty;
		string newRoot = Path.Combine(parent, folderName);

		// A folder that only differs in case from the old one is the old one: it is renamed, not refused.
		if (!string.Equals(newRoot, oldRoot, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(newRoot) || File.Exists(newRoot)))
			throw new ProjectChangeException(ProjectChangeProblem.FolderExists, newRoot, "A folder with the name " + folderName + " is already in " + parent + ".");

		return newRoot;
	}

	// A move to a name that differs in case only goes through a name in between, which the file system needs; when the second step fails, the folder goes back to its old name.
	private static void MoveFolder(string oldRoot, string newRoot)
	{
		try
		{
			if (string.Equals(oldRoot, newRoot, StringComparison.OrdinalIgnoreCase))
			{
				string temporary = newRoot + "_TEMP" + Guid.NewGuid().ToString("N")[..6];

				Directory.Move(oldRoot, temporary);

				try
				{
					Directory.Move(temporary, newRoot);
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
				{
					TryMoveBack(temporary, oldRoot);

					throw;
				}
			}
			else
			{
				Directory.Move(oldRoot, newRoot);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new ProjectChangeException(ProjectChangeProblem.FolderLocked, oldRoot, "The project folder cannot be renamed (a file in it is in use?): " + exception.Message, exception);
		}
	}

	private async Task WriteNewFileAsync(string oldFile, string newFile, ProjectDocument document, CancellationToken cancellationToken)
	{
		// The file name changes in case only: the file moves through a name in between, then it is replaced.
		if (string.Equals(oldFile, newFile, StringComparison.OrdinalIgnoreCase) && !string.Equals(oldFile, newFile, StringComparison.Ordinal) && File.Exists(oldFile))
		{
			string temporary = oldFile + "." + Guid.NewGuid().ToString("N")[..6] + ".rename";

			File.Move(oldFile, temporary);

			try
			{
				File.Move(temporary, newFile);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// The project file keeps its old name, so that the project can still be found.
				File.Move(temporary, oldFile);

				throw;
			}
		}

		await _writer.WriteAsync(newFile, document, cancellationToken).ConfigureAwait(false);
	}

	// A path that is stored as an absolute path inside the old project folder is relative to the new folder now.
	private static ProjectDocument Rebase(ProjectDocument document, string oldRoot, string newRoot)
	{
		if (string.Equals(oldRoot, newRoot, StringComparison.Ordinal))
			return document;

		string Move(string stored)
		{
			if (!Path.IsPathRooted(stored) || !ConfinedPath.IsTargetOrInside(stored, oldRoot))
				return stored;

			return StoredPath.From(Path.Combine(newRoot, Path.GetRelativePath(oldRoot, stored)), newRoot);
		}

		return document with
		{
			LevelsFolder = Move(document.LevelsFolder),
			ScriptFolder = document.ScriptFolder is { } script ? Move(script) : null,
			PluginsFolder = document.PluginsFolder is { } plugins ? Move(plugins) : null,
			Levels = [.. document.Levels.Select(level => level with { Folder = Move(level.Folder) })]
		};
	}

	private static void TryMoveBack(string newRoot, string oldRoot)
	{
		try
		{
			Directory.Move(newRoot, oldRoot);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder stays where it is; the project file in it still has the old name and works.
		}
	}

	private static bool TryDelete(string file)
	{
		try
		{
			File.Delete(file);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}

/// <summary>
/// What renaming a project did.
/// </summary>
/// <param name="Project">The renamed project: in its new file, and in its new folder when the folder was renamed.</param>
/// <param name="NameChanged">Whether the name of the project changed.</param>
/// <param name="FolderRenamed">Whether the project folder was renamed.</param>
/// <param name="OldFileLeftBehind">The old project file when it could not be removed (it is read-only), or <see langword="null"/>.</param>
public sealed record ProjectRenameResult(Project Project, bool NameChanged, bool FolderRenamed, string? OldFileLeftBehind)
{
	/// <summary>Whether anything was renamed.</summary>
	public bool ChangesMade => NameChanged || FolderRenamed;
}
