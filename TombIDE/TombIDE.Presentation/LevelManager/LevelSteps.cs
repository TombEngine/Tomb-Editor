using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Changes the levels of an open project with everything that belongs to the change: the service of the levels does it, the list of the Level Manager shows it, and the scripts of the project follow.
/// </summary>
/// <remarks>
/// <para>
/// No step asks the user or shows a message: the exceptions of the service go to the caller, which has changed nothing then, and a studio that fails is told in the result, because the level is
/// changed already. For the same reason a cancellation counts only until the service has done its work; the list and the scripts follow whatever comes.
/// </para>
/// <para>
/// The caller checks that the project is free (<see cref="SessionWork.GetWork"/>) and holds it while the step runs (<see cref="ProjectSessionViewModel.BeginOperation"/>), so that nothing else changes
/// the project between the step and what the caller reads afterwards.
/// </para>
/// </remarks>
/// <param name="creator">Makes levels.</param>
/// <param name="importer">Takes over levels from a .prj2 file.</param>
/// <param name="levels">Changes the list of the project.</param>
/// <param name="renamer">Renames levels.</param>
public sealed class LevelSteps(ILevelCreator creator, ILevelImporter importer, ILevelList levels, ILevelRenamer renamer)
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Makes a level, shows it in the list and registers it in the scripts when the request says so.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="request">The level.</param>
	/// <param name="cancellationToken">A token that cancels the creation.</param>
	/// <returns>The new level, and what became of the scripts.</returns>
	public async Task<(LevelCreationResult Result, ScriptStepResult Scripts)> CreateAsync(ProjectSessionViewModel session, NewLevelRequest request, CancellationToken cancellationToken = default)
	{
		LevelCreationResult result = await creator.CreateAsync(() => session.Session.Project, request, cancellationToken).ConfigureAwait(true);

		s_logger.Info("Created the level {0} in {1}.", result.Level.Name, session.Name);

		await ShowAsync(session, result.Project, result.Level.Directory).ConfigureAwait(true);

		return (result, await RegisterAsync(session, result.Level, result.Registration).ConfigureAwait(true));
	}

	/// <summary>
	/// Imports a level, shows it in the list and registers it in the scripts when the request says so.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="request">The level and its files.</param>
	/// <param name="progress">Told of every file, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token that cancels the import.</param>
	/// <returns>The imported level, and what became of the scripts.</returns>
	public async Task<(LevelImportResult Result, ScriptStepResult Scripts)> ImportAsync(ProjectSessionViewModel session, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		LevelImportResult result = await importer.ImportAsync(() => session.Session.Project, request, progress, cancellationToken).ConfigureAwait(true);

		s_logger.Info("Imported the level {0} into {1}.", result.Level.Name, session.Name);

		await ShowAsync(session, result.Project, result.Level.Directory).ConfigureAwait(true);

		return (result, await RegisterAsync(session, result.Level, result.Registration).ConfigureAwait(true));
	}

	/// <summary>
	/// Reads what the Rename Level dialog offers for a new name. A studio that cannot say what the scripts hold leaves the level to be renamed without its entries.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="newName">The new name.</param>
	/// <param name="cancellationToken">A token that cancels the question to the studio.</param>
	/// <returns>What can be renamed with the name, and what the scripts hold about the level.</returns>
	public static async Task<(LevelRenameChoices Choices, LevelScriptStatus Scripts)> ReadRenameChoicesAsync(ProjectSessionViewModel session, ProjectLevel level, string newName, CancellationToken cancellationToken = default)
	{
		LevelScriptStatus scripts = await LevelScriptStatusReader.ReadOrNothingAsync(session.ScriptRequests, level.Name, cancellationToken).ConfigureAwait(true);

		return (LevelRenamePlanner.ForText(session.Session.Project, level, scripts, newName), scripts);
	}

	/// <summary>
	/// Renames a level, shows it in the list and renames its script entries when the request says so.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="request">The new name, and what is renamed with it.</param>
	/// <param name="cancellationToken">A token that cancels the rename.</param>
	/// <returns>The renamed level, and what became of the scripts.</returns>
	public async Task<(LevelRenameResult Result, ScriptStepResult Scripts)> RenameAsync(ProjectSessionViewModel session, ProjectLevel level, LevelRenameRequest request, CancellationToken cancellationToken = default)
	{
		LevelRenameResult result = await renamer.RenameAsync(() => session.Session.Project, level, request, cancellationToken).ConfigureAwait(true);

		if (!result.ChangesMade)
			return (result, ScriptStepResult.NotNeeded);

		s_logger.Info("Renamed the level {0} of {1} to {2}.", result.OldName, session.Name, result.NewName);

		await ShowAsync(session, result.Project, result.Level.Directory).ConfigureAwait(true);

		if (!result.ScriptRenameNeeded)
			return (result, ScriptStepResult.NotNeeded);

		ScriptStepResult scripts = await ScriptStepResult.OfAsync(() => session.ScriptRequests.RenameLevelAsync(result.OldName, result.NewName, CancellationToken.None)).ConfigureAwait(true);

		if (scripts.Failure is { } failure)
			s_logger.Warn(failure, "The Scripting Studio could not rename the entries of {0}.", result.OldName);

		return (result, scripts);
	}

	/// <summary>
	/// Moves a level to another position of the project and shows the new order.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="index">The new position, from 0.</param>
	/// <param name="cancellationToken">A token that cancels the change.</param>
	/// <returns>The project in its new order.</returns>
	public async Task<Project> MoveAsync(ProjectSessionViewModel session, ProjectLevel level, int index, CancellationToken cancellationToken = default)
	{
		Project moved = await levels.MoveAsync(() => session.Session.Project, level, index, cancellationToken).ConfigureAwait(true);

		await ShowAsync(session, moved, level.Directory).ConfigureAwait(true);

		return moved;
	}

	/// <summary>
	/// Chooses the .prj2 file that a level opens and builds, and shows the choice.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="fileName">The name of the file, or <see langword="null"/> for the one that was written last.</param>
	/// <param name="cancellationToken">A token that cancels the change.</param>
	/// <returns>The level with its choice.</returns>
	public async Task<LevelFileChange> SetMainFileAsync(ProjectSessionViewModel session, ProjectLevel level, string? fileName, CancellationToken cancellationToken = default)
	{
		LevelFileChange change = await levels.SetMainFileAsync(() => session.Session.Project, level, fileName, cancellationToken).ConfigureAwait(true);

		s_logger.Info("Chose the file {0} for the level {1} of {2}.", fileName ?? "(written last)", level.Name, session.Name);

		await ShowAsync(session, change.Project, level.Directory).ConfigureAwait(true);

		return change;
	}

	/// <summary>
	/// Tells whether the folder of a level goes to the recycle bin when the level is deleted: only the one of a level inside the levels folder that is there.
	/// </summary>
	/// <param name="level">The level, as the project lists it.</param>
	/// <returns><see langword="false"/> when the level only leaves the list.</returns>
	public static bool RecyclesFolder(ProjectLevel level)
		=> !level.IsExternal && Directory.Exists(level.Directory);

	/// <summary>
	/// Takes a level out of the project and out of the list. Its script entries stay.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <param name="recycleFolder">Whether the folder of the level goes to the recycle bin.</param>
	/// <param name="cancellationToken">A token that cancels the change.</param>
	/// <returns>What was removed.</returns>
	public async Task<LevelRemovalResult> RemoveAsync(ProjectSessionViewModel session, ProjectLevel level, bool recycleFolder, CancellationToken cancellationToken = default)
	{
		LevelRemovalResult removed = await levels.RemoveAsync(() => session.Session.Project, level, recycleFolder, cancellationToken).ConfigureAwait(true);

		s_logger.Info("Deleted the level {0} of {1} (folder recycled: {2}).", level.Name, session.Name, removed.FolderRecycled);

		await ShowAsync(session, removed.Project, select: null).ConfigureAwait(true);

		return removed;
	}

	// The Level Manager lists the change before the step ends, so what follows (a build of the level) finds its row.
	private static async Task ShowAsync(ProjectSessionViewModel session, Project project, string? select)
	{
		if (session.GetPage(ShellPageIds.Levels) is not LevelManagerPageViewModel page)
			return;

		try
		{
			await page.List.ReloadFromAsync(project, select).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The change is made: a folder that cannot be read a moment later must not read as a change that failed.
			s_logger.Warn(exception, "The list of the levels of {0} could not be read again after a change.", session.Name);
		}
	}

	private static async Task<ScriptStepResult> RegisterAsync(ProjectSessionViewModel session, ProjectLevel level, ScriptRegistration? registration)
	{
		if (registration is null)
			return ScriptStepResult.NotNeeded;

		if (session.Studio is null)
			return new ScriptStepResult(ScriptStepKind.NoStudio);

		ScriptStepResult scripts = await ScriptStepResult.OfAsync(() => session.ScriptRequests.RegisterLevelAsync(registration, CancellationToken.None)).ConfigureAwait(true);

		if (scripts.Failure is { } failure)
			s_logger.Warn(failure, "The scripts of {0} did not take the level {1}.", session.Name, level.Name);

		return scripts;
	}
}
