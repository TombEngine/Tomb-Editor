using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.IrisScript.Types;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Shows the description of a reference and the table of a category in the reference split (plan T18), beside the code: a description is the preview tab that every
/// lookup reuses, and a table is a kept tab that a description never replaces (the preview model of VS Code). With the setting that gives each item a tab of its own
/// (<see cref="StudioSettings.CatalogItemsOpenIn"/>), the description of an item that the user opens (a double click, Enter, the menu) is a kept tab too.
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
internal sealed class ReferenceDescriptionService : IStudioStartupStep, IDefinitionFallback, IDisposable
{
	private readonly ScriptCatalogViewModel _catalog;
	private readonly ReferenceGroupService _group;
	private readonly IReferenceDescriptionRenderer _renderer;
	private readonly DocumentSession _documents;
	private readonly ScriptWorkspace _workspace;
	private readonly ILocalizationService _localization;
	private readonly ISettings _settings;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="ReferenceDescriptionService"/> class.
	/// </summary>
	/// <param name="catalog">The Script Catalog, whose requests this serves.</param>
	/// <param name="group">The reference group of the editor.</param>
	/// <param name="renderer">Draws a description.</param>
	/// <param name="documents">The documents, whose navigation history records a lookup.</param>
	/// <param name="workspace">The workspace, whose profile says which languages a catalog serves.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="settings">The settings, which say whether an item of the catalog opens in the preview tab or in a tab of its own.</param>
	/// <param name="logger">The logger.</param>
	public ReferenceDescriptionService(
		ScriptCatalogViewModel catalog,
		ReferenceGroupService group,
		IReferenceDescriptionRenderer renderer,
		DocumentSession documents,
		ScriptWorkspace workspace,
		ILocalizationService localization,
		ISettings settings,
		ILogger<ReferenceDescriptionService> logger)
	{
		_catalog = catalog;
		_group = group;
		_renderer = renderer;
		_documents = documents;
		_workspace = workspace;
		_localization = localization;
		_settings = settings;
		_logger = logger;

		catalog.DescriptionRequested += HandleDescriptionRequested;
		catalog.TableRequested += HandleTableRequested;

		// The hover card of a symbol gets its "Open in Script Catalog" link from here.
		documents.HoverLinkFactory = CreateHoverLink;
		documents.HoverLinkOpener = OpenHoverLinkAsync;
	}

	/// <summary>
	/// The scheme of the link of the hover card; the host that clicks it is this service.
	/// </summary>
	internal const string LinkScheme = "tide-catalog";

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

		_documents.HoverLinkFactory = null;
		_documents.HoverLinkOpener = null;
	}

	/// <summary>
	/// Determines whether a catalog of the engine serves the language of a binding.
	/// </summary>
	/// <param name="binding">The binding of a document, or <see langword="null"/> for a file that no binding owns.</param>
	/// <returns><see langword="true"/> when the lookup in the catalog means something for the language.</returns>
	public bool HasCatalogFor(ActiveBinding? binding)
		=> binding is not null && _workspace.Profile.Catalogs.Any(source => source.Language is null || source.Language == binding.Language.Id);

	/// <summary>
	/// Shows the description of a row in the reference split: the long fields as labeled lines first, then the prose; a row with neither shows the missing-description text.
	/// </summary>
	/// <param name="category">The category of the row.</param>
	/// <param name="row">The row.</param>
	/// <param name="activate">Whether the description takes the focus (a request from the table, whose own tab has it); by default the focus stays where it is.</param>
	/// <param name="isOpenRequest">
	/// Whether the user opened the row (a double click, Enter or the menu) rather than looked at it (a lookup, the search, a selection that follows). With the setting
	/// <see cref="StudioSettings.CatalogItemsOpenIn"/> at <see cref="StudioSettings.CatalogOwnTabs"/> the tab of an opened row is kept, so the next row opens beside it; a look is always
	/// the preview tab, which the next one replaces. With the other value an open request is a look too.
	/// </param>
	/// <returns>The reference tab.</returns>
	public EditorTab OpenEntry(CatalogCategory category, CatalogRowItem row, bool activate = false, bool isOpenRequest = false)
	{
		string text = DescribeRow(category, row) is { Length: > 0 } described ? described : MissingText(row.Identity);
		bool keep = isOpenRequest && string.Equals(_settings.Get(StudioSettings.CatalogItemsOpenIn), StudioSettings.CatalogOwnTabs, StringComparison.Ordinal);

		return _group.Open(ReferenceUri.Create(category.Catalog.Id, row.Identity), new ReferenceTabContent(_renderer.Render(text), row.Identity), activate, keep);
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
	/// Shows the table of a category in the reference split: the table that is open is shown again, and one that shows the rows of an earlier reading of the catalog is closed
	/// and made again in its place.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <returns>The reference tab.</returns>
	public async Task<EditorTab> OpenTableAsync(CatalogCategory category)
	{
		DocumentUri uri = ReferenceUri.Create(category.Catalog.Id, "table");
		int? index = null;

		if (_group.Find(uri) is { } open)
		{
			if (open.Tag is ReferenceTabContent { View: CatalogTableView shown } content && ReferenceEquals(shown.Category, category))
				return _group.Open(uri, content, keep: true);

			index = open.Group?.Tabs.ToList().IndexOf(open);
			_ = await _documents.Closer.CloseAsync(open).ConfigureAwait(true);
		}

		var table = new CatalogTableView(
			category,
			_catalog.CopyTextToClipboard,
			index => _catalog.GetCopyLabel(category, index),
			_catalog.CopyRowLabel,
			_catalog.GetShortHeader,
			row => OpenEntry(category, row, activate: true, isOpenRequest: true),
			_catalog.OpenDescriptionLabel);

		return _group.Open(uri, new ReferenceTabContent(table, category.Catalog.Title), keep: true, index: index);
	}

	/// <inheritdoc/>
	public bool CanServe(ScriptEditorView view)
		=> HasCatalogFor(_documents.BindingOf(view));

	/// <inheritdoc/>
	public Task<bool> GoToAsync(ScriptEditorView view)
		=> LookupAsync(view);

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

		await OpenKeywordAsync(keyword, view).ConfigureAwait(true);

		return true;
	}

	/// <summary>
	/// Shows the description of a word in the reference split, or the message that the catalog has none.
	/// </summary>
	/// <param name="keyword">The word.</param>
	/// <param name="origin">The editor that asked, whose place joins the navigation history, or <see langword="null"/>.</param>
	/// <returns>A task that completes when the reference is shown.</returns>
	public async Task OpenKeywordAsync(string keyword, ScriptEditorView? origin)
	{
		// The place the user stays in joins the navigation history before the reference opens.
		NavigationLocation? here = origin?.NavigationObserver?.CaptureLocation();
		using NavigationStep? step = here is { } place ? _documents.History.BeginJump(place) : null;

		if (!_catalog.IsLoaded)
			await _catalog.LoadAsync().ConfigureAwait(true);

		if (FindEntry(keyword) is { } found)
			_ = OpenEntry(found.Category, found.Row);
		else
			_ = OpenMessage(keyword, MissingText(keyword));

		step?.Complete();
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

	// The entry of the catalog is the symbol of the hover (the hover of a value that the language placed in a flag names the flag; a command, a constant or a directive names itself,
	// and a section header names the section, which the catalog lists in brackets as the Reference Browser of WinForms did; the word of a header carries the brackets already): the text of the hover is never read, so another wording
	// or language of it changes nothing. A header of another kind of object (a definition in the file) has no entry. With no hover, a hexadecimal or decimal value that the language
	// could not place says so, as WinForms did.
	internal static string? KeywordOf(HoverInformation? information, string word)
	{
		if (information is null)
			return word.StartsWith('$') || (word.Length > 0 && word.All(char.IsDigit)) ? word : null;

		if (string.IsNullOrEmpty(information.SymbolName))
			return null;

		return information.DefinitionDiscriminator switch
		{
			null => information.SymbolName,
			IrisScriptObjectDiscriminator { ObjectType: IrisScriptObjectType.Section } => information.SymbolName.StartsWith('[') ? information.SymbolName : $"[{information.SymbolName}]",
			_ => null
		};
	}

	// A symbol of a language that a catalog serves gets the link; a hover with no entry of the catalog gets none.
	private ScriptHoverLink? CreateHoverLink(DocumentUri documentUri, HoverInformation information)
	{
		if (KeywordOf(information, string.Empty) is not { } keyword || documentUri.LocalPath is not { } path || !HasCatalogFor(_documents.BindingOfPath(path)))
			return null;

		return new ScriptHoverLink(_localization["~TombIDE.ScriptCatalog.OpenLink"], new Uri($"{LinkScheme}://lookup/{Uri.EscapeDataString(keyword)}"));
	}

	private async Task<bool> OpenHoverLinkAsync(Uri link, CancellationToken cancellationToken)
	{
		if (!string.Equals(link.Scheme, LinkScheme, StringComparison.OrdinalIgnoreCase))
			return false;

		await OpenKeywordAsync(Uri.UnescapeDataString(link.AbsolutePath.TrimStart('/')), _documents.ActiveView).ConfigureAwait(true);

		return true;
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
			_ = OpenEntry(e.Category, e.Row, isOpenRequest: e.IsOpenRequest);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The description of {Row} could not be shown.", e.Row.Identity);
		}
	}

	private void HandleTableRequested(object? sender, CatalogCategoryEventArgs e)
		=> _ = ShowTableAsync(e.Category);

	private async Task ShowTableAsync(CatalogCategory category)
	{
		try
		{
			_ = await OpenTableAsync(category).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The table of {Category} could not be shown.", category.Catalog.Title);
		}
	}
}
