#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.FileWatching;

namespace TombEditor.Settings;

/// <summary>
/// Reads the settings files again when they change on disk (an edit by hand, another instance of the editor). The settings raise their notices for what changed,
/// and the change of the whole configuration is announced after them, so that the views that read the settings when that change comes read the new values.
/// </summary>
/// <remarks>
/// The files also change after each write of the editor itself; reading them then changes no setting, and nothing is announced, so a write (a slider of the
/// object brush, the place of a closed window) is not followed by a change of the whole configuration.
/// </remarks>
internal sealed class SettingsFileWatcher : IDisposable
{
    private readonly FileSystemWatcherManager _watcher = new();
    private readonly Action<Action> _post;
    private ISettingsAnnouncer? _announcer;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsFileWatcher"/> class and starts to watch the files.
    /// </summary>
    /// <param name="host">The settings of the editor.</param>
    /// <param name="files">The files of the settings.</param>
    /// <param name="post">Runs an action on the thread of the application, after the notices that the settings posted there before it.</param>
    public SettingsFileWatcher(TombEditorSettingsHost host, TombEditorSettingsFiles files, Action<Action> post)
    {
        _post = post;
        _watcher.UpdateAllFiles([new SettingsFilesWatchedObj(host, files.SettingsFiles, this)]);
    }

    /// <summary>
    /// Announces the change of the configuration after each reload that changed a setting, from now on. The files are watched before the services of the program exist.
    /// </summary>
    /// <param name="announcer">Announces that settings were applied as a whole.</param>
    public void Attach(ISettingsAnnouncer announcer)
        => _announcer = announcer;

    /// <inheritdoc />
    public void Dispose()
    {
        _announcer = null;
        _watcher.Dispose();
    }

    private void Reloaded()
        => _post(() => _announcer?.AnnounceApplied(updateKeyboardShortcuts: true, updateLayout: true, updateToolbarLayout: true));

    private sealed class SettingsFilesWatchedObj(TombEditorSettingsHost host, IReadOnlyList<string> files, SettingsFileWatcher owner) : FileSystemWatcherManager.WatchedObj
    {
        public override IEnumerable<string> Files => files;

        public override IEnumerable<string>? Directories => null;

        public override string Name => "Settings";

        public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other)
            => other is SettingsFilesWatchedObj;

        public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
        {
            if (host.ReloadAsync().GetAwaiter().GetResult())
                owner.Reloaded();
        }
    }
}
