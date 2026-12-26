#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.IO;
using System.Threading;
using System.Windows.Threading;
using TombEditor.AutoSave;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor;

/// <summary>
/// Saves a backup of the level of the current level session at the interval of the settings (<see cref="GeneralSettings.AutoSaveEnabled"/>,
/// <see cref="GeneralSettings.AutoSaveIntervalSeconds"/>) while it has unsaved changes (<see cref="AutoSaveBackups"/>), and announces each backup with
/// <see cref="AutoSaveCompletedMessage"/>. One for the program: the timer outlives a level and saves the level that is open when it fires.
/// </summary>
/// <remarks>
/// The timer runs on the UI thread that made the service, and each backup is written on a thread of its own. The service follows the two settings of the autosave
/// (<see cref="ISettings.Subscribe{T}"/>), so another change of the configuration keeps the wait of the timer. The timer starts when the program starts the service
/// (<see cref="Start"/>) and when the level gets unsaved changes (<see cref="UnsavedChangesChangedMessage"/>); a timer that runs keeps its wait. The unsaved flag is the one of
/// the level document of the current level session (<see cref="ILevelDocument.HasUnsavedChanges"/>).
/// </remarks>
internal sealed class LevelAutoSave : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly ILevelSessionHost _sessions;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly IDisposable _enabledSubscription;
    private readonly IDisposable _intervalSubscription;
    private volatile bool _saving;
    private volatile bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelAutoSave"/> class, with its timer stopped until the program starts it or the level gets unsaved changes.
    /// </summary>
    /// <param name="sessions">The level session host, whose current level is saved.</param>
    /// <param name="settings">The settings of the autosave.</param>
    /// <param name="messenger">The messenger of the program, on which the unsaved changes of the level are heard and each backup is announced.</param>
    public LevelAutoSave(ILevelSessionHost sessions, ISettings settings, IMessenger messenger)
    {
        _sessions = sessions;
        _settings = settings;
        _messenger = messenger;
        _timer.Tick += OnTick;

        // The settings apply when one of the autosave changes; the change notices of the settings run on the UI thread, where the timer is.
        _enabledSubscription = settings.Subscribe(GeneralSettings.AutoSaveEnabled, _ => ApplySettings());
        _intervalSubscription = settings.Subscribe(GeneralSettings.AutoSaveIntervalSeconds, _ => ApplySettings());

        _messenger.Register<LevelAutoSave, UnsavedChangesChangedMessage>(this, static (autoSave, message) =>
        {
            if (message.Current)
                autoSave.LevelChanged();
        });
    }

    /// <summary>
    /// Applies the settings and starts the timer, as a change of the level does. The program starts the service on the UI thread once the first level is open.
    /// </summary>
    public void Start()
    {
        ApplySettings();
        LevelChanged();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
        _enabledSubscription.Dispose();
        _intervalSubscription.Dispose();
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    // Whether the level of the current session has unsaved changes, read from its document on the UI thread.
    private bool LevelHasUnsavedChanges
        => _sessions.Current?.Services.GetRequiredService<ILevelDocument>().HasUnsavedChanges ?? false;

    // Applies the interval and the switch of the settings; the timer runs while the level has unsaved changes. Setting the interval starts the wait again.
    private void ApplySettings()
    {
        int seconds = _settings.Get(GeneralSettings.AutoSaveIntervalSeconds);

        _timer.Interval = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMilliseconds(int.MaxValue);
        _timer.IsEnabled = _settings.Get(GeneralSettings.AutoSaveEnabled) && LevelHasUnsavedChanges;
    }

    // Starts the timer, when the settings ask for backups, after the level got unsaved changes; a timer that runs keeps its wait.
    private void LevelChanged()
        => _timer.IsEnabled = _settings.Get(GeneralSettings.AutoSaveEnabled);

    private void OnTick(object? sender, EventArgs e)
        => Save();

    private void Save()
    {
        // The values are read here, on the UI thread; the backup is written on a thread of its own.
        Level? level = _sessions.Current?.Level;

        if (!_settings.Get(GeneralSettings.AutoSaveEnabled) || !LevelHasUnsavedChanges || level is null)
            return;

        AutoSaveOptions options = AutoSaveOptions.Read(_settings);
        string untitledFolder = Path.Combine(SuiteUserData.GetToolFolder(SuiteUserData.TombEditor), "Autosave");
        Dispatcher dispatcher = _timer.Dispatcher;

        var thread = new Thread(() =>
        {
            if (_saving)
                return;

            try
            {
                _saving = true;

                DateTime now = DateTime.Now;
                string fileName = AutoSaveBackups.Write(level, untitledFolder, options, now);

                Announce(dispatcher, new AutoSaveCompletedMessage(fileName, now, null));
            }
            catch (Exception exception)
            {
                s_logger.Error(exception, "Auto save failed!");
                Announce(dispatcher, new AutoSaveCompletedMessage(string.Empty, DateTime.Now, exception));
            }
            finally
            {
                _saving = false;
            }
        });

        thread.Start();
    }

    // The thread of the backup waits until the recipients on the UI thread heard of it.
    private void Announce(Dispatcher dispatcher, AutoSaveCompletedMessage message)
    {
        dispatcher.Invoke(() =>
        {
            if (!_isDisposed)
                _messenger.Send(message);
        });
    }
}
