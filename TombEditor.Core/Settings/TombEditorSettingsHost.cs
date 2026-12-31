using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// The settings of Tomb Editor for the whole program: the declarations of every setting, the settings file and the UI state file behind one store, and the typed
/// access (<see cref="ISettings"/>), started with the one import of the old configuration.
/// </summary>
/// <remarks>
/// <para>
/// The settings belong to the program, not to a level: one host serves every level that is opened. The user settings and the theme colours are in
/// <see cref="TombEditorSettingsFiles.SettingsFile"/>, the UI state in <see cref="TombEditorSettingsFiles.StateFile"/> (<see cref="RoutedSettingsStore"/>).
/// </para>
/// <para>
/// A write is in force when it returns, and its change notices have run when it was made on the UI thread; the files are written behind it
/// (<see cref="WriteBehindSettingsStore"/>), and <see cref="FlushAsync"/> waits for them, which the program does before it exits. A read is remembered until a setting
/// changes (<see cref="CachedSettings"/>), so the 3D view reads a setting on every frame at no cost.
/// </para>
/// <para>
/// <see cref="StartAsync"/> reads the files and imports the old configuration before the typed access is handed out, so the first read already sees the values of the
/// user. The change notices of <see cref="ISettings"/> run where the <c>post</c> hook puts them (the UI thread of the program), and <see cref="Changed"/> follows the
/// notices of one change. A change of a file on disk is read when <see cref="ReloadAsync"/> is called, which the program does when it sees the file change.
/// </para>
/// </remarks>
public sealed class TombEditorSettingsHost : IDisposable
{
    private readonly SettingsService _service;
    private readonly CachedSettings _settings;
    private readonly WriteBehindSettingsStore? _store;
    private readonly ChangeBatch _batch;

    private TombEditorSettingsHost(TombEditorSettingsFiles? files, SettingsRegistry registry, SettingsService service, WriteBehindSettingsStore? store, ChangeBatch batch, LegacyImportResult import)
    {
        Files = files;
        Registry = registry;
        _service = service;
        _store = store;
        _batch = batch;
        Import = import;

        // The cache listens first, so it has forgotten the old values before any other handler of a change reads them.
        _settings = new CachedSettings(service);
        _batch.Attach(service, this);
    }

    /// <summary>
    /// Raised once for each change of the settings (one write, one batch, one reload), after the notices of every setting that it changed.
    /// </summary>
    public event EventHandler<SettingsBatchEventArgs>? Changed;

    /// <summary>
    /// Gets the files of the settings, or <see langword="null"/> for settings that live in memory only (<see cref="CreateInMemory"/>).
    /// </summary>
    public TombEditorSettingsFiles? Files { get; }

    /// <summary>
    /// Gets the declarations of every setting of the editor.
    /// </summary>
    public ISettingsRegistry Registry { get; }

    /// <summary>
    /// Gets the typed access to the settings.
    /// </summary>
    public ISettings Settings => _settings;

    /// <summary>
    /// Gets what the import of the old configuration did at the start.
    /// </summary>
    public LegacyImportResult Import { get; }

    /// <summary>
    /// Reads the settings and imports the old configuration once, off the thread of the caller.
    /// </summary>
    /// <param name="files">The files of the settings.</param>
    /// <param name="resolveTheme">Turns the theme elements of the old configuration into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <param name="loggers">The loggers, or <see langword="null"/> for none.</param>
    /// <param name="post">Runs a change notice on the UI thread, or <see langword="null"/> to notify on the thread that made the change.</param>
    /// <param name="legacyRecentFiles">The recent level files that earlier versions kept outside the configuration file, imported with it, or <see langword="null"/> for none.</param>
    /// <returns>The started host.</returns>
    public static TombEditorSettingsHost Start(
        TombEditorSettingsFiles files,
        LegacyThemeResolver? resolveTheme = null,
        ILoggerFactory? loggers = null,
        Action<Action>? post = null,
        IReadOnlyList<string>? legacyRecentFiles = null)
        => Task.Run(() => StartAsync(files, resolveTheme, loggers, post, legacyRecentFiles)).GetAwaiter().GetResult();

    /// <summary>
    /// Reads the settings and imports the old configuration once.
    /// </summary>
    /// <param name="files">The files of the settings.</param>
    /// <param name="resolveTheme">Turns the theme elements of the old configuration into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <param name="loggers">The loggers, or <see langword="null"/> for none.</param>
    /// <param name="post">Runs a change notice on the UI thread, or <see langword="null"/> to notify on the thread that made the change.</param>
    /// <param name="legacyRecentFiles">The recent level files that earlier versions kept outside the configuration file, imported with it, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">A token that cancels the start.</param>
    /// <returns>The started host.</returns>
    public static async Task<TombEditorSettingsHost> StartAsync(
        TombEditorSettingsFiles files,
        LegacyThemeResolver? resolveTheme = null,
        ILoggerFactory? loggers = null,
        Action<Action>? post = null,
        IReadOnlyList<string>? legacyRecentFiles = null,
        CancellationToken cancellationToken = default)
    {
        loggers ??= NullLoggerFactory.Instance;

        SettingsRegistry registry = CreateRegistry();
        var settingsStore = new WorkbenchSettingsStore(files.SettingsFile, logger: loggers.CreateLogger<WorkbenchSettingsStore>());
        var stateStore = new WorkbenchSettingsStore(files.StateFile, logger: loggers.CreateLogger<WorkbenchSettingsStore>());
        var routed = new RoutedSettingsStore(settingsStore, [SettingsStoreRoute.ForPrefix(UiStateSettings.IdPrefix, stateStore)]);

        // The files are read before the services are made, so the values of the user are their starting point and not a change.
        await routed.LoadAsync(cancellationToken).ConfigureAwait(false);

        ILogger logger = loggers.CreateLogger<TombEditorSettingsHost>();
        LegacyImportResult import = await ImportAsync(registry, routed, files, resolveTheme, legacyRecentFiles, logger, cancellationToken).ConfigureAwait(false);

        var store = new WriteBehindSettingsStore(routed, loggers.CreateLogger<WriteBehindSettingsStore>());
        var batch = new ChangeBatch(post);
        var service = new SettingsService(registry, store, projectStore: null, loggers.CreateLogger<SettingsService>(), batch.Post);

        return new TombEditorSettingsHost(files, registry, service, store, batch, import);
    }

    /// <summary>
    /// Makes settings that live in memory only, at their defaults: the settings of a tool that renders views for a picture, or of a test. A write is in force and its
    /// notices have run when it returns.
    /// </summary>
    /// <returns>The host; nothing is read or written on disk.</returns>
    public static TombEditorSettingsHost CreateInMemory()
    {
        SettingsRegistry registry = CreateRegistry();
        var batch = new ChangeBatch(post: null);
        var service = new SettingsService(registry, new MemorySettingsStore(), post: batch.Post);

        return new TombEditorSettingsHost(files: null, registry, service, store: null, batch, new LegacyImportResult(AlreadyDone: true, FileFound: false, 0, [], Done: true));
    }

    /// <summary>
    /// Waits until every change is written to the files.
    /// </summary>
    /// <returns>How the last write ended; <see cref="SettingsWriteOutcome.Saved"/> when nothing waited or the settings live in memory.</returns>
    public Task<SettingsWriteResult> FlushAsync()
        => _store?.FlushAsync() ?? Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.Saved));

    /// <summary>
    /// Reads the files again, which picks up a change made outside the editor (a hand edit, another instance), and tells whether that changed a setting.
    /// </summary>
    /// <remarks>
    /// The files also change after every write of the editor itself, when the write behind it reaches the disk; reading them then finds the values in force and
    /// changes nothing, so the caller can tell its own writes from a change made outside. A write of the editor made while the files are read is not counted.
    /// </remarks>
    /// <param name="cancellationToken">A token that cancels the reload.</param>
    /// <returns>
    /// <see langword="true"/> when a setting changed; its notices and <see cref="Changed"/> were then posted before the task completed, so an action that the caller
    /// posts after it runs after them.
    /// </returns>
    public Task<bool> ReloadAsync(CancellationToken cancellationToken = default)
        => _batch.ReloadAsync(_settings, cancellationToken);

    /// <summary>
    /// Writes what waits and stops listening to the files; the settings are not used afterwards. A write that fails here is logged by the store; call
    /// <see cref="FlushAsync"/> first to learn how it ended.
    /// </summary>
    public void Dispose()
    {
        if (_store is not null)
            _ = Task.Run(_store.FlushAsync).GetAwaiter().GetResult();

        _batch.Detach(_service);
        _settings.Dispose();
        _service.Dispose();
    }

    // The import writes straight into the files, so it is recorded as done only once its values are on disk.
    private static async Task<LegacyImportResult> ImportAsync(
        SettingsRegistry registry,
        ISettingsStore store,
        TombEditorSettingsFiles files,
        LegacyThemeResolver? resolveTheme,
        IReadOnlyList<string>? legacyRecentFiles,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        using var importing = new SettingsService(registry, store);
        LegacyImportResult import;

        try
        {
            import = await LegacyConfigurationImporter.ImportAsync(importing, files, resolveTheme, legacyRecentFiles, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The configuration of an earlier version could not be imported now; the next start tries again.");
            import = new LegacyImportResult(AlreadyDone: false, FileFound: File.Exists(files.LegacyConfigurationFile), 0, [exception.Message], Done: false);
        }

        foreach (string problem in import.Problems)
            logger.LogWarning("Import of the configuration of an earlier version: {Problem}", problem);

        if (import.Imported > 0)
            logger.LogInformation("Imported {Count} settings from the configuration of an earlier version, {File}.", import.Imported, files.LegacyConfigurationFile);

        return import;
    }

    private static SettingsRegistry CreateRegistry()
    {
        var registry = new SettingsRegistry();
        registry.Register(TombEditorSettingsCatalog.All);

        return registry;
    }

    private void OnBatch(IReadOnlyList<string> ids)
        => Changed?.Invoke(this, new SettingsBatchEventArgs(ids));

    // The settings raise one notice per setting, all of one change inside one call of their post hook; the hook collects the ids of the call and tells the host when the
    // notices are done. The settings call the hook on the flow that made the change, so a reload marks its own flow and learns from the hook whether it changed anything.
    private sealed class ChangeBatch(Action<Action>? post)
    {
        private readonly AsyncLocal<ReloadMark?> _reload = new();
        private List<string>? _ids;
        private TombEditorSettingsHost? _host;

        public async Task<bool> ReloadAsync(ISettings settings, CancellationToken cancellationToken)
        {
            var mark = new ReloadMark();
            _reload.Value = mark;

            await settings.ReloadAsync(cancellationToken).ConfigureAwait(false);

            return mark.Changed;
        }

        public void Post(Action raise)
        {
            if (_reload.Value is { } mark)
                mark.Changed = true;

            if (post is null)
                Raise(raise);
            else
                post(() => Raise(raise));
        }

        public void Attach(SettingsService service, TombEditorSettingsHost host)
        {
            _host = host;
            service.SettingChanged += OnSettingChanged;
        }

        public void Detach(SettingsService service)
        {
            service.SettingChanged -= OnSettingChanged;
            _host = null;
        }

        private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
            => _ids?.Add(e.Id);

        private void Raise(Action raise)
        {
            List<string>? outer = _ids;
            var ids = new List<string>();
            _ids = ids;

            try
            {
                raise();
            }
            finally
            {
                _ids = outer;
            }

            if (ids.Count > 0)
                _host?.OnBatch(ids);
        }

        private sealed class ReloadMark
        {
            public bool Changed { get; set; }
        }
    }
}
