using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Renames a level through the Rename Level dialog: it asks the Scripting Studio of the session what the scripts hold about the level (so that the dialog
/// can offer the rename of the script entries), shows the dialog, renames the level through the project of the session, and asks the studio to rename the entries when the user chose it.
/// </summary>
public sealed class LevelRenameFlow
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly Localizer _text;
	private readonly LevelErrorText _errors;

	/// <summary>
	/// Creates the flow.
	/// </summary>
	/// <param name="session">The project that the level belongs to.</param>
	/// <param name="services">What the pages of the Level Manager need from the application.</param>
	public LevelRenameFlow(ProjectSessionViewModel session, LevelManagerServices services)
	{
		_session = session;
		_services = services;
		_text = services.Text;
		_errors = new LevelErrorText(services.Text);
	}

	/// <summary>
	/// Asks for the new name and renames the level.
	/// </summary>
	/// <param name="level">The level, as the project lists it.</param>
	/// <returns>What the rename did, or <see langword="null"/> when the user canceled, nothing changed, or the rename could not be made (the user was told).</returns>
	public async Task<LevelRenameResult?> RenameAsync(ProjectLevel level)
	{
		if (RefuseWhileBusy())
			return null;

		Project project = _session.Session.Project;
		LevelScriptStatus status = await LevelScriptStatusReader.ReadOrNothingAsync(_session.ScriptRequests, level.Name);
		var dialog = new LevelRenameDialogViewModel(_text, project, level, status);

		if (!await _services.Dialogs.ShowDialogAsync(_session.DialogOwner, dialog, DialogOptions.Default) || RefuseWhileBusy())
			return null;

		LevelRenameResult result;

		try
		{
			result = await _services.Renamer.RenameAsync(() => _session.Session.Project, level, new LevelRenameRequest(dialog.TrimmedName, dialog.RenameFolder, dialog.RenameScriptEntries));
		}
		catch (Exception exception) when (exception is LevelOperationException or IOException or UnauthorizedAccessException or ProjectFileException)
		{
			s_logger.Warn(exception, "The level {0} could not be renamed.", level.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Rename.Level.ErrorFailed", level.Name, _errors.Describe(exception)));

			return null;
		}

		if (!result.ChangesMade)
			return null;

		if (result.ScriptRenameNeeded)
			await RenameScriptEntriesAsync(result);

		_services.Status.Report(_text.Format("TombIDE.Shell.Rename.Level.Done", result.OldName, result.NewName));

		return result;
	}

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

	// The level is renamed and stays so when the studio fails: the user is told, and renames the entries by hand.
	private async Task RenameScriptEntriesAsync(LevelRenameResult result)
	{
		try
		{
			if (!await _session.ScriptRequests.RenameLevelAsync(result.OldName, result.NewName))
				await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Extensions.Levels.ScriptNoPlace", result.OldName));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio could not rename the entries of {0}.", result.OldName);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Rename.Level.ScriptFailed", result.OldName, result.NewName, exception.Message));
		}
	}
}
