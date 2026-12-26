using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// The texts of the Options window that are not settings: the window, the search box, the markers and the buttons. The application fills them from its string table; the
/// English defaults stand in until it does.
/// </summary>
public sealed record OptionsLabels
{
    /// <summary>Gets the title of the window.</summary>
    public string Title { get; init; } = "Options";

    /// <summary>Gets the hint of the search box.</summary>
    public string SearchHint { get; init; } = "Search the settings";

    /// <summary>Gets the tooltip of the clear button of the search box.</summary>
    public string ClearSearch { get; init; } = "Clear";

    /// <summary>Gets the text that the page shows when the search finds nothing.</summary>
    public string NoResults { get; init; } = "No setting matches the search.";

    /// <summary>Gets the name of the user scope.</summary>
    public string UserScope { get; init; } = "User";

    /// <summary>Gets the name of the project scope.</summary>
    public string ProjectScope { get; init; } = "This project";

    /// <summary>Gets the tooltip of the scope list.</summary>
    public string ScopeTip { get; init; } = "Where the changes are saved: for you, or in the file of the project, which its team shares.";

    /// <summary>Gets the format of the line under a control that names the default; <c>{0}</c> is the default.</summary>
    public string DefaultFormat { get; init; } = "Default: {0}";

    /// <summary>Gets the format of the line under a control of the project scope that names what it inherits; <c>{0}</c> is the value.</summary>
    public string InheritedFormat { get; init; } = "Your value: {0}";

    /// <summary>Gets the format of the second line under a control of the user scope that the project file overrides; <c>{0}</c> is the value of the project.</summary>
    public string OverriddenFormat { get; init; } = "This project sets {0}, which applies here.";

    /// <summary>Gets the tooltip of the marker of a changed setting.</summary>
    public string ModifiedTip { get; init; } = "This setting is not at its default.";

    /// <summary>Gets the tooltip of the reset button of a setting.</summary>
    public string ResetTip { get; init; } = "Reset this setting";

    /// <summary>Gets the caption of the button that resets the page to its defaults.</summary>
    public string ResetPage { get; init; } = "Reset to defaults";

    /// <summary>Gets the caption of the Apply button.</summary>
    public string Apply { get; init; } = "Apply";

    /// <summary>Gets the caption of the OK button.</summary>
    public string Ok { get; init; } = "OK";

    /// <summary>Gets the caption of the Cancel button.</summary>
    public string Cancel { get; init; } = "Cancel";

    /// <summary>Gets the text for the word "on" in a default.</summary>
    public string On { get; init; } = "on";

    /// <summary>Gets the text for the word "off" in a default.</summary>
    public string Off { get; init; } = "off";

    /// <summary>Gets the format of the message when a setting could not be saved; <c>{0}</c> is the reason.</summary>
    public string SaveFailedFormat { get; init; } = "The settings were not saved: {0}";
}

/// <summary>
/// Whether a setting applies now, and when it is shown but cannot be changed, why, such as a switch that depends on another one.
/// </summary>
public sealed record OptionAvailability
{
    /// <summary>Gets the answer for a setting that applies and can be changed.</summary>
    public static OptionAvailability Available { get; } = new();

    /// <summary>Gets whether the setting is listed at all.</summary>
    public bool IsApplicable { get; init; } = true;

    /// <summary>Gets whether the control can be changed now.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Gets the reason that the control is off, shown under it, or an empty text.</summary>
    public string Note { get; init; } = string.Empty;
}

/// <summary>
/// A page of the Options window that the application builds itself (the keyboard shortcuts, the color themes, the agent bridge): it sits among the generated pages and
/// takes part in the search, in Apply and in Cancel.
/// </summary>
public interface IOptionsCustomPage
{
    /// <summary>Gets the id of the page, which is its name in the list.</summary>
    string Id { get; }

    /// <summary>Gets the title of the page.</summary>
    string Title { get; }

    /// <summary>Gets the words that the search finds the page by, besides its title.</summary>
    IReadOnlyList<string> Keywords { get; }

    /// <summary>Gets the place of the page among the others; the generated pages are numbered by <see cref="OptionsViewModelOptions.PageOrder"/>.</summary>
    int Order { get; }

    /// <summary>Gets a value indicating whether the page holds changes that Apply would write.</summary>
    bool HasChanges { get; }

    /// <summary>
    /// Gets a value indicating whether what the page holds belongs to the user in every project (the keyboard shortcuts), so the window disables the choice of the scope while it is in front.
    /// </summary>
    bool IsPerUser
        => false;

    /// <summary>
    /// Gets the ids of the settings that the page owns: a generated page shows or hides them, but never resets them, because the reset of this page does (the theme belongs to the
    /// page of the themes, not to the page of the editor).
    /// </summary>
    IReadOnlyCollection<string> OwnedSettingIds
        => [];

    /// <summary>
    /// Gets a value indicating whether the content fills the page and scrolls its own lists (the table of the keyboard shortcuts). The window scrolls the content of every other page
    /// when it is taller than the window.
    /// </summary>
    bool FillsPage
        => false;

    /// <summary>
    /// Makes the content of the page.
    /// </summary>
    /// <param name="owner">The window, whose drafts the content can read.</param>
    /// <returns>The content.</returns>
    FrameworkElement CreateContent(OptionsViewModel owner);

    /// <summary>
    /// Narrows the content of the page to what the search box of the window holds (the keyboard page lists the commands that match).
    /// </summary>
    /// <param name="text">The text of the search box, or an empty text.</param>
    /// <returns><see langword="true"/> when the page holds something that matches, so the search keeps the page in the list.</returns>
    bool Search(string text);

    /// <summary>
    /// Writes the changes of the page.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>The reason that something could not be written, or <see langword="null"/>.</returns>
    Task<string?> ApplyAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Drops what the page holds that was not applied.
    /// </summary>
    void Cancel();
}

/// <summary>
/// A custom page that can put what it holds back to the defaults, for the button that resets a page.
/// </summary>
public interface IOptionsResettablePage : IOptionsCustomPage
{
    /// <summary>
    /// Writes the defaults of the page: what the page holds goes back to what an installation without a choice of the user has, and what it staged and did not apply is dropped.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>The reason that something could not be written, or <see langword="null"/>.</returns>
    Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// A group of settings of a page: a titled box.
/// </summary>
public sealed partial class OptionGroupViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isVisible = true;

    internal OptionGroupViewModel(string header, IReadOnlyList<OptionItemViewModel> items)
    {
        Header = header;
        Items = items;
    }

    /// <summary>
    /// Gets the title of the box, or an empty text for a group without one.
    /// </summary>
    public string Header { get; }

    /// <summary>
    /// Gets the settings of the group.
    /// </summary>
    public IReadOnlyList<OptionItemViewModel> Items { get; }

    internal void ApplySearch(Func<OptionItemViewModel, bool> matches, bool everything, Func<OptionItemViewModel, bool> isApplicable)
    {
        foreach (OptionItemViewModel item in Items)
            item.IsVisible = everything ? isApplicable(item) : matches(item);

        IsVisible = Items.Any(static item => item.IsVisible);
    }
}

/// <summary>
/// A page of the Options window: the generated groups of one category, or a custom page.
/// </summary>
public sealed partial class OptionsPageViewModel : ObservableObject, IDisposable
{
    private readonly Lazy<FrameworkElement?>? _content;
    private readonly Lazy<FrameworkElement?>? _shownContent;

    [ObservableProperty]
    private bool _isVisible = true;

    private readonly Lazy<FrameworkElement?>? _preview;

    internal OptionsPageViewModel(string id, string title, IReadOnlyList<OptionGroupViewModel> groups, int order, Func<FrameworkElement?>? createPreview = null)
    {
        _preview = createPreview is null ? null : new Lazy<FrameworkElement?>(createPreview);
        Id = id;
        Title = title;
        Groups = groups;
        Order = order;
    }

    internal OptionsPageViewModel(IOptionsCustomPage custom, OptionsViewModel owner)
    {
        Id = custom.Id;
        Title = custom.Title;
        Groups = [];
        Order = custom.Order;
        Custom = custom;

        var content = new Lazy<FrameworkElement?>(() => custom.CreateContent(owner));

        _content = content;

        // Each page has a scroll viewer of its own, so it keeps its place while the user looks at another page.
        _shownContent = new Lazy<FrameworkElement?>(() => custom.FillsPage
            ? content.Value
            : new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content.Value });
    }

    /// <summary>
    /// Gets the id of the page: the first part of the category of its settings.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the title of the page.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the groups of a generated page.
    /// </summary>
    public IReadOnlyList<OptionGroupViewModel> Groups { get; }

    /// <summary>
    /// Gets the place of the page in the list.
    /// </summary>
    public int Order { get; }

    /// <summary>
    /// Gets the custom page, or <see langword="null"/> for a generated one.
    /// </summary>
    public IOptionsCustomPage? Custom { get; }

    /// <summary>
    /// Gets the content of a custom page, made when the page is first shown, in a scroll viewer unless the page scrolls by itself (<see cref="IOptionsCustomPage.FillsPage"/>).
    /// </summary>
    public FrameworkElement? CustomContent => _shownContent?.Value;

    /// <summary>
    /// Gets the live preview under the settings of a generated page, made when the page is first shown, or <see langword="null"/> for a page with none.
    /// </summary>
    public FrameworkElement? PreviewContent => _preview?.Value;

    /// <summary>
    /// Disposes the content and the preview that were made, which hold editors and subscriptions. The window does it when it closes: a page that the user leaves and comes back to keeps
    /// its content, so the content must not end its life when it is only taken out of the window.
    /// </summary>
    public void Dispose()
    {
        if (_content is { IsValueCreated: true, Value: IDisposable content })
            content.Dispose();

        if (_preview is { IsValueCreated: true, Value: IDisposable preview })
            preview.Dispose();

        if (Custom is IDisposable custom)
            custom.Dispose();
    }

    /// <summary>
    /// Gets every setting of the page.
    /// </summary>
    public IEnumerable<OptionItemViewModel> Items => Groups.SelectMany(static group => group.Items);

    /// <summary>
    /// Gets a value indicating whether a search that finds nothing on a generated page shows the text for it.
    /// </summary>
    public bool IsGenerated => Custom is null;
}
