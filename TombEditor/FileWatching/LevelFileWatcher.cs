#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.FileWatching;

/// <summary>
/// Watches the files that the settings of the level of one level session reference (textures, wads, sound catalogs and imported geometry) while the settings ask for files to be
/// reloaded (<see cref="GeneralSettings.ReloadFilesAutomaticallyWhenChanged"/>), loads a changed file again and announces it with <see cref="LevelFileReloadedMessage"/> on the UI
/// thread.
/// </summary>
/// <remarks>
/// It is a service of the level session: the scope of a session makes one, which watches the files of its level from then on, and it ends with the session, which drops a reload
/// that was still on its way. It follows the lists of the settings when new settings are applied (<see cref="LevelSettingsAppliedMessage"/>) and when the level document announces
/// a change of a list that asks for its files to be watched (<see cref="LoadedTexturesChangedMessage.WatchFiles"/> and the like, heard on the channel of the session).
/// </remarks>
public sealed class LevelFileWatcher : IDisposable
{
    private readonly LevelSession _session;
    private readonly IMessenger _messenger;
    private readonly SynchronizationContext? _uiThread;
    private readonly IDisposable _settingSubscription;

    private LevelSettingsWatcher? _watcher;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelFileWatcher"/> class, which watches the files of the level at once when the settings ask for it.
    /// </summary>
    /// <param name="session">The level session, whose level settings name the files.</param>
    /// <param name="settings">The settings, whose switch turns the watching on and off.</param>
    /// <param name="messenger">The messenger of the editor, on which a reload is announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, to which a reload is passed; without one, a reload runs on the thread of the watcher.</param>
    public LevelFileWatcher(LevelSession session, ISettings settings, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _messenger = messenger;
        _uiThread = dispatcher is null ? null : new UiDispatcherContext(dispatcher);

        _messenger.Register<LevelFileWatcher, LevelSettingsAppliedMessage>(this, static (watcher, message) => watcher.FollowAppliedSettings(message));
        _messenger.RegisterInSession<LevelFileWatcher, LoadedTexturesChangedMessage>(this, session, static (watcher, message) => watcher.FollowList(message.WatchFiles));
        _messenger.RegisterInSession<LevelFileWatcher, LoadedWadsChangedMessage>(this, session, static (watcher, message) => watcher.FollowList(message.WatchFiles));
        _messenger.RegisterInSession<LevelFileWatcher, LoadedSoundCatalogsChangedMessage>(this, session, static (watcher, message) => watcher.FollowList(message.WatchFiles));
        _messenger.RegisterInSession<LevelFileWatcher, LoadedImportedGeometriesChangedMessage>(this, session, static (watcher, message) => watcher.FollowList(message.WatchFiles));
        _settingSubscription = settings.Subscribe(GeneralSettings.ReloadFilesAutomaticallyWhenChanged, Switch);
        Switch(settings.Get(GeneralSettings.ReloadFilesAutomaticallyWhenChanged));
    }

    /// <summary>Gets a value that tells whether the files of the level are watched now.</summary>
    public bool IsWatching => _watcher is not null;

    /// <summary>
    /// Ends the watching with the session: no file is watched any more, and a reload that is still on its way is dropped.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _settingSubscription.Dispose();
        _messenger.UnregisterAll(this);
        _watcher?.Dispose();
        _watcher = null;
    }

    private void Switch(bool reloadFiles)
    {
        if (_isDisposed || reloadFiles == (_watcher is not null))
            return;

        if (!reloadFiles)
        {
            _watcher?.Dispose();
            _watcher = null;
            return;
        }

        _watcher = new LevelSettingsWatcher(
            (_, _) => Reloaded(LevelFileKind.Texture),
            (_, _) => Reloaded(LevelFileKind.Wad),
            (_, _) => Reloaded(LevelFileKind.SoundCatalog),
            (_, _) => Reloaded(LevelFileKind.ImportedGeometry),
            _uiThread);
        Watch();
    }

    // Watches the files that the settings of the level name now; does nothing while the settings ask for no reload.
    private void Watch()
        => _watcher?.WatchLevelSettings(_session.Level.Settings);

    private void FollowList(bool watchFiles)
    {
        if (watchFiles)
            Watch();
    }

    private void FollowAppliedSettings(LevelSettingsAppliedMessage message)
    {
        if (ReferenceEquals(message.Current, _session.Level.Settings))
            Watch();
    }

    private void Reloaded(LevelFileKind kind)
    {
        if (!_isDisposed)
            _messenger.Send(new LevelFileReloadedMessage(kind));
    }

    // Passes the reloads of the watcher to the UI thread: a reload is posted, and the update of the settings that the reload of imported geometry needs waits for the UI thread.
    private sealed class UiDispatcherContext(IUiDispatcher dispatcher) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => dispatcher.Post(() => d(state));

        public override void Send(SendOrPostCallback d, object? state)
            => dispatcher.Invoke(() => d(state));
    }
}
