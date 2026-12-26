using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.ProjectSetup;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent that make a project of a game folder that has none, and change the folders of an open project: what the Import Project page and the locations of the Game page do.
/// </summary>
/// <remarks>
/// What the pages ask the user (a choice of the engine, levels that leave the list, a project that is one already) is an argument or a refusal with the reason. The files are changed at once and have no
/// undo step; an import can back up the levels first.
/// </remarks>
internal sealed class ProjectSetupCommands(ShellViewModel shell, IProjectImporter importer, ProjectFolderService folders, IShellStatus status, Localizer text) : ICommandContributor
{
	/// <summary>The description of the argument that names a game folder, the same for the plan and the import.</summary>
	public const string GameArgument = "The full path of the folder of the game: the folder of its launcher, the one that holds its Engine folder, or the one with the engine files. Or the full path of its .exe file, as Import Project takes it.";

	private const string Category = "Projects";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.projectSetup";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<ImportPlanArguments, ImportPlanResult>(AgentCommandIds.GetImportPlan, CommandKind.Query, GetPlanAsync)
			.WithTitle("Get Import Plan")
			.WithCategory(Category)
			.WithDescription("Looks at a game folder that is no project yet and reads what an import of it would use and do, as the Import Project page shows it: the engine, the name, the levels and script folders, how many .prj2 files would be changed, and whether the folder has a project file already. It writes nothing. Read it before projects.import.");

		yield return CommandDescriptor
			.Create<ImportProjectArguments, ImportProjectAnswer>(AgentCommandIds.ImportProject, CommandKind.Action, ImportAsync)
			.WithTitle("Import Project")
			.WithCategory(Category)
			.WithDescription("Makes a project of a game folder that has none, as the Import Project page does: it writes the .trproj file into the folder and changes the game settings of the .prj2 files of the levels folder to those of the project, after a backup of them. No other file is moved or changed. The project opens and comes to the front. A folder that has a project file is refused: open it with projects.open. It reports its progress.");

		yield return CommandDescriptor
			.Create<SetProjectFolderArguments, SetProjectFolderResult>(AgentCommandIds.SetProjectFolder, CommandKind.Action, SetFolderAsync)
			.WithTitle("Set Project Folder")
			.WithCategory(Category)
			.WithDescription("Changes the script, levels or plugins folder of an open project to a folder that exists, as Change of the locations on the Game page does. Only the project file is changed; no file is moved. The Scripting Studio of the project starts again over the new folder, so the project must have no unsaved documents, and the scripting bridge of the project gets a new instance. project.get reads the folders.");
	}

	private async Task<ImportPlanResult> GetPlanAsync(ImportPlanArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string folder = ResolveFolder(arguments.Path);
		(ProjectImportPlan plan, ExistingProjectFile? existing) = await ReadPlanAsync(folder, cancellationToken).ConfigureAwait(true);

		return new ImportPlanResult(
			plan.Detected.Root,
			existing?.Path,
			existing is null && plan.Engines.Count > 0,
			plan.Name,
			plan.Engines,
			plan.LevelsFolder,
			plan.LevelsFolderIsSuggested,
			plan.ScriptFolder,
			!plan.ScriptFolderIsFixed,
			plan.Prj2FileCount,
			plan.BackupFolder,
			[.. plan.Detected.Issues.Select(static issue => issue.ToString())]);
	}

	private async Task<ImportProjectAnswer> ImportAsync(ImportProjectArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		string folder = ResolveFolder(arguments.Path);
		(ProjectImportPlan plan, ExistingProjectFile? existing) = await ReadPlanAsync(folder, cancellationToken).ConfigureAwait(true);

		// The page opens such a folder; the command says so, because opening is another request, which the user may have allowed on its own.
		if (existing is not null)
			throw new CommandUnavailableException($"The folder is a project already: open {existing.Path} with projects.open.");

		if (plan.Engines.Count == 0)
			throw new CommandUnavailableException($"No engine was found in {plan.Detected.Root}. projects.getImportPlan tells what is missing.");

		if (plan.ScriptFolderIsFixed && !string.IsNullOrWhiteSpace(arguments.ScriptFolder))
			throw new CommandInvalidArgumentsException("The script folder of this engine is fixed. Leave scriptFolder empty.");

		string? engine = string.IsNullOrWhiteSpace(arguments.Engine) ? (plan.Engines.Count == 1 ? plan.Engines[0] : null) : arguments.Engine.Trim().ToLowerInvariant();

		if (engine is null || !plan.Engines.Contains(engine))
			throw new CommandInvalidArgumentsException($"The files of the folder leave the engines {string.Join(", ", plan.Engines)}. Name one of them in the argument engine.");

		var request = new ImportProjectRequest
		{
			Detected = plan.Detected,
			Name = string.IsNullOrWhiteSpace(arguments.Name) ? plan.Name : arguments.Name.Trim(),
			Engine = engine,
			LevelsFolder = string.IsNullOrWhiteSpace(arguments.LevelsFolder) ? plan.LevelsFolder : AgentProjects.RequireFullPath(arguments.LevelsFolder, "levelsFolder"),
			ScriptFolder = string.IsNullOrWhiteSpace(arguments.ScriptFolder) ? null : AgentProjects.RequireFullPath(arguments.ScriptFolder, "scriptFolder"),
			BackupLevels = arguments.BackupLevels
		};

		ProjectImportResult result;

		try
		{
			var progress = new Progress<ProjectImportProgress>(step => context.Report(step.Total == 0 ? null : (double)step.Processed / step.Total, step.CurrentFile is null ? null : Path.GetFileName(step.CurrentFile)));

			result = await importer.ImportAsync(request, progress, cancellationToken).ConfigureAwait(true);
		}
		catch (ProjectSetupException exception)
		{
			s_logger.Warn(exception, "An agent could not import {0}.", plan.Detected.Root);

			throw new CommandInvalidArgumentsException($"The project was not imported ({exception.Problem}): {exception.Message}", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "An agent could not import {0}.", plan.Detected.Root);

			throw new CommandUnavailableException($"The project was not imported: {exception.Message}", exception);
		}

		s_logger.Info("An agent imported the project {0} in {1}.", result.Project.Name, result.Project.Root);

		string[] failures = [.. result.Failures.Select(static failure => failure.FilePath + ": " + failure.Message)];
		string[] repairs = [.. result.Repairs.Select(static repair => repair.FilePath + ": " + repair.Message)];

		try
		{
			// The files are written: a cancellation that comes now does not hide the answer.
			return new ImportProjectAnswer(await ProjectCommands.OpenAsync(shell, result.Project.FilePath, CancellationToken.None).ConfigureAwait(true), result.BackupFolder, result.Prj2FilesUpdated, failures, repairs);
		}
		catch (Exception exception) when (exception is CommandUnavailableException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The project {0}, which an agent imported, could not be opened.", result.Project.FilePath);

			// A second import is refused, so the refusal says everything that the answer would have said.
			throw new CommandUnavailableException(DescribeUnopened(result, failures, repairs, exception.Message), exception);
		}
	}

	private static string DescribeUnopened(ProjectImportResult result, IReadOnlyCollection<string> failures, IReadOnlyCollection<string> repairs, string reason)
	{
		string backup = result.BackupFolder is null ? "No backup of the levels was made." : $"The backup of the levels is in {result.BackupFolder}.";
		string notChanged = failures.Count == 0 ? string.Empty : $" These .prj2 files were not changed: {string.Join("; ", failures)}";
		string repaired = repairs.Count == 0 ? string.Empty : $" These .prj2 files were repaired: {string.Join("; ", repairs)}";

		return $"The project was imported as {result.Project.FilePath}, but it did not open: {reason} Open it with projects.open; do not import it again. {result.Prj2FilesUpdated} .prj2 files were changed. {backup}{notChanged}{repaired}";
	}

	private async Task<SetProjectFolderResult> SetFolderAsync(SetProjectFolderArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		string folder = AgentProjects.RequireFullPath(arguments.Folder, "folder");
		ProjectFolderChange change;

		try
		{
			change = folders.Plan(session.Session.Project, arguments.Kind, folder);
		}
		catch (ProjectChangeException exception)
		{
			throw new CommandInvalidArgumentsException($"The folder was not changed ({exception.Problem}): {exception.Message}", exception);
		}

		string[] leaving = [.. change.DroppedLevels.Select(static level => level.Name)];

		// The page names the levels in its question; the agent agrees to it with an argument.
		if (leaving.Length > 0 && !arguments.AllowLevelsToLeave)
			throw new CommandUnavailableException($"The levels {string.Join(", ", leaving)} are inside the old levels folder and would leave the list of the project. Set allowLevelsToLeave to true to accept that; their files stay.");

		// The studio starts again over the new folder and would ask the user about its unsaved documents.
		if (session.HasUnsavedWork)
			throw new CommandUnavailableException($"The project '{session.Name}' has unsaved documents, and its Scripting Studio starts again when a folder changes. The user saves or discards them first.");

		using (session.BeginOperation(text["TombIDE.Shell.Modes.Game.Title"]))
		{
			try
			{
				if (!await session.ChangeFolderAsync(folders, change).ConfigureAwait(true))
					throw new CommandUnavailableException($"The folder was not changed: the Scripting Studio of '{session.Name}' did not agree to start again.");
			}
			catch (ProjectChangeException exception)
			{
				throw new CommandUnavailableException($"The folder was not changed ({exception.Problem}): {exception.Message}", exception);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				throw new CommandUnavailableException($"The folder was not changed: {exception.Message}", exception);
			}
		}

		s_logger.Info("An agent changed the {0} folder of {1} from {2} to {3}.", change.Kind, session.Name, change.OldFolder, change.NewFolder);

		await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);

		// The user sees the studio start again, and reads why, as after Change of the page.
		status.Report(text.Format("TombIDE.Shell.Game.Folder.Done." + change.Kind, change.NewFolder));

		// The folder is changed: a cancellation that comes now does not hide the answer.
		return new SetProjectFolderResult(await ProjectCommands.DescribeAsync(session, CancellationToken.None).ConfigureAwait(true), change.OldFolder, leaving);
	}

	// A program names its game folder as on the start page; a folder names itself.
	private static string ResolveFolder(string? path)
	{
		string full = AgentProjects.RequireFullPath(path, "path");

		if (Directory.Exists(full))
			return full;

		if (!File.Exists(full))
			throw new CommandInvalidArgumentsException($"The folder or program {full} does not exist.");

		return string.Equals(Path.GetExtension(full), ".exe", StringComparison.OrdinalIgnoreCase)
			? ImportFolderResolver.ProjectFolderOf(full)
			: throw new CommandInvalidArgumentsException($"{full} is neither a folder nor an .exe file.");
	}

	private async Task<(ProjectImportPlan Plan, ExistingProjectFile? Existing)> ReadPlanAsync(string folder, CancellationToken cancellationToken)
	{
		try
		{
			// The detection reads the folders of the game.
			return await Task.Run(() => (importer.Plan(folder), ImportFolderResolver.FindProjectFiles(folder).FirstOrDefault()), cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectSetupException)
		{
			throw new CommandUnavailableException($"The folder {folder} could not be read: {exception.Message}", exception);
		}
	}
}
