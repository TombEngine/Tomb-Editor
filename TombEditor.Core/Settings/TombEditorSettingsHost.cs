using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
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
/// <see cref="StartAsync"/> reads the files and imports the old configuration before the typed access is handed out, so the first read already sees the values of the
/// user. The change notices of <see cref="ISettings"/> run where the <c>post</c> hook puts them (the UI thread of the program). A change of a file on disk is read
/// when <see cref="ISettings.ReloadAsync"/> is called, which the program does when it sees the file change.
/// </para>
/// </remarks>
public sealed class TombEditorSettingsHost : IDisposable
{
    private readonly SettingsService _service;

    private TombEditorSettingsHost(TombEditorSettingsFiles files, SettingsRegistry registry, RoutedSettingsStore store, SettingsService service, LegacyImportResult import)
    {
        Files = files;
        Registry = registry;
        Store = store;
        _service = service;
        Import = import;
    }

    /// <summary>
    /// Gets the files of the settings.
    /// </summary>
    public TombEditorSettingsFiles Files { get; }

    /// <summary>
    /// Gets the declarations of every setting of the editor.
    /// </summary>
    public ISettingsRegistry Registry { get; }

    /// <summary>
    /// Gets the store of the two files.
    /// </summary>
    public RoutedSettingsStore Store { get; }

    /// <summary>
    /// Gets the typed access to the settings.
    /// </summary>
    public ISettings Settings => _service;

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
    /// <returns>The started host.</returns>
    public static TombEditorSettingsHost Start(TombEditorSettingsFiles files, LegacyThemeResolver? resolveTheme = null, ILoggerFactory? loggers = null, Action<Action>? post = null)
        => Task.Run(() => StartAsync(files, resolveTheme, loggers, post)).GetAwaiter().GetResult();

    /// <summary>
    /// Reads the settings and imports the old configuration once.
    /// </summary>
    /// <param name="files">The files of the settings.</param>
    /// <param name="resolveTheme">Turns the theme elements of the old configuration into the id of a theme, or <see langword="null"/> to take <c>UI_ColorTheme</c> as it is.</param>
    /// <param name="loggers">The loggers, or <see langword="null"/> for none.</param>
    /// <param name="post">Runs a change notice on the UI thread, or <see langword="null"/> to notify on the thread that made the change.</param>
    /// <param name="cancellationToken">A token that cancels the start.</param>
    /// <returns>The started host.</returns>
    public static async Task<TombEditorSettingsHost> StartAsync(
        TombEditorSettingsFiles files,
        LegacyThemeResolver? resolveTheme = null,
        ILoggerFactory? loggers = null,
        Action<Action>? post = null,
        CancellationToken cancellationToken = default)
    {
        loggers ??= NullLoggerFactory.Instance;

        var registry = new SettingsRegistry();
        registry.Register(TombEditorSettingsCatalog.All);

        var settingsStore = new WorkbenchSettingsStore(files.SettingsFile, logger: loggers.CreateLogger<WorkbenchSettingsStore>());
        var stateStore = new WorkbenchSettingsStore(files.StateFile, logger: loggers.CreateLogger<WorkbenchSettingsStore>());
        var store = new RoutedSettingsStore(settingsStore, [SettingsStoreRoute.ForPrefix(UiStateSettings.IdPrefix, stateStore)]);

        // The files are read before the service is made, so the values of the user are its starting point and not a change.
        await store.LoadAsync(cancellationToken).ConfigureAwait(false);

        var service = new SettingsService(registry, store, projectStore: null, loggers.CreateLogger<SettingsService>(), post);
        ILogger logger = loggers.CreateLogger<TombEditorSettingsHost>();
        LegacyImportResult import;

        try
        {
            import = await LegacyConfigurationImporter.ImportAsync(service, files, resolveTheme, cancellationToken).ConfigureAwait(false);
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

        return new TombEditorSettingsHost(files, registry, store, service, import);
    }

    /// <summary>
    /// Stops listening to the files; the settings are not used afterwards.
    /// </summary>
    public void Dispose()
        => _service.Dispose();
}
