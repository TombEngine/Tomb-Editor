using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The log of the game in the Project section: the log that the game wrote last, with Open Log, which opens it in the program that the shell associates with it. While the game
/// has written no log, Open Log cannot run and the row says why.
/// </summary>
/// <remarks>
/// The logs are read when the page reads the project, and again when Open Log runs, so it opens the log of the last run even when the game wrote it after the page was read.
/// </remarks>
public sealed class GameLogViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private readonly Localizer _text;
	private GameLogFile? _newest;

	/// <summary>
	/// Creates the row of the log. It has no log until <see cref="RefreshAsync"/> has read the logs.
	/// </summary>
	/// <param name="session">The project that the row is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	public GameLogViewModel(ProjectSessionViewModel session, GameServices services)
	{
		_session = session;
		_services = services;
		_text = services.Text;

		OpenCommand = new AsyncRelayCommand(OpenAsync, () => _newest is not null);
	}

	/// <summary>Gets a value indicating whether the game has written a log.</summary>
	public bool HasLog => _newest is not null;

	/// <summary>Gets the full path of the log that the game wrote last, or an empty text when it wrote none.</summary>
	public string FullPath => _newest?.Path ?? string.Empty;

	/// <summary>Gets the one line that says why Open Log cannot run, or an empty text when the game has written a log.</summary>
	public string NoLogText => HasLog ? string.Empty : _text["TombIDE.Shell.Game.Log.None"];

	/// <summary>Opens the log that the game wrote last.</summary>
	public IAsyncRelayCommand OpenCommand { get; }

	/// <summary>
	/// Reads the logs of the project again.
	/// </summary>
	/// <returns>A task that is complete when the row shows the log that the game wrote last.</returns>
	public async Task RefreshAsync()
		=> Show(await FindNewestAsync());

	private async Task OpenAsync()
	{
		GameLogFile? newest;

		try
		{
			// The game may have written a newer log since the page read the logs, or the logs may have been deleted.
			newest = await FindNewestAsync();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The logs of {0} could not be read.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Game.Log.ReadFailed"]);

			return;
		}

		Show(newest);

		if (newest is null)
		{
			_services.Status.Report(_text["TombIDE.Shell.Game.Log.None"]);

			return;
		}

		try
		{
			_services.Starter.OpenFile(newest.Path);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The log {0} could not be opened.", newest.Path);

			// The text names the file; the reason is in the log of the IDE.
			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Game.Log.OpenFailed", newest.Path));
		}
	}

	// The reader lists the log that was written last first.
	private async Task<GameLogFile?> FindNewestAsync()
	{
		IReadOnlyList<GameLogFile> logs = await _services.Logs.ListAsync(_session.Session.Project);

		return logs.Count > 0 ? logs[0] : null;
	}

	private void Show(GameLogFile? newest)
	{
		_newest = newest;

		OnPropertyChanged(string.Empty);
		OpenCommand.NotifyCanExecuteChanged();
	}
}
