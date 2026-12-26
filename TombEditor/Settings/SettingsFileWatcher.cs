#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.FileWatching;
using TombEditor.Services;

namespace TombEditor.Settings;

/// <summary>
/// Reads the settings files again when they change on disk (an edit by hand, another instance of the editor). The settings raise their notices for what changed,
/// and the editor raises the change of its configuration after them, so that the views that read the settings when that change comes read the new values.
/// </summary>
/// <remarks>
/// The files also change after each write of the editor itself; reading them then changes no setting, and the editor raises nothing, so a write (a slider of the
/// object brush, the place of a closed window) is not followed by a change of the whole configuration.
/// </remarks>
internal sealed class SettingsFileWatcher : IDisposable
{
    private readonly FileSystemWatcherManager _watcher = new();
    private readonly Action<Action> _post;
    private IEditorChanges? _editor;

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
    /// Raises the change of the configuration on the editor after each reload that changed a setting.
    /// </summary>
    /// <param name="editor">The editor.</param>
    public void Attach(IEditorChanges editor)
        => _editor = editor;

    /// <inheritdoc />
    public void Dispose()
    {
        _editor = null;
        _watcher.Dispose();
    }

    private void Reloaded()
        => _post(() => _editor?.ConfigurationChange(updateKeyboardShortcuts: true, updateLayout: true, updateToolbarLayout: true));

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
