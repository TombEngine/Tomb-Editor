using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Changes the list of levels of a project: the order, the removal of a level, and the <c>.prj2</c> file that a level opens. Every change is written to the
/// project file at once and gives the new <see cref="Project"/>.
/// </summary>
public sealed class LevelListService : ILevelList
{
	private readonly IFolderRecycler _recycler;
	private readonly IProjectDocumentWriter _documents;

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	/// <param name="recycler">Moves the folder of a removed level into the recycle bin.</param>
	public LevelListService(IFolderRecycler recycler)
		: this(recycler, new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="recycler">Moves the folder of a removed level into the recycle bin.</param>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public LevelListService(IFolderRecycler recycler, IProjectDocumentWriter documents)
	{
		_recycler = recycler;
		_documents = documents;
	}

	/// <inheritdoc/>
	public Task<Project> MoveAsync(Project project, ProjectLevel level, int newIndex, CancellationToken cancellationToken = default)
		=> MoveAsync(() => project, level, newIndex, cancellationToken);

	/// <inheritdoc/>
	public async Task<Project> MoveAsync(Func<Project> currentProject, ProjectLevel level, int newIndex, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		int index = LevelRecords.IndexOf(project, level);
		int target = Math.Clamp(newIndex, 0, project.Document.Levels.Count - 1);

		if (target == index)
			return project;

		// The list is changed as the file holds it when this move has its turn: the entry is found by its folder, not by the position that the project had.
		return await SaveAsync(
			currentProject,
			current =>
			{
				int from = RequireIndex(current, project, level);
				List<LevelEntry> levels = [.. current.Levels];
				LevelEntry entry = levels[from];

				levels.RemoveAt(from);
				levels.Insert(Math.Clamp(target, 0, levels.Count), entry);

				return current with { Levels = levels };
			},
			cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public Task<Project> MoveByAsync(Project project, ProjectLevel level, int offset, CancellationToken cancellationToken = default)
		=> MoveAsync(project, level, LevelRecords.IndexOf(project, level) + offset, cancellationToken);

	/// <inheritdoc/>
	public Task<Project> MoveByAsync(Func<Project> currentProject, ProjectLevel level, int offset, CancellationToken cancellationToken = default)
		=> MoveAsync(currentProject, level, LevelRecords.IndexOf(currentProject(), level) + offset, cancellationToken);

	/// <inheritdoc/>
	public Task<LevelRemovalResult> RemoveAsync(Project project, ProjectLevel level, bool deleteFiles, CancellationToken cancellationToken = default)
		=> RemoveAsync(() => project, level, deleteFiles, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelRemovalResult> RemoveAsync(Func<Project> currentProject, ProjectLevel level, bool deleteFiles, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		int index = LevelRecords.IndexOf(project, level);

		// The project decides what is external, not the level that the caller holds: the folder that goes into the recycle bin must be below the levels folder.
		if (deleteFiles && project.IsExternal(Path.GetFullPath(level.Directory)))
			throw new LevelOperationException(LevelProblem.ExternalFolder, level.Directory, "The folder of an external level is never deleted; the level can only be removed from the list.");

		switch (deleteFiles ? LevelRemovalPlan.For(project, level) : null)
		{
			case { Folder: LevelFolderFate.Shared, OtherLevel: { } other }:
				throw new LevelOperationException(LevelProblem.FolderShared, other, "The level " + other + " is in the folder " + level.Directory + " too, so the folder is not deleted.");

			case { Folder: LevelFolderFate.Link }:
				throw new LevelOperationException(LevelProblem.FolderIsLink, level.Directory, "The folder " + level.Directory + " is a link or is in one, so it is not deleted.");
		}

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
		Project changed = await SaveAsync(
			currentProject,
			current =>
			{
				// A level that got another name while its folder went away has lost its files too.
				int position = recycled && LevelRecords.IndexOfFolder(current, project.Root, Path.GetFullPath(level.Directory), level.Name) < 0
					? RequireIndex(current, project, level, name: null)
					: RequireIndex(current, project, level, level.Name);

				return current with { Levels = [.. current.Levels.Where((_, other) => other != position)] };
			},
			recycled ? CancellationToken.None : cancellationToken).ConfigureAwait(false);

		return new LevelRemovalResult(changed, recycled);
	}

	/// <inheritdoc/>
	public Task<LevelFileChange> SetMainFileAsync(Project project, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default)
		=> SetMainFileAsync(() => project, level, fileName, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelFileChange> SetMainFileAsync(Func<Project> currentProject, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default)
	{
		Project project = currentProject();
		int index = LevelRecords.IndexOf(project, level);

		if (fileName is not null && (Path.GetFileName(fileName) != fileName || !File.Exists(Path.Combine(level.Directory, fileName)) || !string.Equals(Path.GetExtension(fileName), Prj2Files.Extension, StringComparison.OrdinalIgnoreCase)))
			throw new LevelOperationException(LevelProblem.FileNotInLevel, fileName, "The file " + fileName + " is not a .prj2 file in the folder of the level.");

		LevelEntry changedEntry = project.Document.Levels[index] with { StartupFile = fileName };
		Project changed = await SaveAsync(
			currentProject,
			current =>
			{
				int position = RequireIndex(current, project, level);

				return current with { Levels = [.. current.Levels.Select((entry, other) => other == position ? entry with { StartupFile = fileName } : entry)] };
			},
			cancellationToken).ConfigureAwait(false);

		return new LevelFileChange(changed, LevelRecords.ToLevel(changed, changedEntry));
	}

	private async Task<Project> SaveAsync(Func<Project> currentProject, Func<ProjectDocument, ProjectDocument> change, CancellationToken cancellationToken)
	{
		ProjectDocument document = await _documents.UpdateAsync(currentProject, change, cancellationToken).ConfigureAwait(false);

		return currentProject().WithDocument(document);
	}

	private static int RequireIndex(ProjectDocument document, Project project, ProjectLevel level)
		=> RequireIndex(document, project, level, level.Name);

	private static int RequireIndex(ProjectDocument document, Project project, ProjectLevel level, string? name)
	{
		int index = LevelRecords.IndexOfFolder(document, project.Root, Path.GetFullPath(level.Directory), name);

		return index >= 0 ? index : throw new LevelOperationException(LevelProblem.NotListed, level.Directory, "The project does not list the level in " + level.Directory + ".");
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
