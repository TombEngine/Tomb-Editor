using CommunityToolkit.Mvvm.ComponentModel;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombIDE.Core.Updates;

namespace TombIDE.Presentation.Shell.Updates;

/// <summary>
/// The central check for updates of the suite. It shares one check between the automatic one and the Check for Updates command, so two checks never run at once, remembers the update that the
/// last check found for the title bar, and runs the automatic check: once a few seconds after the shell was shown and then every 12 hours, for as long as the setting
/// <see cref="IdeSettings.CheckForUpdatesAutomatically"/> is on. The automatic check is silent: only an update that is available shows (<see cref="Available"/>), and a check that failed is logged by the updater.
/// </summary>
public sealed class AppUpdateMonitor : ObservableObject, IDisposable
{
	/// <summary>The wait after <see cref="Start"/> before the first automatic check, so that it never competes with the start of the shell.</summary>
	public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(8.0);

	/// <summary>The time between two automatic checks.</summary>
	public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(12.0);

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IAppUpdater _updater;
	private readonly IIdeSettingsStore _settings;
	private readonly TimeProvider _time;
	private readonly CancellationTokenSource _stop = new();
	private readonly object _gate = new();

	private Task<AppUpdateCheck>? _check;
	private Task? _schedule;
	private AppUpdateCheck? _available;

	/// <summary>
	/// Creates the monitor.
	/// </summary>
	/// <param name="updater">Checks for updates of the suite.</param>
	/// <param name="settings">The settings of the IDE, which hold the choice to check automatically.</param>
	/// <param name="time">The clock that the wait between two automatic checks runs on.</param>
	public AppUpdateMonitor(IAppUpdater updater, IIdeSettingsStore settings, TimeProvider time)
	{
		_updater = updater;
		_settings = settings;
		_time = time;
	}

	/// <summary>Gets what the last check found when it found an update, or <see langword="null"/> when no update is known (a check that failed leaves it as it was).</summary>
	public AppUpdateCheck? Available
	{
		get => _available;
		private set => SetProperty(ref _available, value);
	}

	/// <summary>Gets or sets a value indicating whether an update is being installed or asked for: the automatic check waits, because a new check would replace the update that the installation works on.</summary>
	public bool IsBusy { get; set; }

	/// <summary>
	/// Checks for an update, or joins the check that is running. The result is remembered for <see cref="Available"/>.
	/// </summary>
	/// <returns>What the check found.</returns>
	/// <exception cref="Exception">The updater could not make the check; every caller that waits for the check gets it.</exception>
	public Task<AppUpdateCheck> CheckAsync()
	{
		// The gate covers the start of the check and the remembering of it, so that a caller on another thread joins it instead of starting a second one.
		lock (_gate)
		{
			if (_check is not { IsCompleted: false } running)
			{
				running = RunCheckAsync();
				_check = running;
			}

			return running;
		}
	}

	/// <summary>
	/// Starts the automatic checks. It returns at once, and does nothing when they are started already.
	/// </summary>
	public void Start()
		=> _schedule ??= RunScheduleAsync(_stop.Token);

	/// <inheritdoc/>
	public void Dispose()
		=> _stop.Cancel();

	private async Task<AppUpdateCheck> RunCheckAsync()
	{
		AppUpdateCheck check = await _updater.CheckAsync(_stop.Token);

		// A failed check says nothing about an update that was found before: the feed may only be out of reach now.
		if (check.State is AppUpdateState.Available)
			Available = check;
		else if (check.State is not AppUpdateState.Failed)
			Available = null;

		return check;
	}

	private async Task RunScheduleAsync(CancellationToken cancellationToken)
	{
		TimeSpan wait = FirstCheckDelay;

		try
		{
			while (true)
			{
				await Task.Delay(wait, _time, cancellationToken);
				await CheckAutomaticallyAsync(cancellationToken);

				wait = CheckInterval;
			}
		}
		catch (OperationCanceledException)
		{
			// The monitor was disposed.
		}
	}

	private async Task CheckAutomaticallyAsync(CancellationToken cancellationToken)
	{
		if (IsBusy)
			return;

		try
		{
			// The setting is read at each turn, so that a change in the Options window is honored without a restart.
			if (!(await _settings.LoadAsync(cancellationToken)).CheckForUpdatesAutomatically)
				return;

			// An install may have started while the settings were read: its check must not be replaced.
			if (IsBusy)
				return;

			// A failed check is logged by the updater, and shows nothing.
			await CheckAsync();
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			// The check is a background task of the shell: a failure of the updater is logged and never shown, and the next turn tries again.
			s_logger.Warn(exception, "The automatic check for updates failed.");
		}
	}
}
