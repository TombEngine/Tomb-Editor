using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Renames a level (plan step 3.4b): its name in the project and in its level file, and its folder when the user wants it and the level is inside the levels folder. The scripts are
/// not touched: when the user asked for the entries to be renamed, the result says so and carries the old and the new name for the Scripting Studio, which renames them. The
/// <c>.prj2</c> files and the compiled level keep their names (open question 4 of the plan).
/// </summary>
public sealed class LevelRenamer : ILevelRenamer
{
	private readonly IProjectDocumentWriter _documents;

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	public LevelRenamer()
		: this(new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public LevelRenamer(IProjectDocumentWriter documents)
		=> _documents = documents;

	/// <inheritdoc/>
	public async Task<LevelRenameResult> RenameAsync(Project project, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default)
	{
		string newName = LevelNames.ValidateName(request.NewName)
			?? throw new LevelOperationException(LevelProblem.InvalidName, request.NewName, "You must enter a valid name for the level.");

		int index = LevelRecords.IndexOf(project, level);
		string oldName = level.Name;
		bool nameChanged = newName != oldName;
		string parent = Path.GetDirectoryName(level.Directory) ?? string.Empty;
		string newFolder = Path.Combine(parent, newName);
		bool folderChanged = request.RenameFolder && Path.GetFileName(level.Directory) != newName;

		if (folderChanged && project.IsExternal(Path.GetFullPath(level.Directory)))
			throw new LevelOperationException(LevelProblem.ExternalFolder, level.Directory, "The folder of an external level cannot be renamed.");

		// A folder that only differs in case from the old one is the old one: it is renamed, not refused.
		if (folderChanged && !string.Equals(newFolder, level.Directory, StringComparison.OrdinalIgnoreCase) && (Directory.Exists(newFolder) || File.Exists(newFolder)))
			throw new LevelOperationException(LevelProblem.FolderExists, newFolder, "A folder with the name " + newName + " is already in " + parent + ".");

		if (nameChanged && project.Document.Levels.Where((_, other) => other != index).Any(other => string.Equals(other.Name, newName, StringComparison.OrdinalIgnoreCase)))
			throw new LevelOperationException(LevelProblem.NameInUse, newName, "The project has a level called " + newName + " already.");

		if (!nameChanged && !folderChanged)
			return new LevelRenameResult(project, level, ChangesMade: false, ScriptRenameNeeded: false, oldName, newName);

		cancellationToken.ThrowIfCancellationRequested();

		if (folderChanged)
			MoveFolder(level.Directory, newFolder);

		string folder = folderChanged ? newFolder : level.Directory;

		try
		{
			LevelEntry entry = project.Document.Levels[index];
			LevelEntry renamed = entry with { Name = newName, Folder = folderChanged ? StoredPath.From(newFolder, project.Root) : entry.Folder };

			// The list is changed as the file holds it when this rename has its turn: the entry is found by its folder, and a name that was taken meanwhile refuses the change.
			ProjectDocument document = await _documents.UpdateAsync(
				project,
				current =>
				{
					int position = LevelRecords.IndexOfFolder(current, project.Root, Path.GetFullPath(level.Directory));

					if (position < 0)
						throw new LevelOperationException(LevelProblem.NotListed, level.Directory, "The project does not list the level in " + level.Directory + ".");

					if (nameChanged && current.Levels.Where((_, other) => other != position).Any(other => string.Equals(other.Name, newName, StringComparison.OrdinalIgnoreCase)))
						throw new LevelOperationException(LevelProblem.NameInUse, newName, "The project has a level called " + newName + " already.");

					return current with { Levels = [.. current.Levels.Select((existing, other) => other == position ? existing with { Name = renamed.Name, Folder = renamed.Folder } : existing)] };
				},
				cancellationToken).ConfigureAwait(false);

			int written = LevelRecords.IndexOfFolder(document, project.Root, folder);
			LevelEntry result = written >= 0 ? document.Levels[written] : renamed;

			// The level file in the folder names the level too (the older releases read it, and the scan of the levels folder does).
			TryWriteLevelFile(folder, newName, result.StartupFile);

			Project changed = project.WithDocument(document);

			return new LevelRenameResult(changed, LevelRecords.ToLevel(changed, result), ChangesMade: true, ScriptRenameNeeded: nameChanged && request.RenameScriptEntries, oldName, newName);
		}
		catch (Exception exception)
		{
			if (folderChanged)
				TryMoveBack(newFolder, level.Directory);

			if (exception is OperationCanceledException or LevelOperationException)
				throw;

			throw new LevelOperationException(LevelProblem.Failed, folder, "The level could not be renamed: " + exception.Message, exception);
		}
	}

	// A move to a name that differs in case only goes through a name in between, which the file system needs; when the second step fails, the folder goes back to its old name.
	private static void MoveFolder(string oldFolder, string newFolder)
	{
		try
		{
			if (string.Equals(oldFolder, newFolder, StringComparison.OrdinalIgnoreCase))
			{
				string temporary = newFolder + "_TEMP" + Guid.NewGuid().ToString("N")[..6];

				Directory.Move(oldFolder, temporary);

				try
				{
					Directory.Move(temporary, newFolder);
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
				{
					TryMoveBack(temporary, oldFolder);

					throw;
				}
			}
			else
			{
				Directory.Move(oldFolder, newFolder);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new LevelOperationException(LevelProblem.FolderLocked, oldFolder, "The level folder cannot be renamed (a file in it is in use?): " + exception.Message, exception);
		}
	}

	private static void TryMoveBack(string newFolder, string oldFolder)
	{
		try
		{
			Directory.Move(newFolder, oldFolder);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder stays where it is; the next scan of the levels folder finds it.
		}
	}

	private static void TryWriteLevelFile(string folder, string name, string? startupFile)
	{
		try
		{
			LevelRecords.WriteLevelFile(folder, name, startupFile);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The project file has the new name; the level file only helps the releases that read it.
		}
	}
}

/// <summary>
/// What the user chose for the rename of a level.
/// </summary>
/// <param name="NewName">The new name, as the user typed it. Characters that a path or a script cannot have are removed.</param>
/// <param name="RenameFolder">Whether the folder of the level is renamed after the name.</param>
/// <param name="RenameScriptEntries">Whether the entries of the scripts are renamed too: the result then says that the studio has to do it.</param>
public sealed record LevelRenameRequest(string NewName, bool RenameFolder, bool RenameScriptEntries);

/// <summary>
/// What a rename of a level did.
/// </summary>
/// <param name="Project">The project with the renamed level.</param>
/// <param name="Level">The renamed level.</param>
/// <param name="ChangesMade">Whether anything was renamed.</param>
/// <param name="ScriptRenameNeeded">Whether the Scripting Studio has to rename the entries of the level in the scripts (the user asked for it and the name changed).</param>
/// <param name="OldName">The old name of the level, for the entries.</param>
/// <param name="NewName">The new name of the level.</param>
public sealed record LevelRenameResult(Project Project, ProjectLevel Level, bool ChangesMade, bool ScriptRenameNeeded, string OldName, string NewName);
