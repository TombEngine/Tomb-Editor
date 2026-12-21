#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TombEditor.FileWatching;
using TombEditor.Services;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Gives the parts of the editor that read <see cref="Configuration"/> their values from the settings (<see cref="ISettings"/>): it fills one
/// <see cref="Configuration"/> object when the program starts, applies a change of the settings to it, raises the change of the configuration of the editor
/// after that, saves the object back into the settings files when the editor asks to save it, and reads the files again when they change on disk.
/// </summary>
/// <remarks>
/// <para>
/// The object is the one that <see cref="Editor.Configuration"/> holds for the whole run: a change is applied to its properties, never by a new object. The old XML
/// configuration is neither read nor written here; the settings import it once (<see cref="LegacyConfigurationImporter"/>).
/// </para>
/// <para>
/// The list of recent files stays in the application settings (<c>RecentProjects</c>), where <see cref="Commands.LevelFiles.RecentLevelFiles"/> keeps it; each save
/// copies it into <see cref="UiStateSettings.RecentLevelFiles"/>.
/// </para>
/// </remarks>
internal sealed class ConfigurationSettingsBridge : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly ISettings _settings;
    private readonly ConfigurationSync _sync;
    private readonly FileSystemWatcherManager _watcher = new();
    private IEditorChanges? _editor;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationSettingsBridge"/> class and fills <see cref="Configuration"/> from the settings.
    /// </summary>
    /// <param name="host">The settings of the editor.</param>
    public ConfigurationSettingsBridge(TombEditorSettingsHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        _settings = host.Settings;

        var forwarder = new ConfigurationForwarder(typeof(Configuration));

        foreach (string property in forwarder.MissingProperties)
            s_logger.Warn("The configuration has no property \"" + property + "\" that a setting needs; the setting is not forwarded.");

        Configuration = new Configuration();
        _sync = new ConfigurationSync(_settings, Configuration, forwarder, PostToApplication);
        Configuration.EnsureDefaults();
        _sync.Applied += OnApplied;

        _watcher.UpdateAllFiles([new SettingsFilesWatchedObj(_settings, host.Files.SettingsFiles)]);
    }

    /// <summary>
    /// Gets the configuration that the editor reads.
    /// </summary>
    public Configuration Configuration { get; }

    /// <summary>
    /// Runs an action on the thread of the application, later when the caller is on another thread, at once when there is no application yet or the caller is on
    /// its thread.
    /// </summary>
    /// <param name="action">The action.</param>
    public static void PostToApplication(Action action)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action, DispatcherPriority.Background);
    }

    /// <summary>
    /// Raises the change of the configuration on the editor when the settings change, and saves the configuration when the editor raises a change that asks for a save.
    /// </summary>
    /// <param name="editor">The editor.</param>
    public void Attach(IEditorChanges editor)
    {
        ArgumentNullException.ThrowIfNull(editor);

        Detach();
        _editor = editor;
        _editor.EditorEventRaised += OnEditorEventRaised;
    }

    /// <summary>
    /// Saves the configuration into the settings files: the values that the user changed are written, the values that are back at their default are removed.
    /// A failure is logged; the program goes on with the values it has.
    /// </summary>
    public void Save()
    {
        if (_disposed)
            return;

        try
        {
            ConfigurationSaveResult result = _sync.SaveAsync().GetAwaiter().GetResult();

            foreach (string skipped in result.Skipped)
                s_logger.Warn("A setting of the configuration is not saved: " + skipped);

            if (!result.Result.Succeeded)
                s_logger.Warn("The settings are not saved: " + result.Result.Reason);

            SaveRecentFiles();
        }
        catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            s_logger.Warn(exception, "The settings are not saved.");
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Detach();
        _watcher.Dispose();
        _sync.Applied -= OnApplied;
        _sync.Dispose();
    }

    private void Detach()
    {
        if (_editor is not null)
            _editor.EditorEventRaised -= OnEditorEventRaised;

        _editor = null;
    }

    private void OnApplied(IReadOnlyList<SettingDescriptor> changed)
    {
        Configuration.EnsureDefaults();

        bool toolbar = changed.Contains(UiStateSettings.ToolbarButtons);
        _editor?.ConfigurationChange(updateKeyboardShortcuts: true, updateLayout: true, updateToolbarLayout: toolbar);
    }

    private void OnEditorEventRaised(IEditorEvent editorEvent)
    {
        if (editorEvent is Editor.ConfigurationChangedEvent { Save: true })
            Save();
    }

    private void SaveRecentFiles()
    {
        List<string>? recent = Properties.Settings.Default.RecentProjects;
        IReadOnlyList<string> files = recent is null ? [] : [.. recent.Where(static file => !string.IsNullOrEmpty(file))];

        if (files.SequenceEqual(_settings.Get(UiStateSettings.RecentLevelFiles), StringComparer.Ordinal))
            return;

        SettingsWriteResult result = files.Count == 0
            ? Task.Run(() => _settings.ResetAsync(UiStateSettings.RecentLevelFiles)).GetAwaiter().GetResult()
            : Task.Run(() => _settings.SetAsync(UiStateSettings.RecentLevelFiles, files)).GetAwaiter().GetResult();

        if (!result.Succeeded)
            s_logger.Warn("The recent files are not saved in the settings: " + result.Reason);
    }

    // A change of a settings file on disk (an edit by hand, another instance of the editor) reads the files again; the settings raise their notices for what changed.
    private sealed class SettingsFilesWatchedObj(ISettings settings, IReadOnlyList<string> files) : FileSystemWatcherManager.WatchedObj
    {
        public override IEnumerable<string> Files => files;

        public override IEnumerable<string>? Directories => null;

        public override string Name => "Settings";

        public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other)
            => other is SettingsFilesWatchedObj;

        public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
            => settings.ReloadAsync().GetAwaiter().GetResult();
    }
}
