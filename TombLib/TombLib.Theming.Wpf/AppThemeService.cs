using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The theme of an application: the catalog of the themes that the user can pick, the theme that is stored, and the one place that
/// applies a theme, so the parts of an application that add their own resources (see <see cref="IThemeContributor"/>) take part in every
/// switch and a switch is one swap of the palette.
/// </summary>
/// <remarks>
/// <para>
/// The service owns the contributor slot of <see cref="ThemeManager"/> from its construction until <see cref="Dispose"/>. Every apply
/// goes through <see cref="ThemeManager"/>, which builds the palette, calls the slot (the service runs its contributors by
/// <see cref="IThemeContributor.Order"/>, each failing contributor is logged and skipped) and then replaces the palette once. A theme
/// that something else applies with <see cref="ThemeManager"/> still runs the contributors; its <see cref="ThemeContribution.Entry"/>
/// is the built-in entry of its palette, or <see langword="null"/>.
/// </para>
/// <para>
/// A built-in theme is applied from the token table: no file is read and CodeKit is not used unless a contributor asks for
/// <see cref="ThemeContribution.CodeTheme"/>. Any other theme is resolved once for each stamp of its file, from the text that the
/// catalog read, so applying it reads no file. Nothing is persisted except by <see cref="SelectAsync(string, bool, CancellationToken)"/>, and by
/// the first <see cref="ApplyStored"/> of an application with a suite theme, which writes into the shared file whether the application uses it.
/// </para>
/// <para>
/// Use the service on the UI thread: it applies resources and raises <see cref="CurrentChanged"/> on the thread that calls it. After
/// <see cref="StartWatching"/> the folder of the user is watched; <see cref="CatalogChanged"/> is raised on the context that called
/// it, and the service has applied what the change means by then (the edit of the applied file, the return of a missing theme).
/// </para>
/// </remarks>
public sealed class AppThemeService : IDisposable
{
    private static readonly object s_ownerGate = new();
    private static AppThemeService? s_owner;

    private readonly AppThemeOptions _options;
    private readonly ILogger _logger;
    private readonly ThemeCatalogWatcher _watcher;
    private readonly SuiteThemeLink? _suite;
    private readonly SuiteThemeWatcher? _suiteWatcher;
    private readonly IReadOnlyList<ThemeCatalogEntry> _builtInEntries;
    private readonly object _contributorGate = new();
    private readonly List<ContributorRegistration> _contributors = [];
    private readonly Dictionary<string, CachedDefinition> _resolved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoadedTheme?> _builtInFiles = new(StringComparer.OrdinalIgnoreCase);

    private ThemeCatalogEntry _current;
    private string _storedId = string.Empty;
    private bool _isStoredMissing;
    private bool _isFallbackShown;
    private bool _hasApplied;
    private bool _isPreviewing;
    private bool _isDisposed;
    private TextRenderingChoice _textRendering;
    private TextRenderingChoice _storedTextRendering;
    private bool _isTextRenderingPreviewed;

    // The last theme that this service applied from a definition that is not a built-in palette, so a reapply knows its entry.
    private AppliedDefinition? _lastApplied;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppThemeService"/> class and takes the contributor slot of <see cref="ThemeManager"/>.
    /// No file is read and no theme is applied yet; <see cref="ApplyStored"/> does that.
    /// </summary>
    /// <param name="options">Where the choice is stored and which folders hold theme files.</param>
    /// <param name="logger">Receives the warnings about files, missing themes and failing contributors.</param>
    public AppThemeService(AppThemeOptions options, ILogger<AppThemeService>? logger = null)
        : this(options, logger, loader: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AppThemeService"/> class with the loader of the theme files, which a test gives a
    /// counting read delegate.
    /// </summary>
    /// <param name="options">Where the choice is stored and which folders hold theme files.</param>
    /// <param name="logger">Receives the warnings.</param>
    /// <param name="loader">The loader of the theme files, or <see langword="null"/> for one that reads from the disk.</param>
    internal AppThemeService(AppThemeOptions options, ILogger? logger, ThemeFileLoader? loader)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;
        _logger = logger ?? NullLogger.Instance;
        _builtInEntries = [.. BuiltInThemes.All.Select(ThemeCatalogEntry.ForBuiltIn)];
        _current = _builtInEntries[0];
        _watcher = new ThemeCatalogWatcher(options, _logger, _builtInEntries, loader);
        _watcher.CatalogChanged += HandleCatalogChanged;

        if (options.Suite is { } suite)
        {
            _suite = new SuiteThemeLink(suite, _logger);
            _suiteWatcher = new SuiteThemeWatcher(suite.FilePath, options.Debounce, _logger, HandleSuiteChanged);
        }

        lock (s_ownerGate)
        {
            if (s_owner is { _isDisposed: false })
                _logger.LogWarning("A second theme service takes the contributor slot; the first one was not disposed.");

            s_owner = this;
        }

        ThemeManager.SetContributor(Contribute);
    }

    /// <summary>
    /// Occurs after the folder of the user changed and the catalog was read again; <see cref="Catalog"/> is the new one. It occurs on the
    /// synchronization context that <see cref="StartWatching"/> was called on.
    /// </summary>
    public event EventHandler? CatalogChanged;

    /// <summary>
    /// Occurs when the theme that the service shows becomes another entry (a pick, a preview, the return of a missing theme, the edit of
    /// the applied file); it occurs on the thread that applied it, after the theme is applied.
    /// </summary>
    public event EventHandler? CurrentChanged;

    /// <summary>
    /// Occurs when another application of the suite stored a new shared theme and <see cref="StoredId"/> is that theme now; it occurs on the UI thread,
    /// after the theme is applied (or, during a <see cref="Preview(string)"/>, without applying it).
    /// </summary>
    public event EventHandler? StoredChanged;

    /// <summary>
    /// Gets the themes that the user can pick. The first use reads the bundled themes and the user's folder.
    /// </summary>
    public ThemeCatalog Catalog
        => _watcher.Catalog;

    /// <summary>
    /// Gets the entry of the theme that the service applied last; never <see langword="null"/>. It is built-in Dark until a theme is
    /// applied, and Dark again while the stored theme is missing. A theme that something applied with <see cref="ThemeManager"/> past the
    /// service does not change it.
    /// </summary>
    public ThemeCatalogEntry Current
        => _current;

    /// <summary>
    /// Gets what the store holds, as <see cref="ApplyStored"/> last read it: empty when the user has not picked a theme. It stays the
    /// id of a theme that is missing, so the theme returns when its file does.
    /// </summary>
    public string StoredId
        => _storedId;

    /// <summary>
    /// Gets a value that tells whether the stored id has no theme in the catalog, so <see cref="FallbackEntry"/> is shown in its place.
    /// </summary>
    public bool IsStoredMissing
        => _isStoredMissing;

    /// <summary>
    /// Gets the theme that is shown while the stored theme is missing: the DarkUI base of the shared theme when the application uses the suite theme,
    /// else Dark.
    /// </summary>
    public ThemeCatalogEntry FallbackEntry
        => _suite is { UsesSuiteTheme: true, Base: { } suiteBase } ? GetBuiltInEntry(suiteBase) : _builtInEntries[0];

    /// <summary>
    /// Gets a value that tells whether the application can share its theme with the other tools (see <see cref="AppThemeOptions.Suite"/>).
    /// </summary>
    public bool HasSuite
        => _suite is not null;

    /// <summary>
    /// Gets a value that tells whether the application uses the suite theme, so <see cref="StoredId"/> is the shared theme and a pick changes the
    /// theme of every tool that uses it; <see langword="false"/> without a suite.
    /// </summary>
    public bool UsesSuiteTheme
        => _suite?.UsesSuiteTheme == true;

    /// <summary>
    /// Gets the folder where the user drops theme files.
    /// </summary>
    public string UserFolder
        => _options.UserFolder;

    /// <summary>
    /// Gets a value that tells whether the frame around the WPF content follows the theme (see <see cref="AppThemeOptions.ShellFollowsTheme"/>).
    /// </summary>
    public bool ShellFollowsTheme
        => _options.ShellFollowsTheme;

    /// <summary>
    /// Gets a value that tells whether the application offers the choice of <see cref="TextRendering"/> (see <see cref="AppThemeOptions.TextRendering"/>).
    /// </summary>
    public bool HasTextRendering
        => _options.TextRendering is not null;

    /// <summary>
    /// Gets the text rendering that is applied: the stored choice, or the one that <see cref="PreviewTextRendering"/> shows. It changes the theme only while
    /// <see cref="IsTextRenderingApplicable"/>.
    /// </summary>
    public TextRenderingChoice TextRendering
        => _textRendering;

    /// <summary>
    /// Gets the text rendering that the store holds, as <see cref="ApplyStored"/> last read it; <see cref="TextRenderingChoice.Aliased"/> when the user has not chosen.
    /// </summary>
    public TextRenderingChoice StoredTextRendering
        => _storedTextRendering;

    /// <summary>
    /// Gets a value that tells whether the theme that is applied draws aliased text (Classic), so <see cref="TextRendering"/> has an effect. A theme that draws smooth text
    /// ignores the choice.
    /// </summary>
    public bool IsTextRenderingApplicable
        => HasTextRendering && ThemeManager.Current.TextRendering == ThemeTextRendering.Aliased;

    /// <summary>
    /// Gets the number of built-in files that CodeKit parsed, for a test that a built-in selection parses none.
    /// </summary>
    internal int BuiltInParseCount { get; private set; }

    /// <summary>
    /// Applies the stored theme: the startup swap, and the way back after a <see cref="Preview(string)"/> that was not kept. The stored theme is the
    /// shared one when the application uses the suite theme (the first call decides that, see <see cref="AppThemeOptions.Suite"/>), else the one of
    /// its own store. An empty store applies Dark. A stored id that is not in the catalog applies <see cref="FallbackEntry"/>, keeps
    /// <see cref="StoredId"/>, sets <see cref="IsStoredMissing"/> and logs a warning; the theme is applied when a later read of the catalog finds it.
    /// A stored built-in id reads no catalog.
    /// </summary>
    public void ApplyStored()
    {
        string own = _options.Store.Load() ?? string.Empty;

        _storedId = _suite is { } suite ? suite.Resolve(own, FindBase) : own;
        _isPreviewing = false;
        _storedTextRendering = _options.TextRendering?.Load() ?? TextRenderingChoice.Aliased;

        if (!_isTextRenderingPreviewed)
            _textRendering = _storedTextRendering;

        ShowStored();
    }

    /// <summary>
    /// Applies a theme without storing it, for a picker that shows a theme while the user moves through the list.
    /// <see cref="ApplyStored"/> takes the stored theme back.
    /// </summary>
    /// <param name="id">The id of a theme of <see cref="Catalog"/>.</param>
    /// <exception cref="ArgumentException">The catalog has no theme with the id (a file that was removed after the list was shown).</exception>
    public void Preview(string id)
    {
        ThemeCatalogEntry entry = GetEntry(id);

        _isFallbackShown = false;
        _isPreviewing = true;

        Apply(entry);
    }

    /// <summary>
    /// Shows a text rendering without storing it, for a picker that changes the choice while the options window is open. The theme is applied again with it at once.
    /// A theme preview or <see cref="ApplyStored"/> keeps it; <see cref="RevertTextRendering"/> takes the stored choice back.
    /// </summary>
    /// <param name="choice">The choice to show.</param>
    public void PreviewTextRendering(TextRenderingChoice choice)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        _isTextRenderingPreviewed = choice != _storedTextRendering;

        if (_textRendering == choice)
            return;

        _textRendering = choice;

        ThemeManager.Reapply();
    }

    /// <summary>
    /// Shows the stored text rendering again, when <see cref="PreviewTextRendering"/> changed it since. Nothing is stored.
    /// </summary>
    public void RevertTextRendering()
        => PreviewTextRendering(_storedTextRendering);

    /// <summary>
    /// Applies a text rendering and stores it, once. Without a store (see <see cref="HasTextRendering"/>) the choice is applied and kept for this run only.
    /// </summary>
    /// <param name="choice">The choice of the user.</param>
    /// <param name="cancellationToken">A token that cancels the write of the store.</param>
    /// <returns>A task that completes when the choice is stored.</returns>
    public async Task StoreTextRenderingAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        _isTextRenderingPreviewed = false;

        if (_textRendering != choice)
        {
            _textRendering = choice;

            ThemeManager.Reapply();
        }

        if (_options.TextRendering is { } store)
            await store.SaveAsync(choice, cancellationToken).ConfigureAwait(true);

        _storedTextRendering = choice;
    }

    /// <summary>
    /// Applies a theme and stores its id, once; an application that uses the suite theme stores it as the shared theme too.
    /// </summary>
    /// <param name="id">The id of a theme of <see cref="Catalog"/>.</param>
    /// <param name="cancellationToken">A token that cancels the write of the store.</param>
    /// <returns>A task that completes when the id is stored.</returns>
    /// <exception cref="ArgumentException">The catalog has no theme with the id.</exception>
    public Task SelectAsync(string id, CancellationToken cancellationToken = default)
        => SelectAsync(id, UsesSuiteTheme, cancellationToken);

    /// <summary>
    /// Applies a theme and stores its id in the store of the application, and says whether the application uses the suite theme: when it does, the
    /// theme becomes the shared theme, and the other tools that use it follow. Without a suite <paramref name="useSuiteTheme"/> is ignored. A shared
    /// file that cannot be written is logged and does not fail the call.
    /// </summary>
    /// <param name="id">The id of a theme of <see cref="Catalog"/>.</param>
    /// <param name="useSuiteTheme">Whether the application uses the suite theme ("Use this theme in all apps").</param>
    /// <param name="cancellationToken">A token that cancels the write of the store.</param>
    /// <returns>A task that completes when the id is stored.</returns>
    /// <exception cref="ArgumentException">The catalog has no theme with the id.</exception>
    public async Task SelectAsync(string id, bool useSuiteTheme, CancellationToken cancellationToken = default)
    {
        ThemeCatalogEntry entry = GetEntry(id);

        _isFallbackShown = false;
        _isPreviewing = false;

        Apply(entry);

        await _options.Store.SaveAsync(entry.Id, cancellationToken).ConfigureAwait(true);

        _suite?.Store(useSuiteTheme, entry.Id, SuiteThemeLink.GetBase(entry));

        _storedId = entry.Id;
        _isStoredMissing = false;
    }

    /// <summary>
    /// Applies the theme that is applied again, so the contributors write their keys anew (for a window that was created later or a
    /// setting that a contributor reads).
    /// </summary>
    public void Reapply()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        ThemeManager.Reapply();
    }

    /// <summary>
    /// Adds a contributor and applies the theme again when one was applied, so the contributor is part of what is on screen. On the UI
    /// thread the theme is applied before the method returns; on another thread the apply is queued to the dispatcher of the application.
    /// </summary>
    /// <param name="contributor">The contributor.</param>
    /// <returns>A handle whose disposal removes the contributor and applies the theme again.</returns>
    public IDisposable AddContributor(IThemeContributor contributor)
    {
        ArgumentNullException.ThrowIfNull(contributor);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        ContributorRegistration registration = new(this, contributor);

        lock (_contributorGate)
        {
            // After the contributors of the same order, so the order of two equal ones is the order of their registration.
            int index = _contributors.FindLastIndex(existing => existing.Contributor.Order <= contributor.Order) + 1;

            _contributors.Insert(index, registration);
        }

        ReapplyIfApplied();

        return registration;
    }

    /// <summary>
    /// Gets the CodeKit theme of an entry: the theme of its file, or, for a built-in theme, its embedded file parsed on the first ask.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The theme, or <see langword="null"/> when the entry has none.</returns>
    public ColorTheme? GetCodeTheme(ThemeCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return GetLoaded(entry)?.Theme;
    }

    /// <summary>
    /// Gets the editor colors of an entry by CodeKit key, as CodeKit completes them for the kind of the theme.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The colors, or <see langword="null"/> when the entry has no CodeKit theme.</returns>
    public IReadOnlyDictionary<string, ArgbColor>? GetEditorColors(ThemeCatalogEntry entry)
    {
        ColorTheme? theme = GetCodeTheme(entry);

        return theme is null ? null : CodeKitThemeSeam.EditorColors(theme);
    }

    /// <summary>
    /// Starts to watch the folder of the user, creating it when it does not exist. Call it on the UI thread after the main window shows.
    /// </summary>
    public void StartWatching()
    {
        _watcher.StartWatching();
        _suiteWatcher?.Start();
    }

    /// <summary>
    /// Reads the folder of the user again now; <see cref="CatalogChanged"/> follows.
    /// </summary>
    public void Reload()
        => _watcher.Reload();

    /// <summary>
    /// Stops watching and gives the contributor slot of <see cref="ThemeManager"/> back. The theme that is applied stays.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        _watcher.CatalogChanged -= HandleCatalogChanged;
        _watcher.Dispose();
        _suiteWatcher?.Dispose();

        lock (s_ownerGate)
        {
            if (ReferenceEquals(s_owner, this))
            {
                s_owner = null;
                ThemeManager.SetContributor(null);
            }
        }
    }

    private ThemeCatalogEntry? FindEntry(string id)
        => BuiltInThemes.Find(id) is { } builtIn ? GetBuiltInEntry(builtIn) : _watcher.Catalog.Find(id);

    private ThemeCatalogEntry GetBuiltInEntry(BuiltInTheme theme)
        => _builtInEntries.First(entry => entry.BuiltIn == theme);

    // The base of a stored theme when an application joins the suite; a built-in id reads no catalog.
    private BuiltInTheme? FindBase(string id)
        => FindEntry(id) is { } entry ? SuiteThemeLink.GetBase(entry) : null;

    // Shows the stored id: its theme, or the fallback while the catalog does not have it.
    private void ShowStored()
    {
        string id = string.IsNullOrWhiteSpace(_storedId) ? BuiltInThemes.Dark.Id : _storedId;
        ThemeCatalogEntry? entry = FindEntry(id);

        if (entry is null)
        {
            ThemeCatalogEntry fallback = FallbackEntry;

            _logger.LogWarning("The stored color theme '{Id}' was not found; {Fallback} is shown until it is.", id, fallback.Label);

            _isStoredMissing = true;
            _isFallbackShown = true;

            Apply(fallback);

            return;
        }

        _isStoredMissing = false;
        _isFallbackShown = false;

        Apply(entry);
    }

    // Another application of the suite wrote the shared file. A new shared theme is applied at once, unless the user previews a theme here: then the
    // picker shows it when the preview ends.
    private void HandleSuiteChanged()
    {
        if (_isDisposed || _suite is not { } suite || !suite.Refresh())
            return;

        if (!suite.UsesSuiteTheme || suite.ThemeId is not { } shared || string.Equals(shared, _storedId, StringComparison.OrdinalIgnoreCase))
            return;

        _storedId = shared;

        if (_isPreviewing)
            _isStoredMissing = FindEntry(shared) is null;
        else
            ShowStored();

        StoredChanged?.Invoke(this, EventArgs.Empty);
    }

    private ThemeCatalogEntry GetEntry(string id)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentException.ThrowIfNullOrEmpty(id);

        return FindEntry(id) ?? throw new ArgumentException($"The catalog has no theme '{id}'.", nameof(id));
    }

    // The one place that applies a theme. ThemeManager calls Contribute while it builds the palette, before the swap.
    private void Apply(ThemeCatalogEntry entry)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (entry.BuiltIn is { Palette: not null } palette)
        {
            _lastApplied = null;

            ThemeManager.Apply(palette);
        }
        else
        {
            // Dark (Original) is resolved from its embedded file by DarkUI; any other entry from the file that the catalog read.
            ThemeDefinition definition = entry.BuiltIn is { } builtIn ? builtIn.GetDefinition() : Resolve(entry);

            _lastApplied = new AppliedDefinition(entry, definition);

            ThemeManager.Apply(definition);
        }

        _hasApplied = true;

        SetCurrent(entry);
    }

    private void SetCurrent(ThemeCatalogEntry entry)
    {
        bool changed = !Equals(_current, entry);

        _current = entry;

        if (changed)
            CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    // A file theme is resolved once for each stamp of its file; the text is the one that the catalog read.
    private ThemeDefinition Resolve(ThemeCatalogEntry entry)
    {
        LoadedTheme loaded = entry.Loaded ?? throw new InvalidOperationException($"The theme '{entry.Id}' has no file that was read.");

        if (_resolved.TryGetValue(entry.Id, out CachedDefinition? known) && loaded.HasSameStampAs(known.Loaded))
            return known.Definition;

        ThemeDefinition definition = ThemeLoad.Resolve(entry.Label, loaded);

        foreach (ThemeIssue issue in definition.Issues)
            _logger.LogWarning("The color theme '{Theme}' has a problem: {Issue}", entry.Label, issue.Message);

        _resolved[entry.Id] = new CachedDefinition(loaded, definition);

        return definition;
    }

    private LoadedTheme? GetLoaded(ThemeCatalogEntry entry)
    {
        if (entry.Loaded is { } loaded)
            return loaded;

        if (entry.BuiltIn is not { } builtIn)
            return null;

        if (!_builtInFiles.TryGetValue(builtIn.Id, out LoadedTheme? file))
        {
            file = ThemeLoad.ReadBuiltIn(builtIn, _logger);
            BuiltInParseCount++;
            _builtInFiles[builtIn.Id] = file;
        }

        return file;
    }

    // The slot of ThemeManager. A theme applied past the service gets the entry of its palette, or none.
    private void Contribute(ThemeDefinition definition, ResourceDictionary resources)
    {
        _hasApplied = true;

        ContributeTextRendering(definition, resources);

        ContributorRegistration[] contributors;

        lock (_contributorGate)
            contributors = [.. _contributors];

        if (contributors.Length == 0)
            return;

        ThemeCatalogEntry? entry = MapEntry(definition);
        ThemeContribution contribution = new(definition, resources, entry, () => entry is null ? null : GetCodeTheme(entry), () => entry is null ? null : GetEditorColors(entry));

        foreach (ContributorRegistration registration in contributors)
        {
            try
            {
                registration.Contributor.Contribute(contribution);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _logger.LogError(exception, "The theme contributor {Contributor} failed for the theme '{Theme}' and was skipped.", registration.Contributor.GetType().Name, definition.Name);
            }
        }
    }

    // A theme that draws aliased text (Classic) takes the choice of the user; the other themes draw as they say. The code editor has keys of its own, so the choice
    // "Smooth in the script editor" can leave the window aliased; every theme gets them, equal to the window keys unless the choice makes them differ.
    private void ContributeTextRendering(ThemeDefinition definition, ResourceDictionary resources)
    {
        TextRenderingMode windowRendering = definition.TextRendering.ToRenderingMode();
        TextFormattingMode windowFormatting = definition.TextRendering.ToFormattingMode();
        TextRenderingMode editorRendering = windowRendering;
        TextFormattingMode editorFormatting = windowFormatting;

        if (definition.TextRendering == ThemeTextRendering.Aliased && _textRendering != TextRenderingChoice.Aliased)
        {
            editorRendering = ThemeTextRendering.Auto.ToRenderingMode();
            editorFormatting = ThemeTextRendering.Auto.ToFormattingMode();

            if (_textRendering == TextRenderingChoice.Smooth)
            {
                windowRendering = editorRendering;
                windowFormatting = editorFormatting;
            }
        }

        resources[ThemeDictionaryBuilder.TextRenderingModeKey] = windowRendering;
        resources[ThemeDictionaryBuilder.TextFormattingModeKey] = windowFormatting;
        resources[TextRenderingKeys.EditorRenderingMode] = editorRendering;
        resources[TextRenderingKeys.EditorFormattingMode] = editorFormatting;
    }

    private ThemeCatalogEntry? MapEntry(ThemeDefinition definition)
    {
        if (_lastApplied is { } applied && ReferenceEquals(applied.Definition, definition))
            return applied.Entry;

        // A built-in definition is named after its theme (Classic for the WinRoomEdit palette), so the name finds the entry without a read of
        // the palette enum, which the host ratchet counts.
        if (definition.IsBuiltIn)
            return _builtInEntries.FirstOrDefault(entry => entry.BuiltIn is { Palette: not null } && string.Equals(entry.Label, definition.Name, StringComparison.Ordinal));

        return null;
    }

    // A contributor may be added or removed while a service container builds its services off the UI thread (a studio scope), and the
    // resources belong to the UI thread: there the reapply runs at once, elsewhere it is queued to the dispatcher of the application.
    private void ReapplyIfApplied()
    {
        if (!_hasApplied || _isDisposed || Application.Current is not { } application)
            return;

        if (application.Dispatcher.CheckAccess())
            ThemeManager.Reapply();
        else
            _ = application.Dispatcher.BeginInvoke(ReapplyQueued);
    }

    private void ReapplyQueued()
    {
        if (_isDisposed)
            return;

        try
        {
            ThemeManager.Reapply();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _logger.LogError(exception, "The theme could not be applied again after a change of its contributors.");
        }
    }

    // The watcher raises this on the context of StartWatching, before the handlers of the service's own event.
    private void HandleCatalogChanged(object? sender, EventArgs e)
    {
        try
        {
            ApplyWhatTheChangeMeans();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _logger.LogError(exception, "The change of the themes folder '{Folder}' could not be applied.", UserFolder);
        }

        CatalogChanged?.Invoke(this, EventArgs.Empty);
    }

    // The stored theme returns when its file does; an applied file that changed is applied again, once for the read.
    private void ApplyWhatTheChangeMeans()
    {
        if (_isDisposed)
            return;

        ThemeCatalog catalog = _watcher.Catalog;

        if (_isStoredMissing && _isFallbackShown)
        {
            if (catalog.Find(_storedId) is { } returned)
            {
                _isStoredMissing = false;
                _isFallbackShown = false;

                Apply(returned);
            }

            return;
        }

        if (_current.Loaded is { } shown && catalog.Find(_current.Id) is { Loaded: { } fresh } entry && !fresh.HasSameStampAs(shown))
            Apply(entry);
    }

    private sealed record CachedDefinition(LoadedTheme Loaded, ThemeDefinition Definition);

    private sealed record AppliedDefinition(ThemeCatalogEntry Entry, ThemeDefinition Definition);

    private sealed class ContributorRegistration(AppThemeService service, IThemeContributor contributor) : IDisposable
    {
        private int _isDisposed;

        public IThemeContributor Contributor { get; } = contributor;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
                return;

            lock (service._contributorGate)
                service._contributors.Remove(this);

            service.ReapplyIfApplied();
        }
    }
}
