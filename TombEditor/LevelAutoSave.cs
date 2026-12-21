#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.IO;
using System.Threading;
using System.Windows.Threading;
using TombEditor.AutoSave;
using TombEditor.Services;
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
/// (<see cref="ISettings.Subscribe{T}"/>), so another change of the configuration keeps the wait of the timer. It hears the unsaved-change notices of the editor that it is
/// attached to (<see cref="Attach"/>), which also tells whether the level has unsaved changes; with no editor attached it saves nothing.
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
    private ILevelContext? _document;
    private volatile bool _saving;
    private volatile bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelAutoSave"/> class, with its timer stopped until an editor is attached.
    /// </summary>
    /// <param name="sessions">The level session host, whose current level is saved.</param>
    /// <param name="settings">The settings of the autosave.</param>
    /// <param name="messenger">The messenger of the editor, on which each backup is announced.</param>
    public LevelAutoSave(ILevelSessionHost sessions, ISettings settings, IMessenger messenger)
    {
        _sessions = sessions;
        _settings = settings;
        _messenger = messenger;
        _timer.Tick += OnTick;

        // The settings apply when one of the autosave changes; the change notices of the settings run on the UI thread, where the timer is.
        _enabledSubscription = settings.Subscribe(GeneralSettings.AutoSaveEnabled, _ => ApplySettings());
        _intervalSubscription = settings.Subscribe(GeneralSettings.AutoSaveIntervalSeconds, _ => ApplySettings());
    }

    /// <summary>
    /// Attaches the editor whose changes start the timer: the timer starts at each change of its level that leaves unsaved changes, and a backup is written only while its
    /// level has unsaved changes. The editor has opened its first level when it is attached, which starts the timer as a change does.
    /// </summary>
    /// <typeparam name="TEditor">The type of the editor.</typeparam>
    /// <param name="editor">The editor, as the hub of its change notices and as the holder of the unsaved flag of its level.</param>
    /// <returns>A handle that detaches the editor and stops the timer.</returns>
    public IDisposable Attach<TEditor>(TEditor editor) where TEditor : IEditorChanges, ILevelContext
    {
        _document = editor;
        editor.EditorEventRaised += OnEditorEvent;
        ApplySettings();
        LevelChanged();

        return new Attachment(this, editor);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        _document = null;
        _enabledSubscription.Dispose();
        _intervalSubscription.Dispose();
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    private void Detach(IEditorChanges editor)
    {
        editor.EditorEventRaised -= OnEditorEvent;
        _document = null;
        _timer.Stop();
    }

    // The unsaved-change notices are the legacy events of slice J until it sends its message of the unsaved flag (docs/editor-state.md, section 5, step 8).
    private void OnEditorEvent(IEditorEvent change)
    {
        if (change is IEditorEventCausesUnsavedChanges)
            LevelChanged();
    }

    // Applies the interval and the switch of the settings; the timer runs while the level has unsaved changes. Setting the interval starts the wait again.
    private void ApplySettings()
    {
        int seconds = _settings.Get(GeneralSettings.AutoSaveIntervalSeconds);

        _timer.Interval = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMilliseconds(int.MaxValue);
        _timer.IsEnabled = _settings.Get(GeneralSettings.AutoSaveEnabled) && _document is { HasUnsavedChanges: true };
    }

    // Starts the timer, when the settings ask for backups, after a change of the level; a timer that runs keeps its wait.
    private void LevelChanged()
        => _timer.IsEnabled = _settings.Get(GeneralSettings.AutoSaveEnabled);

    private void OnTick(object? sender, EventArgs e)
        => Save();

    private void Save()
    {
        // The values are read here, on the UI thread; the backup is written on a thread of its own.
        Level? level = _sessions.Current?.Level;

        if (!_settings.Get(GeneralSettings.AutoSaveEnabled) || _document is not { HasUnsavedChanges: true } || level is null)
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

    private sealed class Attachment(LevelAutoSave owner, IEditorChanges editor) : IDisposable
    {
        private bool _isDisposed;

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            owner.Detach(editor);
        }
    }
}
