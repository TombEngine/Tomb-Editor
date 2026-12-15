using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.WPF.Services.Abstract;
using ScriptCatalogModel = TombLib.Scripting.Catalogs.ScriptCatalog;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// One row of a catalog with what the pane needs of it: the search key, the identity cell and the keys the grid sorts by.
/// </summary>
/// <param name="Row">The row of the catalog.</param>
/// <param name="SearchKey">Every value and the description in one lower-case text, which the search looks into.</param>
/// <param name="Identity">The identity cell of the row (the name that a lookup finds it by).</param>
/// <param name="SortKeys">One key for each column: a number sorts as a number, a text as a text.</param>
internal sealed record CatalogRowItem(ScriptCatalogRow Row, string SearchKey, string Identity, IReadOnlyList<string> SortKeys)
{
	/// <summary>
	/// Gets the raw values of the row, one for each column of the catalog (the long texts included).
	/// </summary>
	public IReadOnlyList<string> Values => Row.Values;

	/// <summary>
	/// Gets the identity cell with a break opportunity after each underscore, so a long macro wraps in a narrow cell; a copy uses the raw value.
	/// </summary>
	public string DisplayIdentity => Identity.Replace("_", "_\u200B", StringComparison.Ordinal);

	/// <summary>
	/// Returns the identity of the row, which is the name that a screen reader reads for it.
	/// </summary>
	/// <returns>The identity.</returns>
	public override string ToString()
		=> Identity;
}

/// <summary>
/// A category of the Script Catalog: a catalog with its rows.
/// </summary>
/// <param name="Catalog">The catalog.</param>
/// <param name="Rows">The rows with their search keys.</param>
internal sealed record CatalogCategory(ScriptCatalogModel Catalog, IReadOnlyList<CatalogRowItem> Rows)
{
	/// <summary>
	/// Gets the text of the category in the drop-down: its title and the number of rows.
	/// </summary>
	public string Display => $"{Catalog.Title} ({Rows.Count})";

	/// <summary>
	/// Gets the columns the grid of the pane shows: every column except the long texts (a long text is read in the reference split, never in a cell).
	/// </summary>
	public IReadOnlyList<ScriptCatalogColumn> GridColumns => [.. Catalog.Columns.Where(static column => column.Kind != ScriptCatalogColumnKind.LongText)];

	/// <summary>
	/// Gets the position of the identity column among the columns of the catalog.
	/// </summary>
	public int IdentityIndex => Math.Max(0, Catalog.Columns.ToList().FindIndex(static column => column.Kind == ScriptCatalogColumnKind.Identity));

	/// <summary>
	/// Gets the position of the column that Ctrl+C copies by default.
	/// </summary>
	public int DefaultCopyIndex => Math.Max(0, Catalog.Columns.ToList().FindIndex(column => string.Equals(column.Id, Catalog.CopyColumnId, StringComparison.Ordinal)));
}

/// <summary>
/// A row of a category that a request is about.
/// </summary>
/// <param name="category">The category.</param>
/// <param name="row">The row.</param>
/// <param name="isOpenRequest">Whether the user opened the row, rather than looked at it.</param>
internal sealed class CatalogRowEventArgs(CatalogCategory category, CatalogRowItem row, bool isOpenRequest = false) : EventArgs
{
	/// <summary>Gets the category.</summary>
	public CatalogCategory Category { get; } = category;

	/// <summary>Gets the row.</summary>
	public CatalogRowItem Row { get; } = row;

	/// <summary>
	/// Gets a value indicating whether the user opened the row (a double click, Enter or the menu) rather than looked at it (the selection that follows while the Description toggle is on).
	/// </summary>
	public bool IsOpenRequest { get; } = isOpenRequest;
}

/// <summary>
/// A category that a request is about.
/// </summary>
/// <param name="category">The category.</param>
internal sealed class CatalogCategoryEventArgs(CatalogCategory category) : EventArgs
{
	/// <summary>Gets the category.</summary>
	public CatalogCategory Category { get; } = category;
}

/// <summary>
/// Another category that has matches for the search, shown as a link when the selected category has none.
/// </summary>
/// <param name="Category">The category.</param>
/// <param name="Count">The number of matching rows.</param>
internal sealed record CatalogMatchLink(CatalogCategory Category, int Count)
{
	/// <summary>
	/// Gets the text of the link: the title and the number of matches.
	/// </summary>
	public string Display => $"{Category.Catalog.Title} ({Count})";
}

/// <summary>
/// The view model of the Script Catalog pane (plan T18): the categories of every catalog source of the engine profile, the selected category and row, the search over
/// every value, the current column that Ctrl+C copies, and the copy and open requests.
/// </summary>
/// <remarks>
/// <para>
/// The catalogs are read once on the thread pool. A row is a plain record with a precomputed lower-case search key, so the search is a substring test without a
/// <c>DataView.RowFilter</c> (the old filter broke on brackets). The search runs 200 ms after the last key; a change of category keeps the text and clears the selected
/// row. The grid never gets a long-text column. The pane copies raw values: Ctrl+C the current column of the selected row (the footer names it; it starts as the column
/// the catalog calls its copy column), Ctrl+Shift+C the whole row tab separated, and the context menu a column of the row by name. The description of a row and the
/// table of a category open in the reference split (<c>ReferenceDescriptionService</c> answers the requests); the pane shows no description.
/// </para>
/// </remarks>
internal sealed partial class ScriptCatalogViewModel : ObservableObject, IDisposable
{
	private static readonly TimeSpan s_searchDelay = TimeSpan.FromMilliseconds(200.0);

	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly ILocalizationService _localization;
	private readonly ITextClipboard _clipboard;
	private readonly ILogger _logger;
	private readonly IrisScriptLabels _irisScriptLabels;

	private CancellationTokenSource? _search;
	private bool _isDisposed;

	[ObservableProperty]
	private CatalogCategory? _selectedCategory;

	[ObservableProperty]
	private CatalogRowItem? _selectedRow;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CurrentColumnHeader))]
	private int _currentColumnIndex;

	[ObservableProperty]
	private string _searchText = string.Empty;

	[ObservableProperty]
	private string _footer = string.Empty;

	[ObservableProperty]
	private bool _isLoading;

	[ObservableProperty]
	private bool _isDescriptionOpen;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalogViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose profile names the catalog sources.</param>
	/// <param name="bindings">The language bindings, whose reference data a source reads.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="clipboard">The clipboard.</param>
	/// <param name="irisScriptLabels">The texts of the IrisScript catalogs, which the sources produce themselves (the description of a variable placeholder).</param>
	/// <param name="logger">The logger.</param>
	public ScriptCatalogViewModel(ScriptWorkspace workspace, LanguageBindingRegistry bindings, ILocalizationService localization, ITextClipboard clipboard, IrisScriptLabels irisScriptLabels, ILogger<ScriptCatalogViewModel> logger)
	{
		_workspace = workspace;
		_bindings = bindings;
		_localization = localization;
		_clipboard = clipboard;
		_irisScriptLabels = irisScriptLabels;
		_logger = logger;
	}

	/// <summary>
	/// Occurs when the description of a row was asked for (the Description button, a double-click).
	/// </summary>
	public event EventHandler<CatalogRowEventArgs>? DescriptionRequested;

	/// <summary>
	/// Occurs when the table of a category was asked for (the Open as table button).
	/// </summary>
	public event EventHandler<CatalogCategoryEventArgs>? TableRequested;

	/// <summary>
	/// Gets the categories, one for each catalog of the engine profile.
	/// </summary>
	public ObservableCollection<CatalogCategory> Categories { get; } = [];

	/// <summary>
	/// Gets the rows of the selected category that match the search.
	/// </summary>
	public ObservableCollection<CatalogRowItem> Rows { get; } = [];

	/// <summary>
	/// Gets the other categories that have matches for the search, while the selected one has none (the search never switches the category by itself).
	/// </summary>
	public ObservableCollection<CatalogMatchLink> OtherMatches { get; } = [];

	/// <summary>
	/// Gets a value indicating whether the selected category has descriptions or long fields to show in the reference split.
	/// </summary>
	public bool CanShowDescription => SelectedCategory is { } category && (category.Catalog.HasDescriptions || category.Catalog.Columns.Any(static column => column.Kind == ScriptCatalogColumnKind.LongText));

	/// <summary>
	/// Gets a value indicating whether the search found nothing in the selected category.
	/// </summary>
	public bool HasNoMatch => !IsLoading && SelectedCategory is not null && Rows.Count == 0 && SearchText.Trim().Length > 0;

	/// <summary>
	/// Gets the text of the empty result.
	/// </summary>
	public string NoMatchText => _localization["~TombIDE.ScriptCatalog.NoMatch"];

	/// <summary>
	/// Gets the label of the search box: "Search" and the title of the selected category.
	/// </summary>
	public string SearchLabel => _localization.Format("~TombIDE.ScriptCatalog.Search", SelectedCategory?.Catalog.Title ?? string.Empty);

	/// <summary>
	/// Gets the tooltip of the Description toggle.
	/// </summary>
	public string DescriptionTip => _localization["~TombIDE.ScriptCatalog.DescriptionTip"];

	/// <summary>
	/// Gets the tooltip of the Open as table button.
	/// </summary>
	public string OpenAsTableTip => _localization["~TombIDE.ScriptCatalog.OpenAsTableTip"];

	/// <summary>
	/// Gets the label of the "Copy row" item.
	/// </summary>
	public string CopyRowLabel => _localization["~TombIDE.ScriptCatalog.CopyRow"];

	/// <summary>
	/// Gets the short label that the details of a row give a hidden column.
	/// </summary>
	/// <param name="columnId">The id of the column.</param>
	/// <returns>The label, or <see langword="null"/> for a column that is labeled with its header.</returns>
	public string? GetShortHeader(string columnId)
		=> columnId switch
		{
			"hex" => _localization["~TombIDE.ScriptCatalog.ShortHeaders.Hex"],
			"decimal" => _localization["~TombIDE.ScriptCatalog.ShortHeaders.Dec"],
			_ => null
		};

	/// <summary>
	/// Gets the label of the "Open description" item.
	/// </summary>
	public string OpenDescriptionLabel => _localization["~TombIDE.ScriptCatalog.OpenDescription"];

	/// <summary>
	/// Gets a value indicating whether the catalogs were read.
	/// </summary>
	public bool IsLoaded { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the profile has no catalog, for the empty state.
	/// </summary>
	public bool HasNoCatalog => !IsLoading && Categories.Count == 0;

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization["~TombIDE.ScriptCatalog.Empty"];

	/// <summary>
	/// Gets the hint of the footer: the column that Ctrl+C copies now, and the keys of the row.
	/// </summary>
	public string HintText => SelectedCategory is null ? string.Empty : _localization.Format("~TombIDE.ScriptCatalog.CopyHint", CurrentColumnHeader);

	/// <summary>
	/// Gets the header of the column that Ctrl+C copies now.
	/// </summary>
	public string CurrentColumnHeader => SelectedCategory is { } category && CurrentColumnIndex >= 0 && CurrentColumnIndex < category.Catalog.Columns.Count ? category.Catalog.Columns[CurrentColumnIndex].Header : string.Empty;

	/// <summary>
	/// Reads the catalogs of every source of the profile.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>A task that completes when the categories are listed.</returns>
	public async Task LoadAsync(CancellationToken cancellationToken = default)
	{
		IsLoading = true;
		OnPropertyChanged(nameof(HasNoCatalog));

		try
		{
			// The binding context is read here (UI thread); the reference data is read on the thread pool.
			var sources = new List<IScriptCatalogSource>();

			foreach (CatalogSource source in _workspace.Profile.Catalogs)
			{
				LanguageBindingContext? context = source.Language is { } language ? _bindings.GetBindings(language).FirstOrDefault()?.Context : null;

				if (ScriptCatalogSourceRegistry.Create(source, context, _irisScriptLabels) is { } created)
					sources.Add(created);
			}

			IReadOnlyList<ScriptCatalogModel> catalogs = await Task.Run(() => (IReadOnlyList<ScriptCatalogModel>)sources.SelectMany(static source => source.GetCatalogs()).ToList(), cancellationToken).ConfigureAwait(true);

			string? selectedId = SelectedCategory?.Catalog.Id;

			Categories.Clear();

			foreach (ScriptCatalogModel catalog in catalogs)
				Categories.Add(CreateCategory(catalog));

			IsLoaded = true;
			SelectedCategory = Categories.FirstOrDefault(category => category.Catalog.Id == selectedId) ?? Categories.FirstOrDefault();
		}
		catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The Script Catalog could not be loaded.");
		}
		finally
		{
			IsLoading = false;
			OnPropertyChanged(nameof(HasNoCatalog));
		}
	}

	/// <summary>
	/// Applies the search to the selected category now.
	/// </summary>
	public void ApplySearch()
	{
		Rows.Clear();

		if (SelectedCategory is not { } category)
		{
			Footer = string.Empty;

			return;
		}

		string[] terms = SplitTerms(SearchText);

		foreach (CatalogRowItem row in category.Rows.Where(row => Matches(row, terms)))
			Rows.Add(row);

		OtherMatches.Clear();

		// An empty result lists the other categories that have matches; the search never switches the category by itself.
		if (Rows.Count == 0 && terms.Length > 0)
		{
			foreach (CatalogCategory other in Categories.Where(other => !ReferenceEquals(other, category)))
			{
				int count = other.Rows.Count(row => Matches(row, terms));

				if (count > 0)
					OtherMatches.Add(new CatalogMatchLink(other, count));
			}
		}

		OnPropertyChanged(nameof(HasNoMatch));
		UpdateFooter();
	}

	/// <summary>
	/// Selects the category a number of places further, wrapping round (Ctrl+PageUp, Ctrl+PageDown).
	/// </summary>
	/// <param name="step">The number of places; negative goes back.</param>
	public void MoveCategory(int step)
	{
		if (Categories.Count == 0)
			return;

		int index = SelectedCategory is { } current ? Categories.IndexOf(current) : 0;

		SelectedCategory = Categories[((index + step) % Categories.Count + Categories.Count) % Categories.Count];
	}

	/// <summary>
	/// Makes a column of the selected category the one that Ctrl+C copies.
	/// </summary>
	/// <param name="columnIndex">The position of the column among the columns of the catalog.</param>
	public void SetCurrentColumn(int columnIndex)
	{
		if (SelectedCategory is { } category && columnIndex >= 0 && columnIndex < category.Catalog.Columns.Count)
			CurrentColumnIndex = columnIndex;
	}

	/// <summary>
	/// Copies a value of the selected row to the clipboard, as the raw text.
	/// </summary>
	/// <param name="columnIndex">The position of the column among the columns of the catalog.</param>
	public void CopyColumn(int columnIndex)
	{
		if (SelectedRow is { } row && columnIndex >= 0 && columnIndex < row.Values.Count)
			_clipboard.SetText(row.Values[columnIndex]);
	}

	/// <summary>
	/// Gets the label of the item that copies a column: "Copy" and the header of the column.
	/// </summary>
	/// <param name="columnIndex">The position of the column among the columns of the catalog.</param>
	/// <returns>The label.</returns>
	public string GetCopyLabel(int columnIndex)
		=> SelectedCategory is { } category ? GetCopyLabel(category, columnIndex) : string.Empty;

	/// <summary>
	/// Gets the label of the item that copies a column of a category.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <param name="columnIndex">The position of the column among the columns of the catalog.</param>
	/// <returns>The label.</returns>
	public string GetCopyLabel(CatalogCategory category, int columnIndex)
		=> columnIndex >= 0 && columnIndex < category.Catalog.Columns.Count
			? _localization.Format("~TombIDE.ScriptCatalog.CopyColumn", category.Catalog.Columns[columnIndex].Header)
			: string.Empty;

	/// <summary>
	/// Moves the selected row up or down in the list that the search shows (Up and Down in the search box).
	/// </summary>
	/// <param name="step">The number of rows; negative goes up.</param>
	public void MoveSelection(int step)
	{
		if (Rows.Count == 0)
			return;

		int index = SelectedRow is { } current ? Rows.IndexOf(current) : -1;

		SelectedRow = Rows[Math.Clamp(index + step, 0, Rows.Count - 1)];
	}

	/// <summary>
	/// Selects the next row (Down in the search box).
	/// </summary>
	[RelayCommand]
	public void SelectNextRow()
		=> MoveSelection(1);

	/// <summary>
	/// Selects the previous row (Up in the search box).
	/// </summary>
	[RelayCommand]
	public void SelectPreviousRow()
		=> MoveSelection(-1);

	/// <summary>
	/// Clears the search (Esc in the search box).
	/// </summary>
	[RelayCommand]
	public void ClearSearch()
	{
		SearchText = string.Empty;
		ApplySearch();
	}

	/// <summary>
	/// Selects another category from a link of the empty result; the search text stays.
	/// </summary>
	/// <param name="link">The link.</param>
	[RelayCommand]
	public void ShowMatches(CatalogMatchLink? link)
	{
		if (link is not null)
			SelectedCategory = link.Category;
	}

	/// <summary>
	/// Copies the value of the current column of the selected row (Ctrl+C).
	/// </summary>
	[RelayCommand]
	public void CopyCell()
		=> CopyColumn(CurrentColumnIndex);

	/// <summary>
	/// Copies every value of the selected row, tab separated (Ctrl+Shift+C).
	/// </summary>
	[RelayCommand]
	public void CopyRow()
	{
		if (SelectedRow is { } row)
			_clipboard.SetText(string.Join('\t', row.Values));
	}

	/// <summary>
	/// Puts text on the clipboard (the table of the reference split copies through the same seam).
	/// </summary>
	/// <param name="text">The text.</param>
	public void CopyTextToClipboard(string text)
		=> _clipboard.SetText(text);

	/// <summary>
	/// Opens the description of the selected row in the reference split (a double click, Enter or the menu): with the setting that gives each item a tab, the tab is kept.
	/// </summary>
	[RelayCommand]
	public void OpenDescription()
		=> RequestDescription(isOpenRequest: true);

	/// <summary>
	/// Asks for the table of the selected category in the reference split.
	/// </summary>
	[RelayCommand]
	public void OpenAsTable()
	{
		if (SelectedCategory is { } category)
			TableRequested?.Invoke(this, new CatalogCategoryEventArgs(category));
	}

	/// <summary>
	/// Reads the catalogs again.
	/// </summary>
	/// <returns>A task that completes when the categories are listed.</returns>
	[RelayCommand]
	public Task RefreshAsync()
		=> LoadAsync();

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_search?.Cancel();
		_search?.Dispose();
	}

	partial void OnSelectedCategoryChanged(CatalogCategory? value)
	{
		SelectedRow = null;
		CurrentColumnIndex = value?.DefaultCopyIndex ?? 0;

		OnPropertyChanged(nameof(CanShowDescription));
		OnPropertyChanged(nameof(SearchLabel));

		ApplySearch();
	}

	partial void OnSelectedRowChanged(CatalogRowItem? value)
	{
		// While the Description toggle is on, the reference split follows the selection.
		if (IsDescriptionOpen && value is not null)
			RequestDescription(isOpenRequest: false);
	}

	partial void OnIsDescriptionOpenChanged(bool value)
	{
		if (value && SelectedRow is not null)
			RequestDescription(isOpenRequest: false);
	}

	partial void OnCurrentColumnIndexChanged(int value)
		=> UpdateFooter();

	partial void OnSearchTextChanged(string value)
		=> _ = ApplySearchAfterPauseAsync();

	// A look (the selection that follows) shows the preview tab; an open request keeps the tab when the setting says so, which the service decides.
	private void RequestDescription(bool isOpenRequest)
	{
		if (SelectedCategory is { } category && SelectedRow is { } row)
			DescriptionRequested?.Invoke(this, new CatalogRowEventArgs(category, row, isOpenRequest));
	}

	private static CatalogCategory CreateCategory(ScriptCatalogModel catalog)
	{
		int identity = Math.Max(0, catalog.Columns.ToList().FindIndex(static column => column.Kind == ScriptCatalogColumnKind.Identity));

		return new CatalogCategory(catalog, [.. catalog.Rows.Select(row => new CatalogRowItem(row, CreateSearchKey(row), row.Values.Count > identity ? row.Values[identity] : string.Empty, CreateSortKeys(catalog, row)))]);
	}

	// A number sorts as a number (decimal, or hexadecimal with a dollar sign or 0x; the sign is folded into the key), a text as a lower-case text.
	private static IReadOnlyList<string> CreateSortKeys(ScriptCatalogModel catalog, ScriptCatalogRow row)
	{
		string[] keys = new string[row.Values.Count];

		for (int i = 0; i < keys.Length; i++)
		{
			string value = row.Values[i];

			keys[i] = i < catalog.Columns.Count && catalog.Columns[i].Kind == ScriptCatalogColumnKind.Number && TryParseNumber(value, out long number)
				? unchecked((ulong)(number ^ long.MinValue)).ToString("D20", CultureInfo.InvariantCulture)
				: value.ToLowerInvariant();
		}

		return keys;
	}

	private static bool TryParseNumber(string text, out long number)
	{
		string value = text.Trim();

		if (value.StartsWith('$') && long.TryParse(value[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number))
			return true;

		if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && long.TryParse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number))
			return true;

		return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
	}

	// The search is split on spaces and underscores, and every part must be found, in any column (the long fields included).
	private static string[] SplitTerms(string text)
		=> text.Trim().ToLowerInvariant().Split([' ', '_'], StringSplitOptions.RemoveEmptyEntries);

	private static bool Matches(CatalogRowItem row, string[] terms)
		=> terms.All(term => row.SearchKey.Contains(term, StringComparison.Ordinal));

	// A description that is made from the labels is left out of the key: its words ("code", "script") are in every row.
	private static string CreateSearchKey(ScriptCatalogRow row)
		=> string.Join('\u0001', row.Values.Append(row.IsDescriptionDerived ? string.Empty : row.Description ?? string.Empty)).ToLowerInvariant();

	private void UpdateFooter()
	{
		OnPropertyChanged(nameof(HintText));

		if (SelectedCategory is not { } category)
		{
			Footer = string.Empty;

			return;
		}

		Footer = _localization.Format("~TombIDE.ScriptCatalog.Footer", Rows.Count, category.Rows.Count);
	}

	private async Task ApplySearchAfterPauseAsync()
	{
		_search?.Cancel();
		_search?.Dispose();

		var source = new CancellationTokenSource();

		_search = source;

		try
		{
			await Task.Delay(s_searchDelay, source.Token).ConfigureAwait(true);

			if (!_isDisposed)
				ApplySearch();
		}
		catch (OperationCanceledException)
		{
			// The user typed again; the newer call applies the search.
		}
	}
}
