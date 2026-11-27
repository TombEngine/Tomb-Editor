using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell.Reload;

/// <summary>
/// Looks for projects that changed on the disk while TombIDE was in the background, when its window comes to the front (plan step 4.7, [SHELL-RELOAD]): the project file of each open project is
/// compared with the project that the session holds, and the user is asked once for each that was edited from outside. The studios are told too, so that their own review of changed documents
/// (the Changed on Disk pane) can open. Projects in the background are reviewed like the one in front.
/// </summary>
/// <remarks>
/// Only an explicit Keep Mine writes the project file. Closing the question (Not Now) changes nothing, and the same edit is not asked about again; an edit after it is.
/// </remarks>
public sealed class ExternalChangeReview
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IShellQuestions _questions;
	private readonly IShellStatus _status;
	private readonly Localizer _text;
	private readonly Dictionary<Guid, ProjectDocument> _postponed = [];

	private bool _isReviewing;

	/// <summary>
	/// Creates the review.
	/// </summary>
	/// <param name="questions">Asks which version to keep.</param>
	/// <param name="status">The status bar, which a project file that is gone is reported to.</param>
	/// <param name="text">The texts.</param>
	public ExternalChangeReview(IShellQuestions questions, IShellStatus status, Localizer text)
	{
		_questions = questions;
		_status = status;
		_text = text;
	}

	/// <summary>
	/// Reviews the open projects. A review that is under way (the question is on the screen, and its closing brings the window to the front again) is not started a second time.
	/// </summary>
	/// <param name="sessions">The open projects.</param>
	/// <returns>A task that ends when every project was looked at.</returns>
	public async Task RunAsync(IEnumerable<ProjectSessionViewModel> sessions)
	{
		if (_isReviewing)
			return;

		_isReviewing = true;

		try
		{
			foreach (ProjectSessionViewModel session in sessions)
			{
				if (session.IsStarting || session.IsClosing || session.Session.IsClosed)
					continue;

				session.Studio?.NotifyWindowActivated();

				await ReviewAsync(session);
			}
		}
		finally
		{
			_isReviewing = false;
		}
	}

	private async Task ReviewAsync(ProjectSessionViewModel session)
	{
		try
		{
			ProjectDiskCheck check = await session.Session.CheckDiskAsync();

			if (check is { Status: ProjectDiskStatus.Changed, Document: { } onDisk })
			{
				// The user said Not Now to this very edit; a later edit of the file is asked about again.
				if (_postponed.TryGetValue(session.Session.Id, out ProjectDocument? postponed) && postponed.Equals(onDisk))
					return;

				_ = _postponed.Remove(session.Session.Id);

				await AskAsync(session, onDisk);
			}
			else
			{
				_ = _postponed.Remove(session.Session.Id);

				if (check.Status == ProjectDiskStatus.Missing)
					_status.Report(_text.Format("TombIDE.Shell.Reload.Missing", Path.GetFileName(session.ProjectFile)));
			}
		}
		catch (ObjectDisposedException)
		{
			// The session closed while it was looked at.
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The project file of {0} could not be compared with the open project.", session.Name);
		}
	}

	private async Task AskAsync(ProjectSessionViewModel session, ProjectDocument onDisk)
	{
		switch (await _questions.AskProjectChangedAsync(session.Name, session.ProjectFile))
		{
			case ProjectChangedChoice.Reload:
				if (await session.Session.ReloadFromDiskAsync())
					_status.Report(_text.Format("TombIDE.Shell.Reload.Reloaded", session.Name));

				break;

			case ProjectChangedChoice.KeepMine:
				await session.Session.KeepOpenProjectAsync();

				_status.Report(_text.Format("TombIDE.Shell.Reload.Kept", session.Name));
				break;

			default:
				_postponed[session.Session.Id] = onDisk;
				break;
		}
	}
}
