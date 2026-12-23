using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Splash screen section of the Game page: the picture of the splash screen with its checks, every setting of <c>splash.xml</c> next to the preview, and Live
/// Preview, which runs the real launcher on what is saved. The settings are saved as they change (debounced, atomically) with "Saved splash.xml" in the status bar, where the old window saved
/// when it closed; Restore Defaults asks nothing and offers Undo.
/// </summary>
public sealed class SplashSectionViewModel : GameSectionViewModel
{
	/// <summary>How long the page waits after the last change of a setting before it writes <c>splash.xml</c>.</summary>
	public static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private readonly GameBusyState _busy;
	private readonly Localizer _text;
	private SplashSettings _settings = SplashSettings.Default;
	private bool _isLoading;
	private IDisposable? _pendingSave;
	private Action? _afterSave;
	private Task _inFlight = Task.CompletedTask;
	private int _failedSaves;
	private IReadOnlyList<SplashChoice<SplashAccent>> _accentChoices = [];
	private SplashFileStatus _fileStatus = SplashFileStatus.Read;
	private NoticeViewModel? _fileNotice;
	private NoticeViewModel? _error;

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="session">The project that the section is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="busy">Whether the page writes something.</param>
	/// <param name="shape">The screen shape of the previews of the page.</param>
	public SplashSectionViewModel(ProjectSessionViewModel session, GameServices services, GameBusyState busy, ScreenShapeSelection shape)
		: base(GameSectionIds.Splash, services.Text, "TombIDE.Shell.Game.Splash.")
	{
		_session = session;
		_services = services;
		_busy = busy;
		_text = services.Text;

		Picture = new ImageSlotViewModel(session, services, busy, shape, SplashPicture.Slot, isSplash: true);
		TopBar = new SplashBarViewModel(_text["TombIDE.Shell.Game.Splash.TopBar"], change => Edit(settings => settings with { TopBar = change(settings.TopBar) }));
		BottomBar = new SplashBarViewModel(_text["TombIDE.Shell.Game.Splash.BottomBar"], change => Edit(settings => settings with { BottomBar = change(settings.BottomBar) }));
		FlowChoices =
		[
			.. Enum.GetValues<SplashGradientFlow>().Select(flow => new SplashChoice<SplashGradientFlow>(flow, _text["TombIDE.Shell.Game.Splash.Flow." + flow]))
		];

		RestoreDefaultsCommand = new RelayCommand(RestoreDefaults, () => _busy.IsIdle && HasLauncher && CanEditSettings);
		LivePreviewCommand = new AsyncRelayCommand(LivePreviewAsync, CanLivePreview);

		Picture.Changed += (_, _) =>
		{
			OnPropertyChanged(nameof(AreBarsEnabled));
			OnPropertyChanged(nameof(AreBarsEditable));
			OnPropertyChanged(nameof(HasPicture));
			OnPropertyChanged(nameof(LivePreviewTooltip));
			LivePreviewCommand.NotifyCanExecuteChanged();
			NotifyProblemsChanged();
		};

		busy.Changed += (_, _) =>
		{
			RestoreDefaultsCommand.NotifyCanExecuteChanged();
			LivePreviewCommand.NotifyCanExecuteChanged();
		};

		_accentChoices = [.. SplashSettings.OfferedAccents.Select(accent => new SplashChoice<SplashAccent>(accent, _text["TombIDE.Shell.Game.Splash.Accent." + accent]))];
		ApplySettingsToViewModels();
	}

	/// <summary>Gets the picture of the splash screen: its preview, its checks and its actions.</summary>
	public ImageSlotViewModel Picture { get; }

	/// <summary>Gets the bar at the top.</summary>
	public SplashBarViewModel TopBar { get; }

	/// <summary>Gets the bar at the bottom.</summary>
	public SplashBarViewModel BottomBar { get; }

	/// <summary>Gets the directions of a gradient, with their texts.</summary>
	public IReadOnlyList<SplashChoice<SplashGradientFlow>> FlowChoices { get; }

	/// <summary>Gets the window accents that the page offers, and the accent that the file has when it is another one.</summary>
	public IReadOnlyList<SplashChoice<SplashAccent>> AccentChoices => _accentChoices;

	/// <summary>Gets a value indicating whether the project has a launcher, which shows a splash screen; the legacy structure has none.</summary>
	public bool HasLauncher => SplashPicture.IsSupported(_session.Session.Project);

	/// <summary>Gets the line that says why the project has no splash screen, or an empty text.</summary>
	public string NoLauncherText => HasLauncher ? string.Empty : _text["TombIDE.Shell.Game.Legacy"];

	/// <summary>Gets a value indicating whether the project has a splash picture.</summary>
	public bool HasPicture => Picture.HasPicture;

	/// <summary>Gets a value indicating whether the bars show: they are drawn around a picture.</summary>
	public bool AreBarsEnabled => Picture.HasPicture;

	/// <summary>
	/// Gets a value indicating whether the settings can be changed: <c>splash.xml</c> is a settings file, or it is not there. A file that cannot be read or is not a settings file is left as it
	/// is, so the controls are disabled and the notice says why.
	/// </summary>
	public bool CanEditSettings => _fileStatus is SplashFileStatus.Read or SplashFileStatus.Missing;

	/// <summary>Gets a value indicating whether the controls of the bars are usable: the bars show around a picture, and the file can be written.</summary>
	public bool AreBarsEditable => AreBarsEnabled && CanEditSettings;

	/// <summary>Gets the settings of the splash screen as they are now, which the preview draws.</summary>
	public SplashSettings Settings => _settings;

	/// <summary>Gets or sets the color of the text.</summary>
	public SplashColor FontColor
	{
		get => _settings.FontColor;
		set => Edit(settings => settings with { FontColor = value });
	}

	/// <summary>Gets or sets the accent of the window.</summary>
	public SplashAccent Accent
	{
		get => _settings.WindowAccent;
		set => Edit(settings => settings with { WindowAccent = value });
	}

	/// <summary>Gets or sets how long the splash screen is shown, in seconds with one decimal, from 1.0 to 5.0. The file keeps milliseconds.</summary>
	public double DisplayTimeSeconds
	{
		get => _settings.DisplayTimeMilliseconds / 1000.0;
		set => Edit(settings => settings with { DisplayTimeMilliseconds = (int)Math.Round(value * 1000.0) });
	}

	/// <summary>Gets the notice of the section, which says that <c>splash.xml</c> could not be written, or that it cannot be read and so is not changed; <see langword="null"/> when there is none.</summary>
	public NoticeViewModel? Notice => _error ?? _fileNotice;

	/// <summary>Gets the tooltip of Live Preview: what it does, or why it cannot run.</summary>
	public string LivePreviewTooltip
	{
		get
		{
			if (!HasLauncher)
				return _text["TombIDE.Shell.Game.Splash.LivePreview.NoLauncher"];

			if (!Picture.HasPicture)
				return _text["TombIDE.Shell.Game.Splash.LivePreview.NoPicture"];

			SplashPreviewDecision decision = _services.Launcher.EvaluateSplashPreview(_session.Session.Project);

			return _text["TombIDE.Shell.Game.Splash.LivePreview." + decision.Status];
		}
	}

	/// <summary>Writes the settings that a new project has and offers Undo.</summary>
	public IRelayCommand RestoreDefaultsCommand { get; }

	/// <summary>Runs the launcher with <c>-p</c>, which shows the splash screen as it is saved: the settings that wait to be written are written first.</summary>
	public IAsyncRelayCommand LivePreviewCommand { get; }

	/// <inheritdoc/>
	public override IReadOnlyList<GameProblem> Problems => Picture.Problems;

	/// <summary>Gets a value indicating whether a change of the settings waits to be written.</summary>
	public bool HasPendingSave => _pendingSave is not null;

	/// <summary>
	/// Reads <c>splash.xml</c> and the picture again. Settings that the user changed a moment ago and that are not written yet are kept.
	/// </summary>
	/// <returns>A task that is complete when the section shows what the project has.</returns>
	public async Task RefreshAsync()
	{
		// A write that is under way holds newer settings than the file does (leaving the page starts one, and coming back starts this): the read waits for it.
		await _inFlight.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

		if (HasLauncher && _pendingSave is null)
		{
			try
			{
				SplashSettingsRead read = await _services.Splash.ReadAsync(() => _session.Session.Project);

				_settings = read.Settings;

				ApplyFileStatus(read.Status);
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				// The refresh of one section never stops the refresh of the others.
				s_logger.Error(exception, "splash.xml of {0} could not be read.", _session.Name);

				ApplyFileStatus(SplashFileStatus.Unreadable);
			}
		}

		_accentChoices = [.. _settings.AllowedAccents.Select(accent => new SplashChoice<SplashAccent>(accent, _text["TombIDE.Shell.Game.Splash.Accent." + accent]))];

		ApplySettingsToViewModels();

		if (HasLauncher)
			await Picture.RefreshAsync();

		OnPropertyChanged(string.Empty);
		RestoreDefaultsCommand.NotifyCanExecuteChanged();
		LivePreviewCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Writes the settings that wait to be written, now, and waits for a write that is under way. Whoever is about to read the file, or to let go of the project, calls it: Live Preview,
	/// Launch Game, leaving the page and closing the project.
	/// </summary>
	/// <returns>A task that is complete when the settings are written.</returns>
	public async Task FlushAsync()
	{
		if (_pendingSave is not null)
		{
			_pendingSave.Dispose();
			_pendingSave = null;

			// The message belongs to the save that is made now; a change that comes while it is under way sets its own.
			Action? after = _afterSave;

			_afterSave = null;
			_inFlight = SaveAfterAsync(_inFlight, after);
		}

		await _inFlight;
	}

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

	private bool CanLivePreview()
		=> _busy.IsIdle && HasLauncher && Picture.HasPicture && _services.Launcher.EvaluateSplashPreview(_session.Session.Project).Status == SplashPreviewStatus.Ready;

	private async Task LivePreviewAsync()
	{
		if (RefuseWhileBusy())
			return;

		// The launcher reads the file: what the user changed a moment ago has to be in it. A write that failed shows the notice, and the preview would show the old file.
		int failedBefore = _failedSaves;

		await FlushAsync();

		if (_failedSaves != failedBefore)
			return;

		try
		{
			_ = _services.Launcher.StartSplashPreview(_session.Session.Project);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The splash preview of {0} could not be started.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Game.Splash.LivePreview.Failed"]);
		}
	}

	// A change of a setting: the settings are kept in range, the controls show them, and the file is written after the last change of a series.
	private void Edit(Func<SplashSettings, SplashSettings> change)
	{
		if (_isLoading || !CanEditSettings)
			return;

		SplashSettings next = change(_settings).Clamped();

		// A change that is refused is put back in the controls, as one that changes nothing is.
		if (next == _settings || RefuseWhileBusy())
		{
			ApplySettingsToViewModels();

			return;
		}

		_settings = next;

		ApplySettingsToViewModels();
		ScheduleSave();
	}

	// The message that the status bar shows when the file is written: "Saved splash.xml", or the message of the change that asked for the write (Restore Defaults, with its Undo), which the plain message would replace.
	private void ScheduleSave(Action? afterSave = null)
	{
		_afterSave = afterSave;
		_pendingSave?.Dispose();
		_pendingSave = _services.Dispatcher.Schedule(SaveDelay, () => _ = FlushAsync());

		OnPropertyChanged(nameof(HasPendingSave));
	}

	// A write that follows the one before it, so that the writes of one page are in the order of the changes and a flush can wait for the last of them.
	private async Task SaveAfterAsync(Task previous, Action? after)
	{
		// A save that was cancelled or failed has told its own caller; it does not stop the saves that follow it.
		await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
		await SaveAsync(after);
	}

	private async Task SaveAsync(Action? after)
	{
		OnPropertyChanged(nameof(HasPendingSave));

		SplashSettings settings = _settings;

		try
		{
			SplashWriteResult result = await _services.Splash.WriteAsync(() => _session.Session.Project, settings);

			if (result == SplashWriteResult.Refused)
				await FailRefusedSaveAsync();
			else
			{
				_error = null;

				if (after is not null)
					after();
				else if (result == SplashWriteResult.Written)
					_services.Status.Report(_text["TombIDE.Shell.Game.Splash.Saved"]);
				else
					await CheckFileStatusAsync();
			}
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// A write that failed has no message to report afterwards (the Undo of Restore Defaults waits for a write that did not happen); the settings stay as the user has them, and the notice says so.
			_failedSaves++;

			if (exception is IOException or UnauthorizedAccessException)
				s_logger.Warn(exception, "splash.xml of {0} could not be written.", _session.Name);
			else
				s_logger.Error(exception, "splash.xml of {0} could not be written.", _session.Name);

			_error = CreateSaveFailedNotice();
		}

		OnPropertyChanged(nameof(Notice));
	}

	// The store refused the write: the file cannot be read, or is not a settings file, and the settings are not saved. That is a failure like a write that threw, and the file status says why.
	private async Task FailRefusedSaveAsync()
	{
		_failedSaves++;
		_error = null;

		await CheckFileStatusAsync();

		// The file was mended between the refusal and the look at it: nothing says why the write did not happen, so the notice of a failed write does.
		if (CanEditSettings)
			_error = CreateSaveFailedNotice();
	}

	private NoticeViewModel CreateSaveFailedNotice()
		=> new(NoticeSeverity.Error, _text["TombIDE.Shell.Game.Splash.SaveFailed"]) { AutomationId = "SplashNotice" };

	// The store refused a write, or had nothing to write: the file may have become one that cannot be written since it was read, and then the controls say so.
	private async Task CheckFileStatusAsync()
	{
		try
		{
			SplashSettingsRead read = await _services.Splash.ReadAsync(() => _session.Session.Project);

			if (!read.CanWrite && read.Status != _fileStatus)
			{
				ApplyFileStatus(read.Status);

				OnPropertyChanged(string.Empty);
				RestoreDefaultsCommand.NotifyCanExecuteChanged();
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "splash.xml of {0} could not be read.", _session.Name);
		}
	}

	// What the file is like decides whether the settings can be changed; a file that cannot be written over gets a notice that says why.
	private void ApplyFileStatus(SplashFileStatus status)
	{
		_fileStatus = status;
		_fileNotice = status switch
		{
			SplashFileStatus.Unreadable => new NoticeViewModel(NoticeSeverity.Error, _text["TombIDE.Shell.Game.Splash.FileUnreadable"]) { AutomationId = "SplashFileNotice" },
			SplashFileStatus.Invalid => new NoticeViewModel(NoticeSeverity.Error, _text["TombIDE.Shell.Game.Splash.FileInvalid"]) { AutomationId = "SplashFileNotice" },
			_ => null
		};
	}

	private void RestoreDefaults()
	{
		SplashSettings before = _settings;

		if (before == SplashSettings.Default || !CanEditSettings || RefuseWhileBusy())
			return;

		_settings = SplashSettings.Default;

		ApplySettingsToViewModels();
		ScheduleSave(() => UndoOffer.Report(_services, _session, _busy, _text["TombIDE.Shell.Game.Splash.Restored"], () =>
		{
			_settings = before;

			ApplySettingsToViewModels();
			ScheduleSave(() => _services.Status.Report(_text.Format("TombIDE.Shell.Game.Undone", _text["TombIDE.Shell.Game.Splash.Settings"])));
		}));
	}

	private void ApplySettingsToViewModels()
	{
		_isLoading = true;

		try
		{
			TopBar.Load(_settings.TopBar);
			BottomBar.Load(_settings.BottomBar);
		}
		finally
		{
			_isLoading = false;
		}

		OnPropertyChanged(nameof(Settings));
		OnPropertyChanged(nameof(FontColor));
		OnPropertyChanged(nameof(Accent));
		OnPropertyChanged(nameof(DisplayTimeSeconds));
	}
}
