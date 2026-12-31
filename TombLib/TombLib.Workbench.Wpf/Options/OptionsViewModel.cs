using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF.Behaviors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// What the application tells the Options window beyond the settings: the texts, the keys of the page titles, which pages exist and in which order.
/// </summary>
public sealed record OptionsViewModelOptions
{
    /// <summary>Gets the texts of the window.</summary>
    public OptionsLabels Labels { get; init; } = new();

    /// <summary>Gets the prefix of the string table keys of the page titles and group headers: <c>{prefix}Page.{name}</c> and <c>{prefix}Group.{category}</c>.</summary>
    public string KeyPrefix { get; init; } = "~TombIDE.Settings.";

    /// <summary>Gets what tells whether a generated page is shown (the page of a language that no binding of the workspace uses is not).</summary>
    public Func<string, bool> IsPageAvailable { get; init; } = static _ => true;

    /// <summary>Gets what tells where a generated page stands in the list; pages with the same number are sorted by name.</summary>
    public Func<string, int> PageOrder { get; init; } = static _ => 0;

    /// <summary>
    /// Gets what asks the user before a page is reset to its defaults, with the title of the page; it answers <see langword="true"/> to go on. The default asks nobody.
    /// </summary>
    public Func<string, Task<bool>> ConfirmReset { get; init; } = static _ => Task.FromResult(true);

    /// <summary>Gets the custom pages.</summary>
    public IReadOnlyList<IOptionsCustomPage> CustomPages { get; init; } = [];

    /// <summary>
    /// Gets what makes the preview of a generated page (a live editor under the settings of the editor), or <see langword="null"/> for a page with none. It gets the id of the page and
    /// the model, whose <see cref="OptionsViewModel.GetEffectiveValue"/> and <see cref="OptionsViewModel.DraftChanged"/> the preview follows.
    /// </summary>
    public Func<string, OptionsViewModel, FrameworkElement?> CreatePagePreview { get; init; } = static (_, _) => null;

    /// <summary>
    /// Gets what tells whether a setting applies now. It gets the declaration and a reader of the values as the window would apply them (drafts included), and is asked again
    /// after every change, so a switch can follow another one.
    /// </summary>
    public Func<SettingDescriptor, Func<SettingDescriptor, object?>, OptionAvailability> GetAvailability { get; init; } = static (_, _) => OptionAvailability.Available;
}

/// <summary>
/// The model of the Options window: the pages and the settings that the registry declares, the search, the draft that Apply writes, and the scope.
/// </summary>
/// <remarks>
/// <para>
/// Everything is generated from the descriptors of the registry: a page for the first part of a category, a group for the rest, a control for the type of the value and its
/// editor hint. A change is a draft: it shows in the window and in a live preview (<see cref="GetEffectiveValue"/>) at once, and the files change only when
/// <see cref="ApplyAsync"/> runs, which writes each changed setting once and removes the value of one that went back to its default, so the JSON keeps only what
/// the user chose. <see cref="Cancel"/> drops the drafts. A hand edit of a file shows in every setting that has no draft.
/// </para>
/// <para>
/// With a project file the window has two scopes, as VS Code has: the user file, and the file of the project (<c>.tide\settings.json</c>), which overrides the user value for
/// the settings that allow it. The drafts of the two scopes are separate.
/// </para>
/// </remarks>
public sealed partial class OptionsViewModel : ObservableObject, IDisposable, ICloseRequestSource
{
    private readonly ISettingsRegistry _registry;
    private readonly ISettings _settings;
    private readonly ILocalizationService _localization;
    private readonly OptionsViewModelOptions _options;
    private readonly ILogger _logger;
    private readonly Dictionary<(string Id, SettingScopes Scope), object?> _drafts = [];

    // The drafts that a reset staged: Apply removes their entries. Any other draft of the project scope is written, even when it equals the value of the user, because a project file
    // that holds the value is what shares it with the team.
    private readonly HashSet<(string Id, SettingScopes Scope)> _removals = [];
    private readonly List<OptionsPageViewModel> _allPages = [];

    // The page that the user chose, also while the search or the scope hides it and the first page that is left is shown.
    private OptionsPageViewModel? _chosenPage;
    private bool _isFiltering;

    [ObservableProperty]
    private OptionsPageViewModel? _selectedPage;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private SettingScopes _scope = SettingScopes.User;

    [ObservableProperty]
    private string _status = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="OptionsViewModel"/> class.
    /// </summary>
    /// <param name="registry">The declared settings.</param>
    /// <param name="settings">The values.</param>
    /// <param name="localization">Gives the texts of the descriptors.</param>
    /// <param name="options">What the application adds, or <see langword="null"/>.</param>
    /// <param name="logger">The logger, or <see langword="null"/>.</param>
    public OptionsViewModel(ISettingsRegistry registry, ISettings settings, ILocalizationService localization, OptionsViewModelOptions? options = null, ILogger? logger = null)
    {
        _registry = registry;
        _settings = settings;
        _localization = localization;
        _options = options ?? new OptionsViewModelOptions();
        _logger = logger ?? NullLogger.Instance;

        Labels = _options.Labels;
        ApplyCommand = new AsyncRelayCommand(() => ApplyAsync());
        OkCommand = new AsyncRelayCommand(OkAsync);
        CancelCommand = new RelayCommand(Cancel);
        ResetPageCommand = new AsyncRelayCommand(() => ResetPageAsync(), () => SelectedPage is { } page && CanResetPage(page));

        Build();
        UpdateAvailability();

        _settings.SettingChanged += HandleSettingChanged;
    }

    /// <summary>
    /// Occurs when the window should close (OK after a write, or Cancel); the <see cref="CloseOnRequestBehavior"/> of the window closes it.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Occurs when a draft changed, so a live preview can read <see cref="GetEffectiveValue"/> again.
    /// </summary>
    public event EventHandler? DraftChanged;

    /// <summary>
    /// Gets the texts of the window.
    /// </summary>
    public OptionsLabels Labels { get; }

    /// <summary>
    /// Gets the pages that the search keeps, in the order of the list.
    /// </summary>
    public ObservableCollection<OptionsPageViewModel> Pages { get; } = [];

    /// <summary>
    /// Gets a value indicating whether the project file takes part, so the window offers the project scope.
    /// </summary>
    public bool HasProjectScope => _settings.HasProjectScope;

    /// <summary>
    /// Gets a value indicating whether the scope can be chosen for the page in front: a page whose values belong to the user (the keyboard shortcuts) keeps the choice disabled.
    /// </summary>
    public bool CanChooseScope => SelectedPage?.Custom is not { IsPerUser: true };

    /// <summary>
    /// Gets or sets a value indicating whether the window edits the user file.
    /// </summary>
    public bool IsUserScope
    {
        get => Scope != SettingScopes.Project;
        set
        {
            if (value)
                Scope = SettingScopes.User;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the window edits the file of the project.
    /// </summary>
    public bool IsProjectScope
    {
        get => Scope == SettingScopes.Project;
        set
        {
            if (value && HasProjectScope)
                Scope = SettingScopes.Project;
        }
    }

    /// <summary>
    /// Gets the names of the installed fonts, for the list of a font setting.
    /// </summary>
    public IReadOnlyList<string> InstalledFonts { get; } = [.. System.Windows.Media.Fonts.SystemFontFamilies.Select(static family => family.Source).Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>
    /// Gets a value indicating whether anything would be written by Apply.
    /// </summary>
    public bool HasChanges => _drafts.Count > 0 || _allPages.Any(static page => page.Custom?.HasChanges == true);

    /// <summary>
    /// Gets a value indicating whether the page that the search keeps has no setting.
    /// </summary>
    public bool HasNoResults => Pages.Count == 0;

    /// <summary>
    /// Gets the command of the Apply button.
    /// </summary>
    public IAsyncRelayCommand ApplyCommand { get; }

    /// <summary>
    /// Gets the command of the OK button.
    /// </summary>
    public IAsyncRelayCommand OkCommand { get; }

    /// <summary>
    /// Gets the command of the Cancel button.
    /// </summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>
    /// Gets the command that resets every setting of the selected page.
    /// </summary>
    public IAsyncRelayCommand ResetPageCommand { get; }

    /// <summary>
    /// Gets every page, searched or not.
    /// </summary>
    public IReadOnlyList<OptionsPageViewModel> AllPages => _allPages;

    /// <summary>
    /// Gets the value that a setting has once the drafts are applied: the draft of the project, the project value, the draft of the user, the user value, the default.
    /// </summary>
    /// <param name="descriptor">The declaration of the setting.</param>
    /// <returns>The value, of the type of the declaration.</returns>
    public object? GetEffectiveValue(SettingDescriptor descriptor)
    {
        if (descriptor.Scopes.HasFlag(SettingScopes.Project) && _settings.HasProjectScope && TryGetScopeValue(descriptor, SettingScopes.Project, out object? project))
            return project;

        if (descriptor.Scopes.HasFlag(SettingScopes.User) && TryGetScopeValue(descriptor, SettingScopes.User, out object? user))
            return user;

        return descriptor.DefaultValue;
    }

    /// <summary>
    /// Finds the item of a setting.
    /// </summary>
    /// <param name="id">The id of the setting.</param>
    /// <returns>The item, or <see langword="null"/> when no generated page holds it.</returns>
    public OptionItemViewModel? FindItem(string id)
        => _allPages.SelectMany(static page => page.Items).FirstOrDefault(item => string.Equals(item.Descriptor.Id, id, StringComparison.Ordinal));

    /// <summary>
    /// Writes the drafts, and the changes of the custom pages, to the files.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns><see langword="true"/> when everything was written; <see langword="false"/> when something was refused (<see cref="Status"/> says what, and the drafts stay).</returns>
    public async Task<bool> ApplyAsync(CancellationToken cancellationToken = default)
    {
        Status = string.Empty;

        // Each draft is written once, in the order of the descriptors; a value that went back to what the scope inherits removes the entry instead of writing the same value.
        foreach (((string id, SettingScopes scope), object? value) in _drafts.ToArray())
        {
            if (_registry.Find(id) is not { } descriptor)
            {
                _ = _drafts.Remove((id, scope));

                continue;
            }

            bool isRemoval = _removals.Contains((id, scope)) || (scope != SettingScopes.Project && Equals(value, Baseline(descriptor, scope)));

            SettingsWriteResult result = isRemoval
                ? await _settings.ResetAsync(descriptor, scope, cancellationToken).ConfigureAwait(true)
                : await _settings.SetValueAsync(descriptor, value, scope, cancellationToken).ConfigureAwait(true);

            if (!result.Succeeded)
            {
                _logger.LogWarning("The setting {Id} was not saved: {Outcome} {Reason}", id, result.Outcome, result.Reason);
                Status = string.Format(CultureInfo.CurrentCulture, Labels.SaveFailedFormat, result.Reason ?? result.Outcome.ToString());
                RefreshAll();

                return false;
            }

            _ = _drafts.Remove((id, scope));
            _ = _removals.Remove((id, scope));
        }

        foreach (IOptionsCustomPage custom in _allPages.Select(static page => page.Custom).OfType<IOptionsCustomPage>())
        {
            if (await custom.ApplyAsync(cancellationToken).ConfigureAwait(true) is { } reason)
            {
                Status = string.Format(CultureInfo.CurrentCulture, Labels.SaveFailedFormat, reason);

                return false;
            }
        }

        RefreshAll();

        return true;
    }

    /// <summary>
    /// Writes what is changed and asks the window to close.
    /// </summary>
    /// <returns>A task that completes when the write is done.</returns>
    public async Task OkAsync()
    {
        if (await ApplyAsync().ConfigureAwait(true))
            CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Drops every draft and asks the window to close.
    /// </summary>
    public void Cancel()
    {
        DiscardDrafts();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Drops every draft, and what the custom pages hold, without closing the window.
    /// </summary>
    public void DiscardDrafts()
    {
        _drafts.Clear();
        _removals.Clear();

        foreach (OptionsPageViewModel page in _allPages)
            page.Custom?.Cancel();

        RefreshAll();
    }

    /// <summary>
    /// Resets the settings of the selected page, after the user said yes: the values leave the file of the scope that the window edits (the user file, or the file of the project) in
    /// one write, so the default takes over in the user scope and the value of the user in the project scope, and the drafts of the page are dropped. A page that the application
    /// builds itself resets what it holds when it implements <see cref="IOptionsResettablePage"/>.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns><see langword="true"/> when the page was reset; <see langword="false"/> when the user said no, the page cannot be reset or the write was refused (<see cref="Status"/> says why).</returns>
    public async Task<bool> ResetPageAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedPage is not { } page || !CanResetPage(page))
            return false;

        if (!await _options.ConfirmReset(page.Title).ConfigureAwait(true))
            return false;

        Status = string.Empty;

        string? reason;

        if (page.Custom is IOptionsResettablePage resettable)
        {
            reason = await resettable.ResetToDefaultsAsync(cancellationToken).ConfigureAwait(true);
        }
        else
        {
            SettingScopes scope = Scope == SettingScopes.Project ? SettingScopes.Project : SettingScopes.User;
            HashSet<string> owned = [.. _allPages.Select(static other => other.Custom).OfType<IOptionsCustomPage>().SelectMany(static custom => custom.OwnedSettingIds)];

            // Only what the page shows now: a setting that does not apply (another engine's, or a user-wide one of a language that this project does not use) and a setting that a custom page owns keep their values.
            SettingDescriptor[] descriptors = [.. page.Items
                .Where(item => item.IsApplicable && !owned.Contains(item.Descriptor.Id))
                .Select(static item => item.Descriptor)
                .Where(descriptor => descriptor.Scopes.HasFlag(scope))];

            SettingsWriteResult result = await ResetValuesAsync(page, descriptors, scope, cancellationToken).ConfigureAwait(true);

            // The staged edits of the page go with the values only once the write succeeded: a refused reset leaves the page as the user left it.
            if (result.Succeeded)
            {
                foreach (SettingDescriptor descriptor in descriptors)
                {
                    _ = _drafts.Remove((descriptor.Id, scope));
                    _ = _removals.Remove((descriptor.Id, scope));
                }
            }

            reason = result.Succeeded ? null : result.Reason ?? result.Outcome.ToString();
        }

        if (reason is not null)
        {
            _logger.LogWarning("The page {Page} was not reset: {Reason}", page.Id, reason);
            Status = string.Format(CultureInfo.CurrentCulture, Labels.SaveFailedFormat, reason);
        }

        RefreshAll();

        return reason is null;
    }

    // The boundary of the reset: a store may refuse a batch by an exception (the account and installation files cannot take one batch), which reaches the user as a message, not as an unhandled error.
    private async Task<SettingsWriteResult> ResetValuesAsync(OptionsPageViewModel page, SettingDescriptor[] descriptors, SettingScopes scope, CancellationToken cancellationToken)
    {
        try
        {
            return await _settings.ResetValuesAsync(descriptors, scope, cancellationToken).ConfigureAwait(true);
        }
        catch (ArgumentException exception)
        {
            _logger.LogError(exception, "The settings of the page {Page} were refused as one batch.", page.Id);

            // The sentence only: the exception adds the name of the parameter after it.
            string suffix = $" (Parameter '{exception.ParamName}')";
            string message = exception.ParamName is not null && exception.Message.EndsWith(suffix, StringComparison.Ordinal) ? exception.Message[..^suffix.Length] : exception.Message;

            return new SettingsWriteResult(SettingsWriteOutcome.Failed, message);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _settings.SettingChanged -= HandleSettingChanged;

        foreach (OptionsPageViewModel page in _allPages)
            page.Dispose();
    }

    internal object? GetDraftOrStored(OptionItemViewModel item)
    {
        SettingDescriptor descriptor = item.Descriptor;

        return TryGetScopeValue(descriptor, EditScope(descriptor), out object? value) ? value : Baseline(descriptor, EditScope(descriptor));
    }

    internal void SetDraft(OptionItemViewModel item, object? value)
    {
        SettingDescriptor descriptor = item.Descriptor;
        SettingScopes scope = EditScope(descriptor);

        _drafts[(descriptor.Id, scope)] = value;
        _ = _removals.Remove((descriptor.Id, scope));

        item.Refresh();
        UpdateAvailability();
        OnPropertyChanged(nameof(HasChanges));
        DraftChanged?.Invoke(this, EventArgs.Empty);
    }

    internal bool IsModified(OptionItemViewModel item)
    {
        SettingDescriptor descriptor = item.Descriptor;
        SettingScopes scope = EditScope(descriptor);

        if (!_drafts.TryGetValue((descriptor.Id, scope), out object? draft))
            return IsStoredModified(descriptor, scope);

        return scope == SettingScopes.Project ? !_removals.Contains((descriptor.Id, scope)) : !Equals(draft, Baseline(descriptor, scope));
    }

    // The user file marks a setting by its value, as VS Code's settings editor does when a value goes back to the default: a stored value that equals the default (written by the
    // View menu, by another window or by hand) is not a change, and the presence of the key decides nothing. An entry in the project file is a decision of the project, which a
    // later change of the user value does not move, so any entry there is a change, and Reset takes it out.
    private bool IsStoredModified(SettingDescriptor descriptor, SettingScopes scope)
    {
        if (!_settings.IsSet(descriptor, scope))
            return false;

        return scope == SettingScopes.Project || !Equals(_settings.GetStoredValue(descriptor, scope), Baseline(descriptor, scope));
    }

    internal void ResetItem(OptionItemViewModel item)
    {
        SettingDescriptor descriptor = item.Descriptor;
        SettingScopes scope = EditScope(descriptor);

        // The draft is the baseline, which Apply turns into the removal of the entry; a setting with no entry and no draft has nothing to reset.
        if (!IsModified(item))
            return;

        _drafts[(descriptor.Id, scope)] = Baseline(descriptor, scope);
        _ = _removals.Add((descriptor.Id, scope));

        item.Refresh();
        UpdateAvailability();
        OnPropertyChanged(nameof(HasChanges));
        DraftChanged?.Invoke(this, EventArgs.Empty);
    }

    internal string DescribeBaseline(OptionItemViewModel item)
    {
        SettingDescriptor descriptor = item.Descriptor;
        SettingScopes scope = EditScope(descriptor);
        string text = FormatValue(Baseline(descriptor, scope));

        string line = string.Format(CultureInfo.CurrentCulture, scope == SettingScopes.Project ? Labels.InheritedFormat : Labels.DefaultFormat, text);

        // A value in the project file beats the user file, so the person who edits their own value is told that it is not the one in force here.
        if (scope == SettingScopes.User && descriptor.Scopes.HasFlag(SettingScopes.Project) && _settings.IsSet(descriptor, SettingScopes.Project))
            line += Environment.NewLine + string.Format(CultureInfo.CurrentCulture, Labels.OverriddenFormat, FormatValue(_settings.GetStoredValue(descriptor, SettingScopes.Project)));

        return line;
    }

    internal string GetError(OptionItemViewModel item)
    {
        SettingDescriptor descriptor = item.Descriptor;

        return _drafts.TryGetValue((descriptor.Id, EditScope(descriptor)), out object? draft) && descriptor.ValidateValue(draft) is { } reason ? reason : string.Empty;
    }

    private static bool CanResetPage(OptionsPageViewModel page)
        => page.Custom is null ? page.Items.Any() : page.Custom is IOptionsResettablePage;

    private SettingScopes EditScope(SettingDescriptor descriptor)
        => Scope == SettingScopes.Project && descriptor.Scopes.HasFlag(SettingScopes.Project) ? SettingScopes.Project : SettingScopes.User;

    // What the scope falls back to: the default for the user file, the value of the user (draft or stored, else the default) for the project file.
    private object? Baseline(SettingDescriptor descriptor, SettingScopes scope)
    {
        if (scope == SettingScopes.Project && TryGetScopeValue(descriptor, SettingScopes.User, out object? user))
            return user;

        return descriptor.DefaultValue;
    }

    private bool TryGetScopeValue(SettingDescriptor descriptor, SettingScopes scope, out object? value)
    {
        if (_drafts.TryGetValue((descriptor.Id, scope), out value))
            return true;

        if (_settings.IsSet(descriptor, scope))
        {
            value = _settings.GetStoredValue(descriptor, scope);

            return value is not null || !descriptor.ValueType.IsValueType;
        }

        value = null;

        return false;
    }

    private string FormatValue(object? value)
        => value switch
        {
            bool flag => flag ? Labels.On : Labels.Off,
            string { Length: 0 } => "\"\"",
            IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture),
            null => string.Empty,
            _ => value.ToString() ?? string.Empty
        };

    private string Resolve(LocalizedText text)
        => _localization.TryGet(text.Key, out string? value) && !string.IsNullOrEmpty(value) ? value : text.English;

    // The drop-down of a list setting shows the label of each value; a list without labels shows the values.
    private IReadOnlyList<OptionChoice>? ResolveChoices(SettingDescriptor descriptor)
    {
        if (descriptor.Editor is not SettingEditorHint.Choice { Labels: { } labels } choice)
            return null;

        return [.. choice.Values.Select((value, index) => new OptionChoice(value, index < labels.Count ? Resolve(labels[index]) : value))];
    }

    private string ResolveKey(string key, string fallback)
        => _localization.TryGet(key, out string? value) && !string.IsNullOrEmpty(value) ? value : fallback;

    private void Build()
    {
        var pages = new List<OptionsPageViewModel>();

        foreach (IGrouping<string, SettingDescriptor> page in _registry.Descriptors.GroupBy(static descriptor => descriptor.Category.Split('/')[0], StringComparer.Ordinal))
        {
            if (!_options.IsPageAvailable(page.Key))
                continue;

            var groups = new List<OptionGroupViewModel>();

            foreach (IGrouping<string, SettingDescriptor> group in page.GroupBy(static descriptor => descriptor.Category, StringComparer.Ordinal))
            {
                string header = group.Key.Contains('/', StringComparison.Ordinal) ? ResolveKey(_options.KeyPrefix + "Group." + group.Key.Replace('/', '.'), group.Key[(group.Key.IndexOf('/', StringComparison.Ordinal) + 1)..]) : string.Empty;

                groups.Add(new OptionGroupViewModel(header, [.. group.Select(descriptor => new OptionItemViewModel(this, descriptor, Resolve(descriptor.Title), Resolve(descriptor.Description), ResolveChoices(descriptor)))]));
            }

            string pageId = page.Key;

            pages.Add(new OptionsPageViewModel(pageId, ResolveKey(_options.KeyPrefix + "Page." + pageId, pageId), groups, _options.PageOrder(pageId), () => _options.CreatePagePreview(pageId, this)));
        }

        pages.AddRange(_options.CustomPages.Select(custom => new OptionsPageViewModel(custom, this)));

        _allPages.AddRange(pages.OrderBy(static page => page.Order).ThenBy(static page => page.Title, StringComparer.CurrentCultureIgnoreCase));

        ApplySearch();
    }

    partial void OnSearchTextChanged(string value)
        => ApplySearch();

    partial void OnScopeChanged(SettingScopes value)
    {
        OnPropertyChanged(nameof(IsUserScope));
        OnPropertyChanged(nameof(IsProjectScope));
        ApplySearch();
        RefreshAll();
    }

    partial void OnSelectedPageChanged(OptionsPageViewModel? value)
    {
        if (!_isFiltering)
            _chosenPage = value;

        ResetPageCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanChooseScope));
    }

    // The search keeps the settings whose title, description or id contain every word, and the pages that hold one (or whose title or keywords match); the project scope
    // lists only the settings that allow it.
    private void ApplySearch()
    {
        string[] words = SearchText.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        bool everything = words.Length == 0;
        bool project = Scope == SettingScopes.Project;
        var visible = new List<OptionsPageViewModel>();

        foreach (OptionsPageViewModel page in _allPages)
        {
            bool pageMatches = !everything && words.All(word => page.Title.Contains(word, StringComparison.CurrentCultureIgnoreCase) || (page.Custom?.Keywords.Any(keyword => keyword.Contains(word, StringComparison.CurrentCultureIgnoreCase)) ?? false));

            foreach (OptionGroupViewModel group in page.Groups)
            {
                group.ApplySearch(item => item.IsApplicable && (!project || item.Descriptor.Scopes.HasFlag(SettingScopes.Project)) && (pageMatches || Matches(item, words)), everything && !project, static item => item.IsApplicable);
            }

            bool shown = page.Custom is { } custom ? (custom.Search(SearchText) || everything || pageMatches) && !project : page.Groups.Any(static group => group.IsVisible);

            // The keyboard shortcuts and the themes are the user's: the project file has no part in them.
            page.IsVisible = shown;

            if (shown)
                visible.Add(page);
        }

        // The list of the window drops its selection while it is filled again.
        _isFiltering = true;
        Pages.Clear();

        foreach (OptionsPageViewModel page in visible)
            Pages.Add(page);

        SelectedPage = _chosenPage is { } chosen && visible.Contains(chosen) ? chosen : visible.FirstOrDefault();
        _isFiltering = false;
        _chosenPage ??= SelectedPage;

        OnPropertyChanged(nameof(HasNoResults));
    }

    private static bool Matches(OptionItemViewModel item, string[] words)
        => words.All(word => item.Title.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || item.Description.Contains(word, StringComparison.CurrentCultureIgnoreCase)
            || item.Descriptor.Id.Contains(word, StringComparison.OrdinalIgnoreCase));

    // The availability follows the values, so a draft of one setting can switch another one on or off; the search then keeps or drops its row.
    private void UpdateAvailability()
    {
        bool changed = false;

        foreach (OptionItemViewModel item in _allPages.SelectMany(static page => page.Items))
        {
            OptionAvailability availability = _options.GetAvailability(item.Descriptor, GetEffectiveValue);

            if (item.IsApplicable != availability.IsApplicable)
            {
                item.IsApplicable = availability.IsApplicable;
                changed = true;
            }

            item.IsEnabled = availability.IsEnabled;
            item.Note = availability.Note;
        }

        if (changed)
            ApplySearch();
    }

    private void RefreshAll()
    {
        foreach (OptionItemViewModel item in _allPages.SelectMany(static page => page.Items))
            item.Refresh();

        UpdateAvailability();

        OnPropertyChanged(nameof(HasChanges));
        DraftChanged?.Invoke(this, EventArgs.Empty);
    }

    // A hand edit of a file, or a write of another part of the studio: the settings without a draft show the new value.
    private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (FindItem(e.Id) is { } item)
            item.Refresh();

        // A switch that another setting depends on (the scroll map under the minimap) can change from the View menu while the window is open.
        UpdateAvailability();

        DraftChanged?.Invoke(this, EventArgs.Empty);
    }
}
