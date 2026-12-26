using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.Projects;

/// <summary>
/// Changes the script, levels or plugins folder of a project. Nothing needs a restart: a change is planned first (what is wrong, and which
/// levels leave the list), the user confirms it once, and applying it writes the project file and gives the new <see cref="Project"/>, which the session binds its watchers and
/// panels to.
/// </summary>
public sealed class ProjectFolderService
{
	private readonly IProjectDocumentWriter _documents;

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	public ProjectFolderService()
		: this(new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public ProjectFolderService(IProjectDocumentWriter documents)
		=> _documents = documents;

	/// <summary>
	/// Plans a change of a folder of a project to a folder that exists, by the rules of that folder.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="kind">Which folder changes.</param>
	/// <param name="newFolder">The new folder.</param>
	/// <returns>The change.</returns>
	/// <exception cref="ProjectChangeException">The project cannot have the folder; <see cref="ProjectChangeException.Problem"/> says why.</exception>
	public ProjectFolderChange Plan(Project project, ProjectFolderKind kind, string newFolder)
		=> kind switch
		{
			ProjectFolderKind.Script => PlanScriptFolder(project, newFolder),
			ProjectFolderKind.Levels => PlanLevelsFolder(project, newFolder),
			ProjectFolderKind.Plugins => PlanPluginsFolder(project, newFolder),
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a folder of a project.")
		};

	/// <summary>
	/// Plans a change of the script folder of an engine whose script folder the user chooses. The new folder has to have the main script of the engine and the file of the default
	/// language of the project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="newFolder">The new script folder.</param>
	/// <returns>The change.</returns>
	/// <exception cref="ProjectChangeException">The engine has a fixed script folder, the folder is not there or lacks a file, or it is the folder that the project has.</exception>
	public ProjectFolderChange PlanScriptFolder(Project project, string newFolder)
	{
		if (!project.Engine.Script.AllowsCustomFolder)
			throw new ProjectChangeException(ProjectChangeProblem.ScriptFolderNotChangeable, null, "The script folder of " + project.Engine.DisplayName + " is fixed.");

		string folder = RequireExisting(newFolder);
		string oldFolder = project.ScriptDirectory;

		RequireDifferent(oldFolder, folder);

		Project candidate = project.WithDocument(project.Document with { ScriptFolder = StoredPath.From(folder, project.Root) });

		// The rules of the engine for the main script and the language file are the ones that a project is opened with.
		if (candidate.FindMainScript() is null)
			throw new ProjectChangeException(ProjectChangeProblem.MainScriptMissing, folder, "The folder " + folder + " has no main script (" + project.Engine.Script.MainScript.Pattern + ").");

		if (candidate.FindDefaultLanguageFile() is null)
			throw new ProjectChangeException(ProjectChangeProblem.LanguageFileMissing, project.Document.DefaultLanguage, "The folder " + folder + " has no file for the language " + project.Document.DefaultLanguage + ".");

		return new ProjectFolderChange(ProjectFolderKind.Script, oldFolder, folder, candidate.Document, []);
	}

	/// <summary>
	/// Plans a change of the levels folder. The levels that the project lists inside the old levels folder leave the list (the folder that they were found in is no longer the levels
	/// folder, and the start-up scan finds the levels of the new folder); levels outside of it, and levels that are inside the new folder too, stay.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="newFolder">The new levels folder.</param>
	/// <param name="createIfMissing">Whether a folder that is not there is created when the change is applied, instead of refused.</param>
	/// <returns>The change, with the levels that leave the list.</returns>
	/// <exception cref="ProjectChangeException">The folder is not there, it is the folder that the project has, or it holds the project folder.</exception>
	public ProjectFolderChange PlanLevelsFolder(Project project, string newFolder, bool createIfMissing = false)
	{
		string folder = createIfMissing ? FolderPaths.Normalize(newFolder) : RequireExisting(newFolder);
		string oldFolder = project.LevelsDirectory;

		RequireDifferent(oldFolder, folder);

		if (Project.LevelsFolderHoldsProject(folder, project.Root))
			throw new ProjectChangeException(ProjectChangeProblem.LevelsFolderHoldsProject, folder, "The levels folder " + folder + " holds the project folder; it must be the project folder or a folder inside it or beside it.");

		LevelEntry[] dropped =
		[
			.. project.Document.Levels.Where(level =>
			{
				string levelFolder = StoredPath.Resolve(level.Folder, project.Root);

				return FolderPaths.IsSameOrInside(levelFolder, oldFolder) && !FolderPaths.IsSameOrInside(levelFolder, folder);
			})
		];

		ProjectDocument document = project.Document with
		{
			LevelsFolder = StoredPath.From(folder, project.Root),
			Levels = [.. project.Document.Levels.Except(dropped)]
		};

		return new ProjectFolderChange(ProjectFolderKind.Levels, oldFolder, folder, document, dropped) { CreatesFolder = createIfMissing && !Directory.Exists(folder) };
	}

	/// <summary>
	/// Plans a change of the plugins folder of an engine with plugins.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="newFolder">The new plugins folder.</param>
	/// <param name="createIfMissing">Whether a folder that is not there is created when the change is applied, instead of refused.</param>
	/// <returns>The change.</returns>
	/// <exception cref="ProjectChangeException">The engine has no plugins, the folder is not there, or it is the folder that the project has.</exception>
	public ProjectFolderChange PlanPluginsFolder(Project project, string newFolder, bool createIfMissing = false)
	{
		if (project.PluginsDirectory is not { } oldFolder || project.Engine.Features.PluginsFolder is not { } defaultName)
			throw new ProjectChangeException(ProjectChangeProblem.PluginsNotSupported, null, project.Engine.DisplayName + " has no plugins.");

		string folder = createIfMissing ? FolderPaths.Normalize(newFolder) : RequireExisting(newFolder);

		RequireDifferent(oldFolder, folder);

		string stored = StoredPath.From(folder, project.Root);
		string? plugins = string.Equals(StoredPath.Resolve(defaultName, project.Root), folder, StringComparison.OrdinalIgnoreCase) ? null : stored;

		return new ProjectFolderChange(ProjectFolderKind.Plugins, oldFolder, folder, project.Document with { PluginsFolder = plugins }, []) { CreatesFolder = createIfMissing && !Directory.Exists(folder) };
	}

	/// <summary>
	/// Applies a change that was planned: the folder is created when the change says so, and the project file is written.
	/// </summary>
	/// <param name="project">The project that the change was planned for.</param>
	/// <param name="change">The change.</param>
	/// <param name="cancellationToken">A token that cancels the write before the file is replaced.</param>
	/// <returns>The project with the new folder.</returns>
	public async Task<Project> ApplyAsync(Project project, ProjectFolderChange change, CancellationToken cancellationToken = default)
	{
		if (change.CreatesFolder)
			_ = Directory.CreateDirectory(change.NewFolder);

		// Only what the change is about is written to the file as it is when this change has its turn: the folder, and for the levels folder the levels that leave the list.
		ProjectDocument document = await _documents.UpdateAsync(project, current => Apply(current, change), cancellationToken).ConfigureAwait(false);

		return project.WithDocument(document);
	}

	private static ProjectDocument Apply(ProjectDocument current, ProjectFolderChange change)
		=> change.Kind switch
		{
			ProjectFolderKind.Script => current with { ScriptFolder = change.NewDocument.ScriptFolder },
			ProjectFolderKind.Plugins => current with { PluginsFolder = change.NewDocument.PluginsFolder },
			_ => current with { LevelsFolder = change.NewDocument.LevelsFolder, Levels = [.. current.Levels.Where(level => !change.DroppedLevels.Contains(level))] }
		};

	private static string RequireExisting(string folder)
	{
		string full = FolderPaths.Normalize(folder);

		if (!Directory.Exists(full))
			throw new ProjectChangeException(ProjectChangeProblem.FolderMissing, full, "The folder " + full + " is not there.");

		return full;
	}

	private static void RequireDifferent(string oldFolder, string newFolder)
	{
		if (FolderPaths.IsSame(oldFolder, newFolder))
			throw new ProjectChangeException(ProjectChangeProblem.NothingToChange, newFolder, "The project has this folder already.");
	}
}

/// <summary>
/// Which folder of a project a change is about.
/// </summary>
public enum ProjectFolderKind
{
	/// <summary>The script folder.</summary>
	Script,

	/// <summary>The levels folder.</summary>
	Levels,

	/// <summary>The plugins folder.</summary>
	Plugins
}

/// <summary>
/// A change of a folder of a project that was planned and not yet applied: what the user confirms.
/// </summary>
/// <param name="Kind">Which folder changes.</param>
/// <param name="OldFolder">The folder that the project has.</param>
/// <param name="NewFolder">The folder that it gets.</param>
/// <param name="NewDocument">The document that is written when the change is applied.</param>
/// <param name="DroppedLevels">The levels that leave the list of the project.</param>
public sealed record ProjectFolderChange(ProjectFolderKind Kind, string OldFolder, string NewFolder, ProjectDocument NewDocument, IReadOnlyList<LevelEntry> DroppedLevels)
{
	/// <summary>Whether applying the change creates the new folder, which is not there yet.</summary>
	public bool CreatesFolder { get; init; }
}
