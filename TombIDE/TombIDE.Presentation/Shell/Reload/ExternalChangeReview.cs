using Nickelony.Toolkit.Dialogs;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell.Reload;

/// <summary>
/// Looks for projects that changed on the disk while TombIDE was in the background, when its window comes to the front (plan step 4.7, [SHELL-RELOAD]): the project file of each open project is
/// compared with the project that the session holds, and the user is asked once for each that was edited from outside. The studios are told too, so that their own review of changed documents
/// (the Changed on Disk pane) can open. Projects in the background are reviewed like the one in front.
/// </summary>
public sealed class ExternalChangeReview
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IDialogService _dialogs;
	private readonly IShellStatus _status;
	private readonly ILocalizer _text;

	private bool _isReviewing;

	/// <summary>
	/// Creates the review.
	/// </summary>
	/// <param name="dialogs">Shows the question.</param>
	/// <param name="status">The status bar, which a project file that is gone is reported to.</param>
	/// <param name="text">The texts.</param>
	public ExternalChangeReview(IDialogService dialogs, IShellStatus status, ILocalizer text)
	{
		_dialogs = dialogs;
		_status = status;
		_text = text;
	}

	/// <summary>
	/// Reviews the open projects. A review that is under way (the question is on the screen, and its closing brings the window to the front again) is not started a second time.
	/// </summary>
	/// <param name="owner">The owner of the question.</param>
	/// <param name="sessions">The open projects.</param>
	/// <returns>A task that ends when every project was looked at.</returns>
	public async Task RunAsync(INotifyPropertyChanged owner, IEnumerable<ProjectSessionViewModel> sessions)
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

				await ReviewAsync(owner, session);
			}
		}
		finally
		{
			_isReviewing = false;
		}
	}

	private async Task ReviewAsync(INotifyPropertyChanged owner, ProjectSessionViewModel session)
	{
		try
		{
			ProjectDiskCheck check = await session.Session.CheckDiskAsync();

			switch (check.Status)
			{
				case ProjectDiskStatus.Changed:
					await AskAsync(owner, session);
					break;

				case ProjectDiskStatus.Missing:
					_status.Report(_text.Format("Shell.Reload.Missing", Path.GetFileName(session.ProjectFile)));
					break;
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

	private async Task AskAsync(INotifyPropertyChanged owner, ProjectSessionViewModel session)
	{
		bool reload = await _dialogs.ShowDialogAsync(owner, new ReloadProjectViewModel(session.Name, session.ProjectFile, _text), DialogOptions.Default);

		if (reload)
		{
			if (await session.Session.ReloadFromDiskAsync())
				_status.Report(_text.Format("Shell.Reload.Reloaded", session.Name));
		}
		else
		{
			await session.Session.KeepOpenProjectAsync();

			_status.Report(_text.Format("Shell.Reload.Kept", session.Name));
		}
	}
}
