using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Utilities;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Delete Logs and Error Dumps (the old Utilities button "Delete all logs and error dumps from the engine folder"): it finds what the engine record names as logs and dumps, asks once
/// with two buttons (Cancel is the default) and moves the files into the recycle bin, then says in the status bar how many were moved. The legacy command deleted for good, without a question, and
/// ignored every file that it could not delete.
/// </summary>
public sealed class LogCleaningFlow
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the flow.
	/// </summary>
	/// <param name="session">The project whose engine folder is cleaned.</param>
	/// <param name="services">What the pages of the Level Manager need from the application.</param>
	public LogCleaningFlow(ProjectSessionViewModel session, LevelManagerServices services)
	{
		_session = session;
		_services = services;
		_text = services.Text;
	}

	/// <summary>
	/// Finds the logs, asks, and moves them into the recycle bin.
	/// </summary>
	/// <returns>A task that ends when the status bar says what was done.</returns>
	public async Task RunAsync()
	{
		if (RefuseWhileBusy())
			return;

		LogItems items;

		try
		{
			items = await _services.LogCleaner.FindAsync(_session.Session.Project);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The logs of {0} could not be listed.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.LevelManager.Logs.ListFailed", exception.Message));

			return;
		}

		if (items.Count == 0)
		{
			_services.Status.Report(_text["TombIDE.Shell.LevelManager.Logs.None"]);

			return;
		}

		string message = _text.Format(items.Count == 1 ? "TombIDE.Shell.LevelManager.Logs.ConfirmOne" : "TombIDE.Shell.LevelManager.Logs.Confirm", items.Count);

		if (!await _services.Prompts.ConfirmAsync(_text["TombIDE.Shell.LevelManager.Logs.Title"], message, _text["TombIDE.Shell.LevelManager.Logs.ConfirmButton"], _text["TombIDE.Shell.LevelManager.Logs.CancelButton"]) || RefuseWhileBusy())
			return;

		LogCleaningResult result;

		try
		{
			result = await _services.LogCleaner.DeleteAsync(items);
		}
		catch (OperationCanceledException)
		{
			return;
		}

		_services.Status.Report(result.Failed == 0
			? _text.Format(result.Removed == 1 ? "TombIDE.Shell.LevelManager.Logs.DoneOne" : "TombIDE.Shell.LevelManager.Logs.Done", result.Removed)
			: _text.Format("TombIDE.Shell.LevelManager.Logs.DonePartly", result.Removed, result.Failed));
	}

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);
}
