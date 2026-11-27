using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Changes the list of levels of a project (plan step 3.4b): the order, the removal of a level, and the <c>.prj2</c> file that a level opens. Every change is written to the
/// project file at once and gives the new <see cref="Project"/>.
/// </summary>
public sealed class LevelListService : ILevelList
{
	private readonly IFolderRecycler _recycler;
	private readonly ProjectFileWriter _writer = new();

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="recycler">Moves the folder of a removed level into the recycle bin.</param>
	public LevelListService(IFolderRecycler recycler)
		=> _recycler = recycler;

	/// <inheritdoc/>
	public async Task<Project> MoveAsync(Project project, ProjectLevel level, int newIndex, CancellationToken cancellationToken = default)
	{
		int index = LevelRecords.IndexOf(project, level);
		int target = Math.Clamp(newIndex, 0, project.Document.Levels.Count - 1);

		if (target == index)
			return project;

		var levels = project.Document.Levels.ToList();
		LevelEntry entry = levels[index];

		levels.RemoveAt(index);
		levels.Insert(target, entry);

		return await SaveAsync(project, levels, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public Task<Project> MoveByAsync(Project project, ProjectLevel level, int offset, CancellationToken cancellationToken = default)
		=> MoveAsync(project, level, LevelRecords.IndexOf(project, level) + offset, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelRemovalResult> RemoveAsync(Project project, ProjectLevel level, bool deleteFiles, CancellationToken cancellationToken = default)
	{
		int index = LevelRecords.IndexOf(project, level);

		// The project decides what is external, not the level that the caller holds: the folder that goes into the recycle bin must be below the levels folder.
		if (deleteFiles && project.IsExternal(Path.GetFullPath(level.Directory)))
			throw new LevelOperationException(LevelProblem.ExternalFolder, level.Directory, "The folder of an external level is never deleted; the level can only be removed from the list.");

		bool recycled = false;

		if (deleteFiles && Directory.Exists(level.Directory))
		{
			try
			{
				await Task.Run(() => _recycler.Recycle(level.Directory), cancellationToken).ConfigureAwait(false);

				recycled = true;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				throw new LevelOperationException(LevelProblem.FolderLocked, level.Directory, "The level folder cannot be moved into the recycle bin: " + exception.Message, exception);
			}
		}

		// Once the folder is in the recycle bin the level must leave the list: a cancel does not stop the save then.
		Project changed = await SaveAsync(project, [.. project.Document.Levels.Where((_, position) => position != index)], recycled ? CancellationToken.None : cancellationToken).ConfigureAwait(false);

		return new LevelRemovalResult(changed, recycled);
	}

	/// <inheritdoc/>
	public async Task<LevelFileChange> SetMainFileAsync(Project project, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default)
	{
		int index = LevelRecords.IndexOf(project, level);

		if (fileName is not null && (Path.GetFileName(fileName) != fileName || !File.Exists(Path.Combine(level.Directory, fileName)) || !string.Equals(Path.GetExtension(fileName), Prj2Files.Extension, StringComparison.OrdinalIgnoreCase)))
			throw new LevelOperationException(LevelProblem.FileNotInLevel, fileName, "The file " + fileName + " is not a .prj2 file in the folder of the level.");

		LevelEntry changedEntry = project.Document.Levels[index] with { StartupFile = fileName };
		Project changed = await SaveAsync(project, [.. project.Document.Levels.Select((entry, position) => position == index ? changedEntry : entry)], cancellationToken).ConfigureAwait(false);

		try
		{
			LevelRecords.WriteLevelFile(level.Directory, changedEntry.Name, fileName);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The project file has the choice; the level file only helps the releases that read it.
		}

		return new LevelFileChange(changed, LevelRecords.ToLevel(changed, changedEntry));
	}

	private async Task<Project> SaveAsync(Project project, IReadOnlyList<LevelEntry> levels, CancellationToken cancellationToken)
	{
		ProjectDocument document = project.Document with { Levels = levels };

		await _writer.WriteAsync(project.FilePath, document, cancellationToken).ConfigureAwait(false);

		return project.WithDocument(document);
	}
}

/// <summary>
/// What the removal of a level did.
/// </summary>
/// <param name="Project">The project without the level.</param>
/// <param name="FolderRecycled">Whether the folder of the level was moved into the recycle bin.</param>
public sealed record LevelRemovalResult(Project Project, bool FolderRecycled);

/// <summary>
/// What the choice of the <c>.prj2</c> file of a level did.
/// </summary>
/// <param name="Project">The project with the choice.</param>
/// <param name="Level">The level, with the file that it opens.</param>
public sealed record LevelFileChange(Project Project, ProjectLevel Level);
