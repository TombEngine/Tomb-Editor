using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Theming;

/// <summary>
/// The state of the theme picker that every application embeds in its options: the themes of the catalog in groups, the one that is selected, the
/// problems of the theme files, and the commands to open the themes folder and to read it again.
/// </summary>
/// <remarks>
/// <para>
/// Selecting a line previews the theme (one swap of the palette, after <see cref="PreviewDelay"/>, so the arrow keys do not swap on every step) and
/// stores nothing. <see cref="CommitAsync"/> stores the selection, which is what Apply and OK of the options window call, and <see cref="Revert"/> shows the
/// stored theme again, which is what Cancel and closing the window call. A stored theme that the catalog does not have is shown as a "missing" line, and
/// the picker reads the catalog again whenever the service says that the folder changed.
/// </para>
/// <para>Create and use the view model on the UI thread: the preview timer belongs to the dispatcher of the thread that created it.</para>
/// </remarks>
public sealed partial class ThemePickerViewModel : ObservableObject, IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AppThemeService _themes;
    private readonly ILocalizationService _localization;
    private readonly Action<string> _openFolder;

    private DispatcherTimer? _previewTimer;
    private string? _vanishedMessage;
    private string? _folderMessage;
    private bool _isRebuilding;
    private bool _hasPreviewed;
    private bool _isDisposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    private ThemePickerItem? _selectedItem;

    /// <summary>
    /// Gets or sets a value indicating whether the selected theme is the theme of every tool of the suite ("Use this theme in all apps"); it is stored
    /// with the selection by <see cref="CommitAsync"/>. It has no effect when <see cref="HasSuite"/> is <see langword="false"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    private bool _useInAllApps;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemePickerViewModel"/> class, with the line of the stored theme selected.
    /// </summary>
    /// <param name="themes">The theme service of the application.</param>
    /// <param name="localization">
    /// An instance of the localization service for the picker alone (the service is registered as transient): the picker keys it to
    /// <c>ThemePicker</c> of <c>TombLib.json</c> through <see cref="ILocalizationService.WithKeysFor"/>, which changes the instance it is given,
    /// so an instance that the options window also uses would lose the keys of the window.
    /// </param>
    /// <param name="openFolder">Opens a folder for the user. <see langword="null"/> opens it in the file explorer.</param>
    public ThemePickerViewModel(AppThemeService themes, ILocalizationService localization, Action<string>? openFolder = null)
    {
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(localization);

        _themes = themes;
        _localization = localization.WithKeysFor(this);
        _openFolder = openFolder ?? OpenInExplorer;

        _useInAllApps = themes.UsesSuiteTheme;

        _themes.CatalogChanged += HandleCatalogChanged;
        _themes.StoredChanged += HandleStoredChanged;

        RebuildItems();
        RefreshIssues();
    }

    /// <summary>
    /// Gets the lines of the picker in the order of the catalog: the built-in themes, the bundled ones, the themes of the user, and the "missing" line of a
    /// stored id that no theme has. The view groups them by <see cref="ThemePickerItem.Group"/>.
    /// </summary>
    public ObservableCollection<ThemePickerItem> Items { get; } = [];

    /// <summary>
    /// Gets the problems to show: the files of the themes folder that could not be used, the stored theme that is missing, and the problems that the
    /// shown theme has with its own file.
    /// </summary>
    public ObservableCollection<string> Issues { get; } = [];

    /// <summary>
    /// Gets or sets how long a selection waits before it is previewed; a new selection restarts the wait. <see cref="TimeSpan.Zero"/> previews at once.
    /// </summary>
    public TimeSpan PreviewDelay { get; init; } = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// Gets a value indicating whether <see cref="Issues"/> has a line.
    /// </summary>
    public bool HasIssues
        => Issues.Count > 0;

    /// <summary>
    /// Gets a value indicating whether the selected line is another theme than the stored one.
    /// </summary>
    public bool HasChanges
        => !string.Equals(SelectedItem?.Id, GetStoredId(), StringComparison.OrdinalIgnoreCase) || (HasSuite && UseInAllApps != _themes.UsesSuiteTheme);

    /// <summary>
    /// Gets a value indicating whether the application can share its theme with the other tools, so the picker shows <see cref="UseInAllApps"/>.
    /// </summary>
    public bool HasSuite
        => _themes.HasSuite;

    /// <summary>
    /// Gets the note about what the theme does not reach, for an application whose window frame stays dark; <see langword="null"/> when the whole application follows.
    /// </summary>
    public string? ScopeNote
        => _themes.ShellFollowsTheme ? null : _localization["ScopeNote"];

    /// <summary>
    /// Gets a value indicating whether there is a <see cref="ScopeNote"/>.
    /// </summary>
    public bool HasScopeNote
        => !_themes.ShellFollowsTheme;

    /// <summary>
    /// Stores the selected theme, which is shown by then, and <see cref="UseInAllApps"/>. A selection that is the stored theme already (the "missing" line included)
    /// with an unchanged <see cref="UseInAllApps"/> stores nothing, the "missing" line never stores, and a selection that no theme has any more (its file went away
    /// while the list was open) stores nothing and is listed in <see cref="Issues"/>.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the store.</param>
    /// <returns>A task that completes when the choice is stored.</returns>
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (!HasChanges || SelectedItem is not { IsMissing: false } item)
        {
            Revert();

            return;
        }

        StopPreviewTimer();

        try
        {
            await _themes.SelectAsync(item.Id, UseInAllApps, cancellationToken).ConfigureAwait(true);
        }
        catch (ArgumentException exception)
        {
            ShowVanished(item, exception);

            return;
        }

        _hasPreviewed = false;
        _vanishedMessage = null;

        OnPropertyChanged(nameof(HasChanges));
        RefreshIssues();
    }

    /// <summary>
    /// Shows the stored theme again and selects its line, when something else was previewed since, and sets <see cref="UseInAllApps"/> back. Nothing is stored.
    /// </summary>
    public void Revert()
    {
        StopPreviewTimer();

        UseInAllApps = _themes.UsesSuiteTheme;

        if (_hasPreviewed)
        {
            _themes.ApplyStored();
            _hasPreviewed = false;
        }

        _vanishedMessage = null;

        SelectStored();
        RefreshIssues();
    }

    /// <summary>
    /// Selects the built-in Dark theme, the theme of an application whose choice was never made; it is previewed like any other selection.
    /// <see cref="UseInAllApps"/> stays as it is: an application that left the suite stays out of it, and one that shares the theme shares Dark when it is applied.
    /// </summary>
    public void SelectDefault()
        => SelectedItem = Items.FirstOrDefault(static item => string.Equals(item.Id, BuiltInThemes.Dark.Id, StringComparison.OrdinalIgnoreCase)) ?? SelectedItem;

    /// <summary>
    /// Stops following the service. A theme that is previewed stays shown: call <see cref="Revert"/> first to show the stored one.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        _themes.CatalogChanged -= HandleCatalogChanged;
        _themes.StoredChanged -= HandleStoredChanged;
        StopPreviewTimer();
    }

    [RelayCommand]
    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_themes.UserFolder);
            _openFolder(_themes.UserFolder);

            _folderMessage = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            s_logger.Warn(exception, "The themes folder '{0}' could not be opened.", _themes.UserFolder);

            _folderMessage = exception.Message;
        }

        RefreshIssues();
    }

    [RelayCommand]
    private void Reload()
        => _themes.Reload();

    partial void OnSelectedItemChanged(ThemePickerItem? value)
    {
        if (_isRebuilding || _isDisposed || value is null)
            return;

        _vanishedMessage = null;

        if (PreviewDelay <= TimeSpan.Zero)
        {
            ApplySelection();

            return;
        }

        _previewTimer ??= CreatePreviewTimer();
        _previewTimer.Stop();
        _previewTimer.Interval = PreviewDelay;
        _previewTimer.Start();
    }

    private static void OpenInExplorer(string folder)
        => Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true })?.Dispose();

    private DispatcherTimer CreatePreviewTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal);

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ApplySelection();
        };

        return timer;
    }

    private void StopPreviewTimer()
        => _previewTimer?.Stop();

    // The selection is shown: a built-in or a file theme is previewed, the "missing" line shows what the service shows for a stored theme that is not there.
    private void ApplySelection()
    {
        if (_isDisposed || SelectedItem is not { } item)
            return;

        try
        {
            if (item.IsMissing)
                _themes.ApplyStored();
            else
                _themes.Preview(item.Id);

            _hasPreviewed = true;
        }
        catch (ArgumentException exception)
        {
            ShowVanished(item, exception);

            return;
        }

        RefreshIssues();
    }

    // The service refused a theme that the list still shows: its file went away after the list was read. The list is read again, which drops the line.
    private void ShowVanished(ThemePickerItem item, ArgumentException exception)
    {
        s_logger.Warn(exception, "The theme '{0}' is not in the catalog any more.", item.Id);

        RebuildItems();
        RefreshIssues();
    }

    private void HandleCatalogChanged(object? sender, EventArgs e)
    {
        RebuildItems();
        RefreshIssues();
    }

    // Another tool of the suite stored a new shared theme, which is on screen now; a theme that the user previews here keeps its line until the preview ends.
    private void HandleStoredChanged(object? sender, EventArgs e)
    {
        if (!_hasPreviewed)
            SelectStored();

        RebuildItems();
        RefreshIssues();
    }

    private void RebuildItems()
    {
        string? selectedId = SelectedItem?.Id;

        _isRebuilding = true;

        try
        {
            Items.Clear();

            foreach (ThemePickerItem item in CreateItems())
                Items.Add(item);

            SelectedItem = FindItem(selectedId) ?? FindItem(GetStoredId()) ?? FindItem(BuiltInThemes.Dark.Id);
        }
        finally
        {
            _isRebuilding = false;
        }

        OnPropertyChanged(nameof(HasChanges));

        if (selectedId is not null && FindItem(selectedId) is null)
            HandleVanishedSelection(selectedId);
    }

    // The file of the selected theme went away while the list was open: the selection goes back to the stored line, the theme that was previewed gives way to the stored one,
    // and the issue says why.
    private void HandleVanishedSelection(string id)
    {
        _vanishedMessage = _localization.Format("Vanished", id);

        if (!_hasPreviewed)
            return;

        _themes.ApplyStored();
        _hasPreviewed = false;
    }

    private ThemePickerItem[] CreateItems()
    {
        ThemeCatalog catalog = _themes.Catalog;
        var items = catalog.Entries.Select(CreateItem).ToList();

        if (_themes.IsStoredMissing && catalog.Find(_themes.StoredId) is null)
            items.Add(new ThemePickerItem(_themes.StoredId, _localization.Format("MissingLabel", _themes.StoredId), _localization["Group_User"], IsMissing: true));

        return [.. items];
    }

    private ThemePickerItem CreateItem(ThemeCatalogEntry entry)
        => new(entry.Id, GetLabel(entry), entry.Source == ThemeSource.User ? _localization["Group_User"] : entry.Origin, IsMissing: false);

    // The built-in themes are named by the localization, the others by their own file.
    private string GetLabel(ThemeCatalogEntry entry)
    {
        if (entry.Source != ThemeSource.BuiltIn)
            return entry.Label;

        string key = "BuiltIn_" + entry.Id.Replace('.', '_').Replace('-', '_');

        return _localization.TryGet(key, out string? text) ? text : entry.Label;
    }

    private ThemePickerItem? FindItem(string? id)
        => string.IsNullOrEmpty(id) ? null : Items.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

    private void SelectStored()
    {
        bool wasRebuilding = _isRebuilding;

        _isRebuilding = true;

        try
        {
            SelectedItem = FindItem(GetStoredId()) ?? FindItem(BuiltInThemes.Dark.Id);
        }
        finally
        {
            _isRebuilding = wasRebuilding;
        }
    }

    // The id that the store holds; an empty store means the default.
    private string GetStoredId()
        => string.IsNullOrWhiteSpace(_themes.StoredId) ? BuiltInThemes.Dark.Id : _themes.StoredId;

    private void RefreshIssues()
    {
        Issues.Clear();

        ThemeCatalog catalog = _themes.Catalog;

        foreach (ThemeFileIssue issue in catalog.Issues)
            Issues.Add(FormatIssue(issue));

        if (_themes.IsStoredMissing && catalog.Find(_themes.StoredId) is null)
            Issues.Add(_localization.Format("MissingTheme", _themes.StoredId, GetLabel(_themes.FallbackEntry)));

        if (_vanishedMessage is not null)
            Issues.Add(_vanishedMessage);

        if (_folderMessage is not null)
            Issues.Add(_folderMessage);

        // The problems of the shown theme that its own file has; the ones that the catalog read named already are not listed twice.
        foreach (ThemeIssue issue in ThemeManager.Current.Issues)
        {
            if (!catalog.Issues.Any(known => known.Message == issue.Message))
                Issues.Add(issue.Message);
        }

        OnPropertyChanged(nameof(HasIssues));
    }

    private static string FormatIssue(ThemeFileIssue issue)
    {
        string file = Path.GetFileName(issue.File);

        return issue.Line > 0 ? $"{file} ({issue.Line}:{issue.Column}): {issue.Message}" : $"{file}: {issue.Message}";
    }
}
