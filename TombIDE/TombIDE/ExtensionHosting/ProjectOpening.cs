using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Opens and closes projects for extensions, on the UI thread and as the user does. What keeps it from happening is told as a reason and never in a box.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
/// <param name="text">The texts.</param>
internal sealed class ProjectOpening(ShellViewModel shell, Localizer text)
{
	// The user is asked about one project once, whoever wants to close it.
	private readonly HashSet<ProjectId> _closing = [];

	/// <summary>
	/// Opens a project, or brings it to the front when it is open.
	/// </summary>
	/// <param name="fileName">The full path of the project file.</param>
	/// <param name="cancellationToken">Cancels the work.</param>
	/// <returns>The outcome.</returns>
	public async Task<ProjectOutcome> OpenAsync(string fileName, CancellationToken cancellationToken)
	{
		if (GetWindowReason() is { } window)
			return new ProjectOutcome(ProjectOutcomeKind.Refused, window);

		// TombIDE ends when the projects that were open have closed, and one more would hold it up or end without its question.
		if (shell.IsClosingAll || shell.IsEnding)
			return new ProjectOutcome(ProjectOutcomeKind.Refused, text["TombIDE.Shell.Extensions.ProgramCloses"]);

		// Another project in front would hide the page that works.
		if (shell.ActiveSession is null && !shell.StartPage.CanLeave)
			return new ProjectOutcome(ProjectOutcomeKind.Refused, text["TombIDE.Shell.Extensions.PageWorks"]);

		ShellOpenOutcome outcome = await shell.OpenAndStartAsync(fileName, cancellationToken).ConfigureAwait(true);

		if (outcome.Session is not { } session)
			return new ProjectOutcome(ProjectOutcomeKind.Refused, shell.Describe(outcome, fileName));

		// The user can cancel the start, which closes the project.
		if (session.Startup.IsCanceled || !shell.Sessions.Contains(session))
			return new ProjectOutcome(ProjectOutcomeKind.Refused, text.Format("TombIDE.Shell.Extensions.OpenCanceled", session.Name));

		return new ProjectOutcome(outcome.Status == ShellOpenStatus.Opened ? ProjectOutcomeKind.Done : ProjectOutcomeKind.Unchanged)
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
			return new ProjectOutcome(ProjectOutcomeKind.Unchanged);

		await session.WhenStartedAsync(cancellationToken).ConfigureAwait(true);

		if (!shell.Sessions.Contains(session))
			return new ProjectOutcome(ProjectOutcomeKind.Unchanged);

		cancellationToken.ThrowIfCancellationRequested();

		if ((GetWindowReason() ?? GetWorkReason(session)) is { } reason)
			return Refuse(reason);

		_ = _closing.Add(id);

		try
		{
			return await shell.CloseSessionAsync(session).ConfigureAwait(true)
				? new ProjectOutcome(ProjectOutcomeKind.Done)
				: Refuse(text.Format("TombIDE.Shell.Extensions.KeptOpen", session.Name));
		}
		finally
		{
			_ = _closing.Remove(id);
		}

		ProjectOutcome Refuse(string why)
			=> new(ProjectOutcomeKind.Refused, why) { Project = ProjectCopies.Copy(session.Session) };
	}

	/// <summary>
	/// Tells what a project is in the middle of.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns>The reason to wait, or <see langword="null"/> when nothing runs.</returns>
	public string? GetWorkReason(ProjectSessionViewModel session)
	{
		if (session.IsClosing || _closing.Contains(new ProjectId(session.Session.Id)))
			return text.Format("TombIDE.Shell.Extensions.Closing", session.Name);

		return session.GetWork() switch
		{
			SessionWorkKind.Operation => text.Format("TombIDE.Shell.Busy.Message", session.Name, session.BusyTitle),
			SessionWorkKind.LevelBuild => text.Format("TombIDE.Shell.Extensions.Building", session.Name),
			_ => null
		};
	}

	private string? GetWindowReason()
		=> ComponentDispatcher.IsThreadModal ? text["TombIDE.Shell.Extensions.WindowOpen"] : null;
}
