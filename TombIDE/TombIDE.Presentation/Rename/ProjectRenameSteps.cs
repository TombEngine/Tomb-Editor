using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// Renames an open project with everything that belongs to it: its session renames the files, and the list of projects follows.
/// </summary>
/// <param name="renamer">Renames the project file and, when asked, the folder.</param>
/// <param name="recents">The list of projects.</param>
public sealed class ProjectRenameSteps(IProjectRenamer renamer, IRecentProjectsStore recents)
{
	/// <summary>
	/// Asks the pages about what they have unsaved and brings the project to the front, so that its studio asks about its documents over their text. It is needed before the folder of a project moves
	/// that has unsaved work (<see cref="ProjectSessionViewModel.HasUnsavedWork"/>); the rename then asks.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="session">The project.</param>
	/// <returns><see langword="false"/> when the user wants to stay.</returns>
	public static async Task<bool> PrepareQuestionAsync(ShellViewModel shell, ProjectSessionViewModel session)
	{
		if (!await session.RequestLeavePagesAsync(isClosing: false).ConfigureAwait(true))
			return false;

		shell.BringToFrontForQuestion(session);

		return true;
	}

	/// <summary>
	/// Renames a project.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="name">The new name.</param>
	/// <param name="renameFolder">Whether the folder of the project gets the name too.</param>
	/// <param name="canStillRename">Looks once more, after the question of the studio, whether the folder can move.</param>
	/// <param name="cancellationToken">A token that cancels the rename before it begins to move files.</param>
	/// <returns>What was renamed, or <see langword="null"/> when the studio of the project or <paramref name="canStillRename"/> did not agree.</returns>
	/// <exception cref="ProjectSetupException">The name is no name for a project.</exception>
	/// <exception cref="ProjectChangeException">The files could not be renamed (<see cref="Describe"/>).</exception>
	public async Task<ProjectRenameResult?> RenameAsync(ProjectSessionViewModel session, string name, bool renameFolder, Func<Task<bool>>? canStillRename = null, CancellationToken cancellationToken = default)
	{
		string oldFile = session.ProjectFile;
		ProjectRenameResult? result = await session.RenameAsync(renamer, name, renameFolder, canStillRename, cancellationToken).ConfigureAwait(true);

		// The files have their new names, so the list follows whatever comes.
		if (result is not null)
			await recents.FollowRenameAsync(oldFile, result.Project.FilePath, CancellationToken.None).ConfigureAwait(true);

		return result;
	}

	/// <summary>
	/// Describes why a project could not be renamed.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence for the user.</returns>
	public static string Describe(Localizer text, ProjectChangeException exception) => exception.Problem switch
	{
		ProjectChangeProblem.FolderExists => text.Format("TombIDE.Shell.Rename.Project.ErrorFolderExists", Path.GetFileName(exception.Detail ?? string.Empty), Path.GetDirectoryName(exception.Detail ?? string.Empty) ?? string.Empty),
		ProjectChangeProblem.FileExists => text.Format("TombIDE.Shell.Rename.Project.ErrorFileExists", Path.GetFileName(exception.Detail ?? string.Empty)),
		ProjectChangeProblem.FolderLocked => text.Format("TombIDE.Shell.Rename.Project.ErrorLocked", exception.Detail ?? string.Empty),
		_ => text.Format("TombIDE.Shell.Rename.Project.ErrorFailed", exception.Detail ?? string.Empty, exception.Message)
	};

	/// <summary>
	/// Describes a rename that was made.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="oldName">The name before.</param>
	/// <param name="result">What was renamed.</param>
	/// <returns>The sentence for the status bar.</returns>
	public static string Describe(Localizer text, string oldName, ProjectRenameResult result)
		=> result.OldFileLeftBehind is { } left
			? text.Format("TombIDE.Shell.Rename.Project.DoneLeftBehind", oldName, result.Project.Name, left)
			: text.Format("TombIDE.Shell.Rename.Project.Done", oldName, result.Project.Name);
}
