using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.Languages;
using ScriptCatalogModel = TombLib.Scripting.Catalogs.ScriptCatalog;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Profiles;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// One row of the grid: the values of a catalog row and the text that the search reads.
/// </summary>
/// <param name="Row">The catalog row.</param>
/// <param name="SearchKey">Every value of the row, lower case, joined, computed once.</param>
internal sealed record CatalogRowItem(ScriptCatalogRow Row, string SearchKey)
{
	/// <summary>
	/// Gets the values of the row, in the order of the columns of its catalog.
	/// </summary>
	public IReadOnlyList<string> Values => Row.Values;
}

/// <summary>
/// One category of the catalog list: the catalog and what the drop-down shows of it.
/// </summary>
/// <param name="Catalog">The catalog.</param>
/// <param name="Rows">Its rows with their search keys.</param>
internal sealed record CatalogCategory(ScriptCatalogModel Catalog, IReadOnlyList<CatalogRowItem> Rows)
{
	/// <summary>
	/// Gets the text of the drop-down: the title and the number of rows.
	/// </summary>
	public string Display => $"{Catalog.Title} ({Rows.Count})";

	/// <summary>
	/// Gets the columns that the grid shows: every column but the long texts, which a row's details and the search read, and the grid never shows.
	/// </summary>
	public IReadOnlyList<ScriptCatalogColumn> GridColumns => [.. Catalog.Columns.Where(static column => column.Kind != ScriptCatalogColumnKind.LongText)];
}

/// <summary>
/// The view model of the Script Catalog (plan T18): the categories, the rows of the selected one, and the search.
/// </summary>
/// <remarks>
/// <para>
/// The categories come from the catalog sources of the engine profile (the TRNG reference: commands, mnemonics, slots, plugins). They load once, on the
/// thread pool, when the pane first needs them, and again when a plugin changes. A row is a plain record with a search key (every value, lower case): the search
/// is a case-insensitive substring over every column, long texts included, with no filter expression, so <c>[</c>, <c>]</c> and quotes need no escaping. The
/// search waits a short moment after the last key, so typing stays smooth in a list of a thousand rows. Switching the category keeps the search text and clears
/// the selected row.
/// </para>
/// </remarks>
internal sealed partial class ScriptCatalogViewModel : ObservableObject, IDisposable
{
	private static readonly TimeSpan s_searchDelay = TimeSpan.FromMilliseconds(200.0);

	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;

	private CancellationTokenSource? _search;
	private bool _isDisposed;

	[ObservableProperty]
	private CatalogCategory? _selectedCategory;

	[ObservableProperty]
	private CatalogRowItem? _selectedRow;

	[ObservableProperty]
	private string _searchText = string.Empty;

	[ObservableProperty]
	private string _footer = string.Empty;

	[ObservableProperty]
	private bool _isLoading;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalogViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose profile names the catalog sources.</param>
	/// <param name="bindings">The language bindings, which the sources read their reference data through.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="logger">The logger.</param>
	public ScriptCatalogViewModel(ScriptWorkspace workspace, LanguageBindingRegistry bindings, ILocalizationService localization, ILogger<ScriptCatalogViewModel> logger)
	{
		_workspace = workspace;
		_bindings = bindings;
		_localization = localization;
		_logger = logger;
	}

	/// <summary>
	/// Gets the categories, in the order of the profile.
	/// </summary>
	public ObservableCollection<CatalogCategory> Categories { get; } = [];

	/// <summary>
	/// Gets the rows of the selected category that match the search.
	/// </summary>
	public ObservableCollection<CatalogRowItem> Rows { get; } = [];

	/// <summary>
	/// Gets a value indicating whether the profile of the engine has no catalog, for the empty state.
	/// </summary>
	public bool HasNoCatalog => !IsLoading && Categories.Count == 0;

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization["~TombIDE.ScriptCatalog.Empty"];

	/// <summary>
	/// Loads the categories of the profile; the first one is selected.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the load.</param>
	/// <returns>A task that completes when the categories are in the list.</returns>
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

				if (ScriptCatalogSourceRegistry.Create(source, context) is { } created)
					sources.Add(created);
			}

			IReadOnlyList<ScriptCatalogModel> catalogs = await Task.Run(() => (IReadOnlyList<ScriptCatalogModel>)sources.SelectMany(static source => source.GetCatalogs()).ToList(), cancellationToken).ConfigureAwait(true);

			string? selectedId = SelectedCategory?.Catalog.Id;

			Categories.Clear();

			foreach (ScriptCatalogModel catalog in catalogs)
				Categories.Add(new CatalogCategory(catalog, [.. catalog.Rows.Select(static row => new CatalogRowItem(row, CreateSearchKey(row)))]));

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
	/// Applies the search to the selected category at once, without the pause of typing.
	/// </summary>
	public void ApplySearch()
	{
		Rows.Clear();

		if (SelectedCategory is not { } category)
		{
			Footer = string.Empty;

			return;
		}

		string needle = SearchText.Trim().ToLowerInvariant();
		IEnumerable<CatalogRowItem> matches = needle.Length == 0 ? category.Rows : category.Rows.Where(row => row.SearchKey.Contains(needle, StringComparison.Ordinal));

		foreach (CatalogRowItem row in matches)
			Rows.Add(row);

		Footer = _localization.Format("~TombIDE.ScriptCatalog.Footer", Rows.Count, category.Rows.Count);
	}

	/// <summary>
	/// Selects the next or the previous category, wrapping at the ends.
	/// </summary>
	/// <param name="step">The number of categories to move: positive for the next, negative for the previous.</param>
	public void MoveCategory(int step)
	{
		if (Categories.Count == 0)
			return;

		int index = SelectedCategory is { } current ? Categories.IndexOf(current) : 0;

		SelectedCategory = Categories[((index + step) % Categories.Count + Categories.Count) % Categories.Count];
	}

	/// <summary>
	/// Reads the catalog again, for a plugin that was added or removed.
	/// </summary>
	/// <returns>A task that completes when the categories are replaced.</returns>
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
		ApplySearch();
	}

	partial void OnSearchTextChanged(string value)
		=> _ = ApplySearchAfterPauseAsync();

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

	private static string CreateSearchKey(ScriptCatalogRow row)
		=> string.Join('\u0001', row.Values.Append(row.Description ?? string.Empty)).ToLowerInvariant();
}
