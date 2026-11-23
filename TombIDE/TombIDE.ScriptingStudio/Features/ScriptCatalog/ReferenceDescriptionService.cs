using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Shows the description of a reference and the table of a category in the reference split (plan T18): one preview tab that every lookup reuses, beside the code.
/// </summary>
/// <remarks>
/// <para>
/// A reference tab has the URI <c>reference:&lt;catalog&gt;/&lt;key&gt;</c> (<see cref="ReferenceUri"/>) and a description view made by the
/// <see cref="IReferenceDescriptionRenderer"/>; the pane of the Script Catalog never shows a description. A row with no description shows the WinForms text inline
/// ("No description found for the X flag."), so the lookup is never an empty tab and never a message box. The lookup from the editor (F12 on a command, a constant or a
/// value) asks the hover provider of the language for the word at the caret: a hexadecimal or a decimal value that the language maps to a flag (the first line of its hover)
/// opens the description of that flag; a value it cannot place says so, as WinForms did. The place of the caret joins the navigation history.
/// </para>
/// </remarks>
internal sealed class ReferenceDescriptionService : IStudioStartupStep, IDisposable
{
	private readonly ScriptCatalogViewModel _catalog;
	private readonly ReferenceGroupService _group;
	private readonly IReferenceDescriptionRenderer _renderer;
	private readonly DocumentSession _documents;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="ReferenceDescriptionService"/> class.
	/// </summary>
	/// <param name="catalog">The Script Catalog, whose requests this serves.</param>
	/// <param name="group">The reference group of the editor.</param>
	/// <param name="renderer">Draws a description.</param>
	/// <param name="documents">The documents, whose navigation history records a lookup.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="logger">The logger.</param>
	public ReferenceDescriptionService(
		ScriptCatalogViewModel catalog,
		ReferenceGroupService group,
		IReferenceDescriptionRenderer renderer,
		DocumentSession documents,
		ILocalizationService localization,
		ILogger<ReferenceDescriptionService> logger)
	{
		_catalog = catalog;
		_group = group;
		_renderer = renderer;
		_documents = documents;
		_localization = localization;
		_logger = logger;

		catalog.DescriptionRequested += HandleDescriptionRequested;
		catalog.TableRequested += HandleTableRequested;
	}

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public void Dispose()
	{
		_catalog.DescriptionRequested -= HandleDescriptionRequested;
		_catalog.TableRequested -= HandleTableRequested;
	}

	/// <summary>
	/// Shows the description of a row in the reference split: the long fields as labelled lines first, then the prose; a row with neither shows the missing-description text.
	/// </summary>
	/// <param name="category">The category of the row.</param>
	/// <param name="row">The row.</param>
	/// <returns>The reference tab.</returns>
	public EditorTab OpenEntry(CatalogCategory category, CatalogRowItem row)
	{
		string text = DescribeRow(category, row) is { Length: > 0 } described ? described : MissingText(row.Identity);

		return _group.Open(ReferenceUri.Create(category.Catalog.Id, row.Identity), new ReferenceTabContent(_renderer.Render(text), row.Identity));
	}

	/// <summary>
	/// Shows a message in the reference split in place of a description (a word the catalog does not know): never a message box, never an empty tab.
	/// </summary>
	/// <param name="keyword">The word.</param>
	/// <param name="message">The message.</param>
	/// <returns>The reference tab.</returns>
	public EditorTab OpenMessage(string keyword, string message)
		=> _group.Open(ReferenceUri.Create("lookup", keyword), new ReferenceTabContent(_renderer.Render(message), keyword));

	/// <summary>
	/// Shows the table of a category in the reference split.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <returns>The reference tab.</returns>
	public EditorTab OpenTable(CatalogCategory category)
	{
		var table = new CatalogTableView(category, _catalog.CopyTextToClipboard, index => _catalog.GetCopyLabel(category, index), _catalog.CopyRowLabel);

		return _group.Open(ReferenceUri.Create(category.Catalog.Id, "table"), new ReferenceTabContent(table, category.Catalog.Title));
	}

	/// <summary>
	/// Looks up the word at the caret of an editor in the Script Catalog and shows its description beside the code.
	/// </summary>
	/// <param name="view">The editor.</param>
	/// <returns><see langword="true"/> when the lookup showed something; <see langword="false"/> when the language has nothing to say about the word.</returns>
	public async Task<bool> LookupAsync(ScriptEditorView view)
	{
		ArgumentNullException.ThrowIfNull(view);

		if (view.Features?.Hover is not { } hover || view.DocumentUri is not { } uri)
			return false;

		int caret = view.Editor.CaretOffset;
		HoverInformation? information = await hover.GetHoverAsync(new HoverRequest(uri, view.Editor.Text, caret)).ConfigureAwait(true);

		string? keyword = KeywordOf(information, WordAt(view.Editor.Text, caret));

		if (keyword is null)
			return false;

		// The place the user stays in joins the navigation history before the reference opens.
		NavigationLocation? origin = view.NavigationObserver?.CreateLocation();
		using NavigationStep? step = origin is { } here ? _documents.History.BeginJump(here) : null;

		if (!_catalog.IsLoaded)
			await _catalog.LoadAsync().ConfigureAwait(true);

		if (FindEntry(keyword) is { } found)
			_ = OpenEntry(found.Category, found.Row);
		else
			_ = OpenMessage(keyword, MissingText(keyword));

		step?.Complete();

		return true;
	}

	/// <summary>
	/// Finds the row of a keyword in any category: the identity cell equals the word (ignoring case and a trailing <c>=</c>).
	/// </summary>
	/// <param name="keyword">The word.</param>
	/// <returns>The category and the row, or <see langword="null"/> when no row has that identity.</returns>
	public (CatalogCategory Category, CatalogRowItem Row)? FindEntry(string keyword)
	{
		string word = keyword.Trim().TrimEnd('=');

		foreach (CatalogCategory category in _catalog.Categories)
		{
			CatalogRowItem? row = category.Rows.FirstOrDefault(row => string.Equals(row.Identity.TrimEnd('='), word, StringComparison.OrdinalIgnoreCase));

			if (row is not null)
				return (category, row);
		}

		return null;
	}

	// A value that the language placed in a flag shows the flag first (its hover starts with the flag); a command, a constant or an OCB shows "For more information..." and
	// names the word; a header or a directive has no entry. With no hover, a hexadecimal or decimal value that the language could not place says so, as WinForms did.
	internal static string? KeywordOf(HoverInformation? information, string word)
	{
		if (information is null)
			return word.StartsWith('$') || (word.Length > 0 && word.All(char.IsDigit)) ? word : null;

		if (information.DefinitionDiscriminator is not null)
			return null;

		string content = information.Content.Value;
		string keyword = content.StartsWith("For more information", StringComparison.Ordinal)
			? information.SymbolName ?? string.Empty
			: content.Split('\n')[0].Trim();

		return keyword.Length == 0 ? null : keyword;
	}

	private static string WordAt(string text, int offset)
	{
		int start = Math.Clamp(offset, 0, text.Length);
		int end = start;

		while (start > 0 && IsWordCharacter(text[start - 1]))
			start--;

		while (end < text.Length && IsWordCharacter(text[end]))
			end++;

		return text[start..end];
	}

	private static bool IsWordCharacter(char character)
		=> char.IsLetterOrDigit(character) || character is '_' or '$';

	private static string DescribeRow(CatalogCategory category, CatalogRowItem row)
	{
		var lines = new List<string>();

		for (int i = 0; i < category.Catalog.Columns.Count && i < row.Values.Count; i++)
		{
			if (category.Catalog.Columns[i].Kind == ScriptCatalogColumnKind.LongText && !string.IsNullOrWhiteSpace(row.Values[i]))
				lines.Add(category.Catalog.Columns[i].Header + ": " + row.Values[i]);
		}

		string fields = string.Join(Environment.NewLine, lines);
		string prose = row.Row.Description ?? string.Empty;

		return fields.Length > 0 && prose.Length > 0 ? fields + Environment.NewLine + Environment.NewLine + prose : fields + prose;
	}

	// The texts of WinForms: a value the language could not place, or a name with no description.
	private string MissingText(string keyword)
	{
		if (keyword.StartsWith('$'))
			return _localization["~TombIDE.ScriptCatalog.NoHexValue"];

		if (keyword.All(char.IsDigit))
			return _localization["~TombIDE.ScriptCatalog.NoDecimalValue"];

		return _localization.Format("~TombIDE.ScriptCatalog.NoDescription", keyword.TrimEnd('=').ToUpperInvariant());
	}

	private void HandleDescriptionRequested(object? sender, CatalogRowEventArgs e)
	{
		try
		{
			_ = OpenEntry(e.Category, e.Row);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The description of {Row} could not be shown.", e.Row.Identity);
		}
	}

	private void HandleTableRequested(object? sender, CatalogCategoryEventArgs e)
	{
		try
		{
			_ = OpenTable(e.Category);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The table of {Category} could not be shown.", e.Category.Catalog.Title);
		}
	}
}
