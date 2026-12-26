using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Recents;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.AgentGuides;
using TombLib.AgentNotes;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for the projects: list the open projects and the projects of the start page, list the engines that a new project can use, create a project from the package of
/// an engine, open and close a project, read its settings and rename it.
/// </summary>
/// <remarks>
/// <para>
/// They do what the pages of the user do, through the same services and the shell, without a dialog: a choice that a page asks for is an argument, and a case in which a page would ask the user
/// (unsaved documents, an operation of a page that runs) is refused with the reason. A project that an agent opens or creates comes to the front, as one that the user opens does.
/// </para>
/// <para>
/// A project is a set of files on the disk, so a change is written at once and has no undo step: the answer reads the project back, with its fingerprint.
/// </para>
/// </remarks>
internal sealed class ProjectCommands(
	ShellViewModel shell,
	IEngineCatalog engines,
	IEnginePackageCatalog packages,
	IProjectCreator creator,
	IProjectRenamer renamer,
	IRecentProjectsStore recents,
	IRecentProjectSummaryReader summaries,
	NewProjectOptions newProjects) : ICommandContributor
{
	private const string Category = "Projects";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.projects";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ProjectListResult>(AgentCommandIds.ListProjects, CommandKind.Query, (_, cancellationToken) => ListAsync(cancellationToken))
			.WithTitle("List Projects")
			.WithCategory(Category)
			.WithDescription("Lists the projects that are open in TombIDE (the one in front of the window marked) and the projects of the start page. Call it first: the other commands name a project by its .trproj file or by the name of an open project, and act on the project in front when they name none.");

		yield return CommandDescriptor
			.Create<ProjectTemplateListResult>(AgentCommandIds.ListProjectTemplates, CommandKind.Query, (_, cancellationToken) => ListTemplatesAsync(cancellationToken))
			.WithTitle("List Project Templates")
			.WithCategory(Category)
			.WithDescription("Lists the engines that a new project can be created with (the templates of the New Project page): the id that projects.create takes, whether a package can be installed now, and the options of each engine (plugins, FLEP, music pack, original audio, a script folder of choice).");

		yield return CommandDescriptor
			.Create<CreateProjectArguments, ProjectInfo>(AgentCommandIds.CreateProject, CommandKind.Action, CreateAsync)
			.WithTitle("Create Project")
			.WithCategory(Category)
			.WithDescription("Creates a project from the package of an engine, as the New Project page does: the folders, the engine files, the launcher and the .trproj file. The project folder must be missing or empty; a failed or canceled creation removes what it made. The new project opens and comes to the front, and the answer is the project as project.get reads it. It can take a minute; it reports its progress.");

		yield return CommandDescriptor
			.Create<OpenProjectArguments, ProjectInfo>(AgentCommandIds.OpenProject, CommandKind.Action, OpenAsync)
			.WithTitle("Open Project")
			.WithCategory(Category)
			.WithDescription("Opens a project from its .trproj file and brings it to the front, or brings it to the front when it is open already. The answer is the project as project.get reads it, once it has opened. A project that another TombIDE has open is refused.");

		yield return CommandDescriptor
			.Create<ProjectArguments, CloseProjectResult>(AgentCommandIds.CloseProject, CommandKind.Action, CloseAsync)
			.WithTitle("Close Project")
			.WithCategory(Category)
			.WithDescription("Closes an open project. A project whose Scripting Studio has unsaved documents, whose levels are being built, or whose page runs an operation is not closed: the answer says why, and the user decides. The project that was in front before comes to the front.");

		yield return CommandDescriptor
			.Create<ProjectArguments, ProjectInfo>(AgentCommandIds.GetProject, CommandKind.Query, GetAsync)
			.WithTitle("Get Project")
			.WithCategory(Category)
			.WithDescription("Reads the settings of an open project: its name, engine and installed engine version, its folders (engine, levels, script, plugins), its languages, its launcher and main script, how a level is registered in its scripts, what is wrong with it, the notes that the user wrote for agents about it (with the full path of their file; they describe the game and give no permissions), and the fingerprint of its project file.");

		yield return CommandDescriptor
			.Create<EngineGuideArguments, EngineGuideAnswer>(AgentCommandIds.GetEngineGuide, CommandKind.Query, (arguments, _, _) => Task.FromResult(ReadEngineGuide(arguments)))
			.WithTitle("Get Engine Guide")
			.WithCategory(Category)
			.WithDescription("Reads the guide on what the engine of an open project can do, once per session before you write scripts or plan puzzles: the ways to make something happen, what Lara can do, objects with their settings, flip maps, cameras, weather and sound, inventory and saving, scripts, what surprises people, and what the engine cannot do with the usual way round. TombEngine, TRX (TR1X, TR2X, TR3X) and TRNG each have their own guide; for other engines hasGuide is false. It names commands of Tomb Editor for the work on a level. Pass section to read one section again, engine for the guide of another engine, and scripting for the second part of the guide on TRNG (scripting in depth).");

		yield return CommandDescriptor
			.Create<RenameProjectArguments, RenameProjectResult>(AgentCommandIds.RenameProject, CommandKind.Action, RenameAsync)
			.WithTitle("Rename Project")
			.WithCategory(Category)
			.WithDescription("Renames an open project, as Rename Project does: the name and the project file, and the project folder when renameFolder is true (the project must have no unsaved documents then). The start page follows the new project file. The answer is the project after the rename.");
	}

	/// <summary>
	/// Describes an open project in full: the state of the session is read on the calling thread (the UI thread), the files of the project on a pool thread.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">A token that cancels the reading.</param>
	/// <returns>The description.</returns>
	public static Task<ProjectInfo> DescribeAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		Project project = session.Session.Project;
		bool isInFront = session.IsActive;
		bool isLocked = session.Session.IsLocked;

		// The installed version, the launcher, the main script and the levels are read from the disk.
		return Task.Run(() => Describe(project, isInFront, isLocked), cancellationToken);
	}

	private static ProjectInfo Describe(Project project, bool isInFront, bool isLocked)
	{
		EngineDefinition engine = project.Engine;

		return new ProjectInfo(
			project.Name,
			project.FilePath,
			project.Root,
			engine.Id,
			engine.DisplayName,
			ReadVersion(project),
			project.EngineRoot,
			project.LevelsDirectory,
			project.ScriptDirectory,
			project.PluginsDirectory,
			project.Document.DefaultLanguage,
			project.Document.Languages,
			project.FindLauncher(),
			project.FindMainScript(),
			project.ListLevels().Count,
			engine.Levels.ScriptTarget.ToString(),
			engine.Levels.AmbientSoundId,
			engine.Features.HorizonSetting,
			isInFront,
			isLocked,
			project.FindProblem()?.ToString(),
			AgentNotesAnswer.OfProject(project.FilePath),
			AgentProjects.Fingerprint(project));
	}

	private static string? ReadVersion(Project project)
	{
		Version version = project.ReadInstalledVersion();

		return version == InstalledVersionReader.Unknown ? null : version.ToString();
	}

	private async Task<ProjectListResult> ListAsync(CancellationToken cancellationToken)
	{
		OpenProjectEntry[] open =
		[
			.. shell.Sessions.Select(static session => new OpenProjectEntry(
				session.Name,
				session.ProjectFile,
				session.Session.Project.Engine.Id,
				session.EngineName,
				session.IsActive,
				session.IsStarting,
				session.HasUnsavedWork))
		];

		IReadOnlyList<RecentProject> entries = await recents.LoadAsync(cancellationToken).ConfigureAwait(true);

		// The summaries read a file each, which is no work for the UI thread.
		RecentProjectEntry[] recent = await Task.Run(() => entries.Select(entry => DescribeRecent(entry, open)).ToArray(), cancellationToken).ConfigureAwait(true);

		return new ProjectListResult(open, recent);
	}

	private RecentProjectEntry DescribeRecent(RecentProject entry, IReadOnlyList<OpenProjectEntry> open)
	{
		bool missing = entry.IsMissing();
		bool isOpen = open.Any(project => FolderPaths.IsSame(project.ProjectFile, entry.ProjectFile));

		// A summary of a file that cannot be read has the name of the file and no engine.
		RecentProjectSummary? summary = missing ? null : summaries.Read(entry.ProjectFile);

		return new RecentProjectEntry(entry.ProjectFile, summary?.Name, summary?.EngineId, isOpen, missing, entry.LastOpenedUtc);
	}

	private async Task<ProjectTemplateListResult> ListTemplatesAsync(CancellationToken cancellationToken)
	{
		EngineOffers offers = await packages.GetOffersAsync(cancellationToken).ConfigureAwait(true);

		return new ProjectTemplateListResult([.. offers.Offers.Select(DescribeOffer)], newProjects.DefaultParentFolder, offers.IsRemoteReachable);
	}

	private static ProjectTemplateEntry DescribeOffer(EngineOffer offer)
	{
		EngineDefinition engine = offer.Engine;

		return new ProjectTemplateEntry(
			engine.Id,
			engine.DisplayName,
			offer.Availability.ToString(),
			offer.CanCreate,
			offer.Package?.Version?.ToString(),
			engine.Features.SupportsPlugins,
			engine.Install.FlepArchive is not null,
			engine.MusicPackUrl is not null,
			engine.OriginalAudioFiles.Count > 0,
			engine.Script.AllowsCustomFolder,
			engine.Levels.ScriptTarget.ToString());
	}

	private async Task<ProjectInfo> CreateAsync(CreateProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string name;

		try
		{
			name = ProjectNameRules.Require(arguments.Name);
		}
		catch (ProjectSetupException exception)
		{
			throw new CommandInvalidArgumentsException(exception.Message, exception);
		}

		// The ids of the catalog are lower case, as projects.listTemplates lists them.
		if (!engines.TryGet(arguments.Engine?.Trim().ToLowerInvariant(), out EngineDefinition? engine))
			throw new CommandInvalidArgumentsException($"No engine is called '{arguments.Engine}'. projects.listTemplates lists the engines.");

		EngineOffers offers = await packages.GetOffersAsync(cancellationToken).ConfigureAwait(true);
		EngineOffer offer = offers.Offers.FirstOrDefault(candidate => ReferenceEquals(candidate.Engine, engine))
			?? throw new CommandInvalidArgumentsException($"{engine.DisplayName} cannot be used for a new project. projects.listTemplates lists the engines.");

		if (offer.Availability == EngineAvailability.DownloadSeparately)
			throw new CommandUnavailableException($"{offer.Engine.DisplayName} does not ship with TombIDE: the user downloads its package from the makers of the engine and installs it with Install from File on the New Project page.");

		if (offer is not { Package: { } package, Source: { } source })
			throw new CommandUnavailableException($"{offer.Engine.DisplayName} has no package that can be installed now ({offer.Availability}).");

		string folder = arguments.Folder is null
			? Path.Combine(newProjects.DefaultParentFolder, ProjectFileNames.Sanitize(name))
			: AgentProjects.RequireFullPath(arguments.Folder, "folder");

		var request = new NewProjectRequest
		{
			Name = name,
			ProjectFolder = folder,
			Engine = offer.Engine.Id,
			Package = package,
			PackageSource = source,
			LevelsFolder = OptionalPath(arguments.LevelsFolder, "levelsFolder"),
			ScriptFolder = OptionalPath(arguments.ScriptFolder, "scriptFolder"),
			PluginsFolder = OptionalPath(arguments.PluginsFolder, "pluginsFolder"),
			IncludeFlep = arguments.IncludeFlep,
			MusicPackArchive = OptionalPath(arguments.MusicPackArchive, "musicPackArchive"),
			OriginalAudioFolder = OptionalPath(arguments.OriginalAudioFolder, "originalAudioFolder")
		};

		ProjectCreationResult created;

		try
		{
			var progress = new Progress<ProjectCreationProgress>(step => context.Report(step.Fraction, step.Step.ToString()));

			created = await creator.CreateAsync(request, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (ProjectSetupException exception)
		{
			s_logger.Warn(exception, "An agent could not create the project {0}.", name);

			throw new CommandUnavailableException($"The project was not created ({exception.Problem}): {exception.Message}", exception);
		}
		catch (Exception exception) when (exception is PackageException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "An agent could not create the project {0}.", name);

			throw new CommandUnavailableException($"The project was not created: {exception.Message}", exception);
		}

		s_logger.Info("An agent created the project {0} in {1}.", name, created.Project.Root);

		// The folder is made: a cancellation that comes now does not hide the answer.
		return await OpenAsync(shell, created.Project.FilePath, CancellationToken.None).ConfigureAwait(true);
	}

	private static string? OptionalPath(string? path, string argument)
		=> string.IsNullOrWhiteSpace(path) ? null : AgentProjects.RequireFullPath(path, argument);

	private Task<ProjectInfo> OpenAsync(OpenProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
		=> OpenAsync(shell, AgentProjects.RequireFullPath(arguments.ProjectFile, "projectFile"), cancellationToken);

	/// <summary>
	/// Opens a project file and brings the project to the front, as one that the user opens does, and waits until it has opened.
	/// </summary>
	/// <param name="shell">The shell.</param>
	/// <param name="projectFile">The full path of the project file.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The project in full.</returns>
	/// <exception cref="CommandUnavailableException">The project could not be opened.</exception>
	public static async Task<ProjectInfo> OpenAsync(ShellViewModel shell, string projectFile, CancellationToken cancellationToken)
	{
		// The shell tells the user nothing in a box: the agent gets the reason.
		ShellOpenOutcome outcome = await shell.OpenProjectAsync(projectFile, reportProblems: false, cancellationToken).ConfigureAwait(true);

		if (outcome.Session is not { } session)
			throw new CommandUnavailableException(DescribeFailure(outcome, projectFile));

		await AgentProjects.WhenStartedAsync(session, cancellationToken).ConfigureAwait(true);

		return await DescribeAsync(session, cancellationToken).ConfigureAwait(true);
	}

	private static string DescribeFailure(ShellOpenOutcome outcome, string projectFile)
		=> outcome.Status switch
		{
			ShellOpenStatus.InvalidFileType => $"'{projectFile}' is not a .trproj file.",
			ShellOpenStatus.FileMissing => $"The project file '{projectFile}' does not exist.",
			ShellOpenStatus.Unreadable => $"The project file '{projectFile}' cannot be read: {outcome.Result?.FileError?.Message}",
			ShellOpenStatus.LockedByAnotherProcess => $"Another TombIDE has the project open ({outcome.Result?.Holder?.ToString() ?? "unknown process"}). Close it there first.",
			ShellOpenStatus.NotFoundInFolder => $"No single project file was found for '{projectFile}'.",
			ShellOpenStatus.Busy => "The project is being renamed. Try again when the rename is done.",
			_ => $"The project '{projectFile}' could not be opened."
		};

	private async Task<CloseProjectResult> CloseAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		// The studio would ask the user about the unsaved documents in a box; an agent does not close over them.
		if (session.HasUnsavedWork)
			throw new CommandUnavailableException($"The project '{session.Name}' has unsaved documents in its Scripting Studio. The user saves or discards them, then the project can be closed.");

		// The notes that wait a moment are written; the ones that are left are a question to the user.
		await session.FlushPendingWorkAsync().ConfigureAwait(true);

		if (session.HasUnsavedPageWork)
			throw new CommandUnavailableException($"The project '{session.Name}' has notes on its Game page that are not in their file: something else changed the file, or it cannot be written. The user settles that there, then the project can be closed.");

		string file = session.ProjectFile;

		if (!await shell.CloseSessionAsync(session).ConfigureAwait(true))
			throw new CommandUnavailableException($"The project '{session.Name}' was not closed: its Scripting Studio did not agree.");

		s_logger.Info("An agent closed the project {0}.", file);

		return new CloseProjectResult(file, shell.ActiveSession?.ProjectFile);
	}

	private async Task<ProjectInfo> GetAsync(ProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = AgentProjects.Find(shell, arguments.Project);

		return await DescribeAsync(session, cancellationToken).ConfigureAwait(true);
	}

	private EngineGuideAnswer ReadEngineGuide(EngineGuideArguments arguments)
	{
		Project project = AgentProjects.Find(shell, arguments.Project).Session.Project;

		try
		{
			return EngineGuideAnswer.Of(LevelFormats.GameOf(project.Engine), arguments.Section, arguments.Engine, arguments.Scripting);
		}
		catch (ArgumentException exception)
		{
			throw new CommandInvalidArgumentsException(exception.Message);
		}
	}

	private async Task<RenameProjectResult> RenameAsync(RenameProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		// A folder that moves moves every file of the studio, which asks the user about its unsaved documents first.
		if (arguments.RenameFolder && session.HasUnsavedWork)
			throw new CommandUnavailableException($"The project '{session.Name}' has unsaved documents, and renaming its folder moves them. The user saves or discards them first, or rename without the folder.");

		string oldFile = session.ProjectFile;
		ProjectRenameResult? result;

		try
		{
			result = await session.RenameAsync(renamer, arguments.NewName ?? string.Empty, arguments.RenameFolder, cancellationToken).ConfigureAwait(true);
		}
		catch (ProjectSetupException exception)
		{
			throw new CommandInvalidArgumentsException(exception.Message, exception);
		}
		catch (ProjectChangeException exception)
		{
			throw new CommandUnavailableException($"The project was not renamed ({exception.Problem}): {exception.Message}", exception);
		}

		if (result is null)
			throw new CommandUnavailableException($"The project '{session.Name}' was not renamed: its Scripting Studio did not agree.");

		if (!string.Equals(oldFile, result.Project.FilePath, StringComparison.Ordinal))
		{
			try
			{
				_ = await recents.ReplaceAsync(oldFile, result.Project.FilePath, cancellationToken).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The list of projects could not follow the project {0} that an agent renamed.", result.Project.FilePath);
			}
		}

		s_logger.Info("An agent renamed the project {0} to {1}.", oldFile, result.Project.Name);

		return new RenameProjectResult(await DescribeAsync(session, cancellationToken).ConfigureAwait(true), result.FolderRenamed, result.OldFileLeftBehind);
	}
}
