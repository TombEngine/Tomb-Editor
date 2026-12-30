using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using TombIDE.Core.LevelManager;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using TombLib.Workbench.LevelFiles;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Opens and closes projects for extensions, on the UI thread and as the user does. What keeps it from happening is told as a reason and never in a box.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="text">The texts.</param>
internal sealed class ProjectOpening(ShellViewModel shell, Localizer text)
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// The user is asked about one project once, whoever wants to close it.
	private readonly HashSet<ProjectId> _closing = [];

	/// <summary>Gets what lists the level files of a folder, with or without the folders below it.</summary>
	internal Func<string, bool, CancellationToken, IEnumerable<string>> ListLevelFiles { get; init; } = Prj2Files.EnumerateAll;

	/// <summary>
	/// Opens a project, or brings it to the front when it is open.
	/// </summary>
	/// <param name="fileName">The full path of the project file.</param>
	/// <param name="cancellationToken">Cancels the work.</param>
	/// <returns>The outcome.</returns>
	public async Task<ProjectOutcome> OpenAsync(string fileName, CancellationToken cancellationToken)
	{
		if (GetWindowReason() is { } window)
			return Refuse(RefusalKind.Busy, window);

		// TombIDE ends when the projects that were open have closed, and one more would hold it up or end without its question.
		if (shell.IsClosingAll || shell.IsEnding)
			return Refuse(RefusalKind.NotPossible, text["TombIDE.Shell.Extensions.ProgramCloses"]);

		// Another project in front would hide the page that works.
		if (shell.ActiveSession is null && !shell.StartPage.CanLeave)
			return Refuse(RefusalKind.Busy, text["TombIDE.Shell.Extensions.PageWorks"]);

		ShellOpenOutcome outcome = await shell.OpenAndStartAsync(fileName, cancellationToken).ConfigureAwait(true);

		if (outcome.Session is not { } session)
			return Refuse(outcome.Status is ShellOpenStatus.Busy or ShellOpenStatus.LockedByAnotherProcess ? RefusalKind.Busy : RefusalKind.NotPossible, shell.Describe(outcome, fileName));

		// The user can cancel the start, which closes the project.
		if (session.Startup.IsCanceled || !shell.Sessions.Contains(session))
			return Refuse(RefusalKind.Declined, text.Format("TombIDE.Shell.Extensions.OpenCanceled", session.Name));

		return new ProjectOutcome(outcome.Status == ShellOpenStatus.Opened ? OutcomeKind.Done : OutcomeKind.Unchanged)
		{
			Project = ProjectCopies.Copy(session.Session)
		};
	}

	/// <summary>
	/// Closes a project, with the question to the user when something in it is not saved.
	/// </summary>
	/// <param name="id">The project.</param>
	/// <param name="cancellationToken">Cancels the wait for a project that is still being opened.</param>
	/// <returns>The outcome.</returns>
	public async Task<ProjectOutcome> CloseAsync(ProjectId id, CancellationToken cancellationToken)
	{
		if (shell.Find(id) is not { } session)
			return new ProjectOutcome(OutcomeKind.Unchanged);

		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		if (!shell.Sessions.Contains(session))
			return new ProjectOutcome(OutcomeKind.Unchanged);

		cancellationToken.ThrowIfCancellationRequested();

		if ((GetWindowReason() ?? GetWorkReason(session)) is { } reason)
			return Refuse(RefusalKind.Busy, reason, session);

		_ = _closing.Add(id);

		try
		{
			return await shell.CloseSessionAsync(session).ConfigureAwait(true)
				? new ProjectOutcome(OutcomeKind.Done)
				: Refuse(RefusalKind.Declined, text.Format("TombIDE.Shell.Extensions.KeptOpen", session.Name), session);
		}
		finally
		{
			_ = _closing.Remove(id);
		}
	}

	/// <summary>
	/// Makes the outcome of something that was not done.
	/// </summary>
	/// <param name="kind">The reason for the extension.</param>
	/// <param name="reason">The reason for the user.</param>
	/// <param name="session">The project, or <see langword="null"/> when it is not open.</param>
	/// <returns>The outcome.</returns>
	public static ProjectOutcome Refuse(RefusalKind kind, string reason, ProjectSessionViewModel? session = null)
		=> new(OutcomeKind.Refused) { Refusal = kind, Reason = reason, Project = session is null ? null : ProjectCopies.Copy(session.Session) };

	/// <summary>
	/// Finds an open project and waits until TombIDE has made its missing files.
	/// </summary>
	/// <param name="id">The project.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The project, or <see langword="null"/> when it is not open any more.</returns>
	public async Task<ProjectSessionViewModel?> FindStartedAsync(ProjectId id, CancellationToken cancellationToken)
	{
		if (shell.Find(id) is not { } session)
			return null;

		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		cancellationToken.ThrowIfCancellationRequested();

		return shell.Sessions.Contains(session) ? session : null;
	}

	/// <summary>
	/// Finds an open project for a change, and waits until TombIDE has made its missing files.
	/// </summary>
	/// <param name="id">The project.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The project, or why it cannot be changed.</returns>
	public async Task<(ProjectSessionViewModel? Session, ProjectRefusal? Refusal)> FindForChangeAsync(ProjectId id, CancellationToken cancellationToken)
	{
		return await FindStartedAsync(id, cancellationToken).ConfigureAwait(true) is { } session
			? (session, FindChangeRefusal(session))
			: (null, new ProjectRefusal(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]));
	}

	/// <summary>
	/// Tells what keeps a project from being changed. It is asked again after everything that the user can have used to do something else.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The reason, or <see langword="null"/> when there is none.</returns>
	public ProjectRefusal? FindChangeRefusal(ProjectSessionViewModel session)
	{
		if (!shell.Sessions.Contains(session))
			return new ProjectRefusal(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]);

		return (GetWindowReason() ?? GetWorkReason(session)) is { } reason ? new ProjectRefusal(RefusalKind.Busy, reason) : null;
	}

	/// <summary>
	/// Brings a project to the front, so that the user sees what a question is about.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>What is in the way, or <see langword="null"/> when the project is in front.</returns>
	public ProjectRefusal? BringToFront(ProjectSessionViewModel session)
	{
		if (shell.ActiveSession == session)
			return null;

		// Another project in front would hide the page that works.
		if (shell.ActiveSession is null && !shell.StartPage.CanLeave)
			return new ProjectRefusal(RefusalKind.Busy, text["TombIDE.Shell.Extensions.PageWorks"]);

		shell.SwitchTo(session);

		return null;
	}

	/// <summary>
	/// Tells whether the project file can be written, before anything else of a change is done.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The reason, or <see langword="null"/> when it can.</returns>
	public ProjectRefusal? FindWriteRefusal(ProjectSessionViewModel session)
	{
		string file = session.ProjectFile;

		try
		{
			if (File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly))
				return new ProjectRefusal(RefusalKind.NotPossible, text.Format("TombIDE.Shell.Extensions.ProjectFileReadOnly", file));

			using var stream = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return new ProjectRefusal(RefusalKind.Failed, text.Format("TombIDE.Shell.Extensions.ProjectFileFailed", file, exception.Message));
		}
	}

	/// <summary>
	/// Tells whether Tomb Editor has a level of some folders open. It would go on with a level whose folder is gone, and its next save would make the old folder again.
	/// </summary>
	/// <param name="folders">The folders of levels, whose own files are looked at. They come first, because an open level is most likely there.</param>
	/// <param name="tree">A folder that is looked at with all the folders below it, or <see langword="null"/>. Links in it are not followed.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns>The reason to wait, or to leave the folders alone because one of them cannot be read; <see langword="null"/> when there is none.</returns>
	public Task<ProjectRefusal?> FindEditorRefusalAsync(IReadOnlyList<string> folders, string? tree, CancellationToken cancellationToken)
	{
		// The folders can be on a slow drive.
		return Task.Run(Find, cancellationToken);

		ProjectRefusal? Find()
		{
			foreach (string folder in folders)
			{
				if (FindIn(folder, includeSubfolders: false) is { } refusal)
					return refusal;
			}

			return tree is null ? null : FindIn(tree, includeSubfolders: true);
		}

		ProjectRefusal? FindIn(string folder, bool includeSubfolders)
		{
			if (!Directory.Exists(folder))
				return null;

			try
			{
				string? open = ListLevelFiles(folder, includeSubfolders, cancellationToken).FirstOrDefault(IsOpenInEditor);

				return open is null ? null : new ProjectRefusal(RefusalKind.Busy, text.Format("TombIDE.Shell.Extensions.OpenInEditor", Path.GetFileName(open)));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "It is unknown whether Tomb Editor has a level of {0} open.", folder);

				return new ProjectRefusal(RefusalKind.Failed, text.Format("TombIDE.Shell.Extensions.FolderUnreadable", folder, exception.Message));
			}
		}
	}

	private static bool IsOpenInEditor(string file)
	{
		try
		{
			return OpenLevelFiles.IsOpen(file);
		}
		catch (IOException exception)
		{
			s_logger.Warn(exception, "It is unknown whether Tomb Editor has {0} open.", file);

			return false;
		}
	}

	/// <summary>
	/// Tells what a project is in the middle of.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The reason to wait, or <see langword="null"/> when nothing runs.</returns>
	public string? GetWorkReason(ProjectSessionViewModel session)
		=> GetOperationReason(session) ?? (session.GetWork() == SessionWorkKind.LevelBuild ? text.Format("TombIDE.Shell.Extensions.Building", session.Name) : null);

	/// <summary>
	/// Tells what a project is in the middle of, beside a build of its levels, which can go on while the user works in the project.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The reason to wait, or <see langword="null"/> when nothing or only a build runs.</returns>
	public string? GetOperationReason(ProjectSessionViewModel session)
	{
		if (session.IsClosing || _closing.Contains(new ProjectId(session.Session.Id)))
			return text.Format("TombIDE.Shell.Extensions.Closing", session.Name);

		return session.GetWork() == SessionWorkKind.Operation ? text.Format("TombIDE.Shell.Busy.Message", session.Name, session.BusyTitle) : null;
	}

	/// <summary>
	/// Tells whether a window over the main window has to be closed first.
	/// </summary>
	/// <returns>The reason to wait, or <see langword="null"/> when there is none.</returns>
	public string? GetWindowReason()
		=> ComponentDispatcher.IsThreadModal ? text["TombIDE.Shell.Extensions.WindowOpen"] : null;
}
