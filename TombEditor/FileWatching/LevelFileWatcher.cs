#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.FileWatching;

/// <summary>
/// Watches the files that the settings of the level of one level session reference (textures, wads, sound catalogs and imported geometry) while the settings ask for files to be
/// reloaded (<see cref="GeneralSettings.ReloadFilesAutomaticallyWhenChanged"/>), loads a changed file again and announces the change of its list through the level document on
/// the UI thread.
/// </summary>
/// <remarks>
/// It is a service of the level session: the scope of a session makes one, which watches the files of its level from then on, and it ends with the session, which drops a reload
/// that was still on its way. It follows the lists of the settings when new settings are applied (<see cref="LevelSettingsAppliedMessage"/>) and when the level document announces
/// a change of a list that asks for its files to be watched (<see cref="LoadedTexturesChangedMessage.WatchFiles"/> and the like), both heard on the channel of the session.
/// </remarks>
public sealed class LevelFileWatcher : IDisposable
{
    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly IMessenger _messenger;
    private readonly Action<Action>? _post;
    private readonly IDisposable _settingSubscription;

    private LevelSettingsWatcher? _watcher;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelFileWatcher"/> class, which watches the files of the level at once when the settings ask for it.
    /// </summary>
    /// <param name="session">The level session, whose level settings name the files.</param>
    /// <param name="document">The level document of the session, which announces a reload as a change of the level.</param>
    /// <param name="settings">The settings, whose switch turns the watching on and off.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the lists of files are heard.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, to which a reload is passed; without one, a reload runs on the thread of the watcher.</param>
    public LevelFileWatcher(LevelSession session, ILevelDocument document, ISettings settings, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _document = document;
        _messenger = messenger;
        _post = dispatcher is null ? null : action => dispatcher.Post(action);

        _messenger.RegisterInSession<LevelFileWatcher, LevelSettingsAppliedMessage>(this, session, static (watcher, message) => watcher.FollowAppliedSettings(message));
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
            (_, _) => Announce(new LoadedTexturesChangedMessage(TextureToSelect: null, WatchFiles: false)),
            (_, _) => Announce(new LoadedWadsChangedMessage(WatchFiles: false)),
            (_, _) => Announce(new LoadedSoundCatalogsChangedMessage(WatchFiles: false)),
            (_, _) => Announce(new LoadedImportedGeometriesChangedMessage(WatchFiles: true)), // The model may name other textures now.
            _post);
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

    private void Announce<TChange>(TChange change) where TChange : class, ILevelChange
    {
        if (!_isDisposed)
            _document.Announce(change);
    }
}
