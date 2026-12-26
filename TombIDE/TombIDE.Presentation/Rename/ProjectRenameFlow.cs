using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// Renames a project through the Rename Project dialog: the same flow for a project that is open (its session renames it, and the studio of the
/// session starts again when the project folder moves) and for a project that is only on the list (it is opened without a window, renamed, and closed again). The list of projects follows
/// the new project file, and the status bar says what happened.
/// </summary>
public sealed class ProjectRenameFlow
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IDialogService _dialogs;
	private readonly IProjectRenamer _renamer;
	private readonly IProjectSessionManager _manager;
	private readonly IRecentProjectsStore _recents;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IShellPrompts _prompts;
	private readonly IShellStatus _status;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the flow.
	/// </summary>
	/// <param name="dialogs">Shows the dialog.</param>
	/// <param name="renamer">Renames the project file and, when asked, the folder.</param>
	/// <param name="manager">Opens a project that is not open, for the rename.</param>
	/// <param name="recents">The list of projects, which follows the new project file.</param>
	/// <param name="summaries">Reads the name of a project that is not open.</param>
	/// <param name="prompts">Tells the user what could not be done.</param>
	/// <param name="status">Says what was done.</param>
	/// <param name="text">The texts.</param>
	public ProjectRenameFlow(
		IDialogService dialogs,
		IProjectRenamer renamer,
		IProjectSessionManager manager,
		IRecentProjectsStore recents,
		IRecentProjectSummaryReader summaries,
		IShellPrompts prompts,
		IShellStatus status,
		Localizer text)
	{
		_dialogs = dialogs;
		_renamer = renamer;
		_manager = manager;
		_recents = recents;
		_summaries = summaries;
		_prompts = prompts;
		_status = status;
		_text = text;
	}

	/// <summary>
	/// Asks for the new name and renames the project.
	/// </summary>
	/// <param name="shell">The shell, which owns the dialog and holds the open projects.</param>
	/// <param name="projectFile">The project file of the project.</param>
	/// <returns><see langword="true"/> when the project was renamed; <see langword="false"/> when the user canceled or the rename could not be made (the user was told).</returns>
	public async Task<bool> RenameAsync(ShellViewModel shell, string projectFile)
	{
		string file = Path.GetFullPath(projectFile);
		ProjectSessionViewModel? open = shell.Sessions.FirstOrDefault(session => FolderPaths.IsSame(session.ProjectFile, file));

		if (await RefuseWhileBusyAsync(open))
			return false;

		string name = open?.Name ?? _summaries.Read(file).Name;
		var dialog = new ProjectRenameDialogViewModel(_text, name, file);

		// An agent may start an operation while the dialog is open.
		if (!await _dialogs.ShowDialogAsync(shell, dialog, DialogOptions.Default) || await RefuseWhileBusyAsync(open))
			return false;

		try
		{
			ProjectRenameResult? result = open is not null
				? await RenameOpenAsync(shell, open, dialog)
				: await RenameClosedAsync(file, dialog);

			if (result is null)
				return false;

			await FollowAsync(file, name, result);

			return true;
		}
		catch (ProjectChangeException exception)
		{
			s_logger.Warn(exception, "The project {0} could not be renamed.", name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], Describe(exception));

			return false;
		}
		catch (ProjectSetupException exception)
		{
			s_logger.Warn(exception, "The name {0} was refused for the project {1}.", dialog.TrimmedName, name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Rename.Project.ErrorFailed", name, exception.Message));

			return false;
		}
	}

	// An operation of a page or of an agent (an engine update, an archive) works in the folders of the project: the project is not renamed under it.
	private async Task<bool> RefuseWhileBusyAsync(ProjectSessionViewModel? open)
	{
		if (open is not { CanLeaveCurrentPage: false })
			return false;

		await _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Busy.Message", open.Name, open.BusyTitle));

		return true;
	}

	private async Task<ProjectRenameResult?> RenameOpenAsync(ShellViewModel shell, ProjectSessionViewModel session, ProjectRenameDialogViewModel dialog)
	{
		// The studio asks about its unsaved documents before the project folder moves: the project comes to the front first, so that the question is asked over its own text. That leaves the page in
		// front, so the pages ask what they have to ask before it.
		if (dialog.RenameFolder && session.HasUnsavedWork)
		{
			if (!await session.RequestLeavePagesAsync(isClosing: false))
				return null;

			shell.BringToFrontForQuestion(session);
		}

		return await session.RenameAsync(_renamer, dialog.TrimmedName, dialog.RenameFolder);
	}

	private async Task<ProjectRenameResult?> RenameClosedAsync(string file, ProjectRenameDialogViewModel dialog)
	{
		SessionOpenResult opened = await _manager.OpenAsync(file);

		if (opened.Session is not { } session || opened.Status != SessionOpenStatus.Opened)
		{
			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], Describe(opened));

			return null;
		}

		try
		{
			return await session.RenameAsync(_renamer, dialog.TrimmedName, dialog.RenameFolder);
		}
		finally
		{
			await _manager.CloseAsync(session);
		}
	}

	private async Task FollowAsync(string oldFile, string oldName, ProjectRenameResult result)
	{
		string newFile = result.Project.FilePath;

		// Ordinal: a rename that changes only the case of the file or the folder is followed too, so that the list shows the new spelling.
		if (!string.Equals(oldFile, newFile, StringComparison.Ordinal))
		{
			try
			{
				_ = await _recents.ReplaceAsync(oldFile, newFile);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The list of projects could not follow the renamed project {0}.", newFile);
			}
		}

		_status.Report(result.OldFileLeftBehind is { } left
			? _text.Format("TombIDE.Shell.Rename.Project.DoneLeftBehind", oldName, result.Project.Name, left)
			: _text.Format("TombIDE.Shell.Rename.Project.Done", oldName, result.Project.Name));
	}

	private string Describe(ProjectChangeException exception) => exception.Problem switch
	{
		ProjectChangeProblem.FolderExists => _text.Format("TombIDE.Shell.Rename.Project.ErrorFolderExists", Path.GetFileName(exception.Detail ?? string.Empty), Path.GetDirectoryName(exception.Detail ?? string.Empty) ?? string.Empty),
		ProjectChangeProblem.FileExists => _text.Format("TombIDE.Shell.Rename.Project.ErrorFileExists", Path.GetFileName(exception.Detail ?? string.Empty)),
		ProjectChangeProblem.FolderLocked => _text.Format("TombIDE.Shell.Rename.Project.ErrorLocked", exception.Detail ?? string.Empty),
		_ => _text.Format("TombIDE.Shell.Rename.Project.ErrorFailed", exception.Detail ?? string.Empty, exception.Message)
	};

	private string Describe(SessionOpenResult result) => result.Status switch
	{
		SessionOpenStatus.LockedByAnotherProcess => _text.Format("TombIDE.Shell.Open.Locked", result.ProjectFile, result.Holder?.ToString() ?? _text["TombIDE.Shell.Open.UnknownHolder"]),
		SessionOpenStatus.FileMissing => _text.Format("TombIDE.Shell.Open.FileMissing", result.ProjectFile),
		SessionOpenStatus.AlreadyOpen => _text.Format("TombIDE.Shell.Rename.Project.ErrorOpenedMeanwhile", result.ProjectFile),
		_ => _text.Format("TombIDE.Shell.Open.Unreadable", result.ProjectFile, result.FileError?.Message ?? string.Empty)
	};
}
