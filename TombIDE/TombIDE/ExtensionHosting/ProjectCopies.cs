using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Extensions;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using CoreProjectProblem = TombIDE.Core.Projects.ProjectProblem;
using ProjectLevel = TombIDE.Extensions.ProjectLevel;
using ProjectProblem = TombIDE.Extensions.ProjectProblem;
using RecentProject = TombIDE.Extensions.RecentProject;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Makes the copies of the open projects that extensions get.
/// </summary>
internal static class ProjectCopies
{
	/// <summary>
	/// Finds an open project. It is called on the UI thread.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="id">The id that the extension has.</param>
	/// <returns>The project, or <see langword="null"/> when it is not open any more.</returns>
	public static ProjectSessionViewModel? Find(this ShellViewModel shell, ProjectId id)
		=> shell.Sessions.FirstOrDefault(session => session.Session.Id == id.Value);

	/// <summary>
	/// Copies a project.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The copy.</returns>
	public static GameProject Copy(ProjectSession session)
	{
		Project project = session.Project;

		return new GameProject
		{
			Id = new ProjectId(session.Id),
			FileName = project.FilePath,
			Name = project.Name,
			EngineId = project.Engine.Id,
			Engine = TombLib.Extensions.GameData.EngineCatalog.GetName(LevelFormats.GameOf(project.Engine)),
			Folder = project.Root,
			EngineFolder = project.EngineRoot,
			LevelsFolder = project.LevelsDirectory,
			ScriptFolder = project.ScriptDirectory
		};
	}

	/// <summary>
	/// Copies the levels of a project and looks for their files.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The levels, in the order of the list.</returns>
	public static IReadOnlyList<ProjectLevel> CopyLevels(Project project)
		=> [.. project.ListLevels().Select(Copy)];

	/// <summary>
	/// Copies a level and looks for its file.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The copy.</returns>
	public static ProjectLevel Copy(Core.Projects.ProjectLevel level) => new()
	{
		Name = level.Name,
		Folder = level.Directory,
		FileName = FindFile(level),
		ChosenFile = level.StartupFile,
		IsMissing = !Directory.Exists(level.Directory),
		IsOutside = level.IsExternal
	};

	/// <summary>
	/// Copies the languages of a project, and looks for the files that it starts with and for what is missing.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The copy.</returns>
	public static ProjectDetails CopyDetails(Project project) => new()
	{
		DefaultLanguage = project.Document.DefaultLanguage,
		Languages = [.. project.Document.Languages],
		Launcher = Find(project.FindLauncher),
		MainScript = Find(project.FindMainScript),
		Problem = project.FindProblem() is { } problem ? ToProblem(problem) : null,
		HasOldStructure = project.Structure.IsLegacy
	};

	/// <summary>
	/// Copies what keeps a project from being changed.
	/// </summary>
	/// <param name="refusal">The reason, or <see langword="null"/>.</param>
	/// <returns>The copy.</returns>
	public static ProjectObstacle? Copy(ProjectRefusal? refusal)
		=> refusal is null ? null : new ProjectObstacle(refusal.Kind, refusal.Reason);

	/// <summary>
	/// Copies the state of an engine.
	/// </summary>
	/// <param name="status">The state.</param>
	/// <param name="engine">What the update page says about it.</param>
	/// <param name="work">What the project is in the middle of, or <see langword="null"/>.</param>
	/// <returns>The copy.</returns>
	public static ProjectEngineStatus Copy(EngineUpdateStatus status, SessionEngineStatus engine, string? work)
		=> new(status.State switch
		{
			EngineUpdateState.UpToDate => EngineUpdate.UpToDate,
			EngineUpdateState.Available => EngineUpdate.Available,
			EngineUpdateState.Blocked => EngineUpdate.ByHandOnly,
			EngineUpdateState.NewerThanPackage => EngineUpdate.NewerInstalled,
			EngineUpdateState.NotSupported => EngineUpdate.NotSupported,
			_ => EngineUpdate.Unknown
		})
		{
			EngineName = status.Engine.DisplayName,
			Installed = status.Installed == InstalledVersionReader.Unknown ? null : status.Installed.ToString(),
			Latest = status.Latest?.ToString(),
			ReplacedPaths = status.CanApply ? [.. status.ReplacedPaths] : [],
			Reason = engine.NotUpdatableReason,
			CanReinstall = status.State == EngineUpdateState.UpToDate,
			Obstacles = status.CanApply ? [.. engine.Blockers.Select(blocker => new ProjectObstacle(ToRefusal(blocker.Kind), engine.DescribeBlocker(blocker))), .. WorkObstacles(work)] : [],
			LatestSource = (status.Latest, status.Package?.SourceName) switch
			{
				(not null, BundledPackageSource.SourceName) => EngineSource.Program,
				(not null, InstalledPackageSource.SourceName) => EngineSource.User,
				_ => null
			}
		};

	private static IEnumerable<ProjectObstacle> WorkObstacles(string? work)
		=> work is null ? [] : [new ProjectObstacle(RefusalKind.Busy, work)];

	private static RefusalKind ToRefusal(UpdateBlockerKind kind)
		=> kind is UpdateBlockerKind.GameRunning or UpdateBlockerKind.FileLocked ? RefusalKind.Busy : RefusalKind.NotPossible;

	/// <summary>
	/// Translates what a project needs and does not have.
	/// </summary>
	/// <param name="problem">The problem of the program.</param>
	/// <returns>The problem for an extension.</returns>
	public static ProjectProblem ToProblem(CoreProjectProblem problem) => problem switch
	{
		CoreProjectProblem.ProjectFolderMissing => ProjectProblem.NoProjectFolder,
		CoreProjectProblem.ProjectFolderNamedEngine => ProjectProblem.FolderNamedEngine,
		CoreProjectProblem.ScriptFolderMissing => ProjectProblem.NoScriptFolder,
		CoreProjectProblem.LevelsFolderMissing => ProjectProblem.NoLevelsFolder,
		CoreProjectProblem.EngineExecutableMissing => ProjectProblem.NoEngine,
		CoreProjectProblem.MainScriptMissing => ProjectProblem.NoMainScript,
		CoreProjectProblem.LanguageFileMissing => ProjectProblem.NoLanguageFile,
		_ => throw new ArgumentOutOfRangeException(nameof(problem))
	};

	/// <summary>
	/// Copies a project of the start page.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The copy.</returns>
	public static RecentProject Copy(ListedProject project)
		=> new(project.Entry.ProjectFile, project.Summary?.Name ?? Path.GetFileNameWithoutExtension(project.Entry.ProjectFile))
		{
			EngineId = project.Summary?.EngineId,
			LastOpened = project.Entry.LastOpenedUtc is { } time ? new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Utc)) : null,
			IsMissing = project.IsMissing
		};

	private static string? FindFile(Core.Projects.ProjectLevel level)
		=> Find(() => LevelFiles.ResolveMain(level));

	private static string? Find(Func<string?> find)
	{
		try
		{
			return find();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The folder is gone, or it cannot be read.
			return null;
		}
	}
}
