using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Requests;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Outline;

/// <summary>
/// The Outline (plan T21): the symbols of the active document as a tree, beside the File Explorer.
/// </summary>
/// <remarks>
/// <para>
/// The symbols come from the <see cref="IDocumentSymbolProvider"/> of the language features of the active editor; a language that has a grouping
/// (<see cref="IOutlineGrouper"/>, IrisScript: Sections, Levels, Includes, Defines) shows the roots of its groups, which open by themselves and are hidden
/// when empty. The tree refreshes after the text rested (a stale answer is dropped by a <see cref="LatestRequestGate"/>) and keeps its expansion, selection
/// and scroll, because a row is identified by its place in the tree (the kind, the name and the number among its equals) and never by its offsets, which
/// change with every typed character. A click or Enter on a row goes to its place (the navigation history records the jump); an arrow key only selects, and
/// the selection follows the caret of the editor without navigating.
/// </para>
/// </remarks>
internal sealed partial class OutlineViewModel : ObservableObject, IDisposable
{
	private static readonly TimeSpan s_refreshDelay = TimeSpan.FromMilliseconds(400);
	private static readonly TimeSpan s_followDelay = TimeSpan.FromMilliseconds(150);

	private readonly DocumentSession _documents;
	private readonly INavigationService _navigation;
	private readonly ILocalizationService _localization;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;
	private readonly Dictionary<ScriptLanguageId, IOutlineGrouper> _groupers;
	private readonly LatestRequestGate _gate = new();
	private readonly Dictionary<string, string> _parents = new(StringComparer.Ordinal);
	private readonly List<(int Start, int End, string Key)> _ranges = [];

	private ScriptEditorView? _view;
	private DocumentUri? _filledFor;
	private IDisposable? _refreshTimer;
	private IDisposable? _followTimer;
	private bool _isDisposed;

	[ObservableProperty]
	private bool _isEmpty = true;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutlineViewModel"/> class.
	/// </summary>
	/// <param name="documents">The documents, whose active editor the outline follows.</param>
	/// <param name="navigation">The navigation service, which a click on a row goes through.</param>
	/// <param name="groupers">The groupings of the languages.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger.</param>
	public OutlineViewModel(
		DocumentSession documents,
		INavigationService navigation,
		IEnumerable<IOutlineGrouper> groupers,
		ILocalizationService localization,
		IUiDispatcher dispatcher,
		ILogger<OutlineViewModel> logger)
	{
		_documents = documents;
		_navigation = navigation;
		_localization = localization;
		_dispatcher = dispatcher;
		_logger = logger;
		_groupers = groupers.ToDictionary(static grouper => grouper.LanguageId);

		Tree = new ResultTreeModel(dispatcher, exception => logger.LogWarning(exception, "The Outline contained a fault."));
		Tree.Activated += HandleActivated;

		documents.ActiveViewChanged += HandleActiveViewChanged;

		Rebind();
	}

	/// <summary>
	/// Gets the tree of the outline.
	/// </summary>
	public ResultTreeModel Tree { get; }

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization["~TombIDE.Outline.Empty"];

	/// <summary>
	/// Reads the symbols of the active document and fills the tree.
	/// </summary>
	/// <returns>A task that completes when the tree shows the answer (or when the answer was dropped as stale).</returns>
	public async Task RefreshAsync()
	{
		RequestHandle request = _gate.Begin();
		ScriptEditorView? view = _view;

		if (view is null || view.DocumentUri is not { } uri || view.Features?.DocumentSymbols is null)
		{
			Fill([], uri: null, text: string.Empty, language: null);

			_filledFor = null;

			return;
		}

		try
		{
			// The session of the editor asks the provider once for everyone (the breadcrumbs, the sticky scroll and this tree), and the answer is that of the text on show.
			DocumentSymbolSnapshot? snapshot = await view.RefreshSymbolsAsync().ConfigureAwait(true);

			if (!_gate.CanPublish(request) || _isDisposed)
				return;

			// No answer, or an edit that overtook it, leaves the tree as it is, when the tree shows this document. The tree is shared by every document, so the rows of the one
			// that was shown before are no answer for this one: they would send the user to another file.
			if (snapshot is null)
			{
				if (!Equals(_filledFor, uri))
				{
					Fill([], uri: null, text: string.Empty, language: null);

					_filledFor = null;
				}

				return;
			}

			ScriptLanguageId? language = _documents.BindingOf(view)?.Language.Id;

			Fill(snapshot.Symbols, uri, view.Editor.Text, language);

			// The groups open when a document is shown for the first time; a refresh of the same document keeps what the user opened and closed.
			if (!Equals(_filledFor, uri))
			{
				_filledFor = uri;

				await Tree.ExpandRootsAsync().ConfigureAwait(true);
			}

			FollowCaret();
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The symbols of {Document} could not be read for the Outline.", uri);
		}
	}

	/// <summary>
	/// Selects the row of the innermost symbol that holds the caret, without going anywhere.
	/// </summary>
	public void FollowCaret()
	{
		if (_view is not { } view || _ranges.Count == 0)
			return;

		int offset = view.Editor.CaretOffset;
		string? best = null;
		int bestLength = int.MaxValue;

		foreach ((int start, int end, string key) in _ranges)
		{
			if (offset >= start && offset <= end && end - start < bestLength)
			{
				best = key;
				bestLength = end - start;
			}
		}

		if (best is null || (Tree.Controller.SelectedKeys.Count == 1 && Tree.Controller.SelectedKeys[0] == best))
			return;

		_ = RevealAsync(best);
	}

	/// <summary>
	/// Goes to the place of a symbol.
	/// </summary>
	/// <param name="node">The row.</param>
	/// <returns>A task that completes when the place is shown.</returns>
	public async Task NavigateAsync(ResultNode node)
	{
		if (node.Payload is not OutlineEntry entry)
			return;

		_ = await _navigation.GoToAsync(new NavigationTarget(entry.Document, entry.Range)).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ActiveViewChanged -= HandleActiveViewChanged;
		Tree.Activated -= HandleActivated;

		_refreshTimer?.Dispose();
		_followTimer?.Dispose();

		Detach();
		Tree.Dispose();
	}

	private async Task RevealAsync(string key)
	{
		try
		{
			List<string> ancestors = [];

			for (string? parent = _parents.GetValueOrDefault(key); parent is not null; parent = _parents.GetValueOrDefault(parent))
				ancestors.Insert(0, parent);

			_ = await Tree.Controller.RevealAsync(ancestors, key).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The Outline could not show the symbol at the caret.");
		}
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Rebind();

	private void Rebind()
	{
		ScriptEditorView? active = _documents.ActiveView;

		if (ReferenceEquals(active, _view))
			return;

		Detach();

		_view = active;

		if (active is not null)
		{
			active.Editor.Document.TextChanged += HandleTextChanged;
			active.Editor.TextArea.Caret.PositionChanged += HandleCaretChanged;
		}

		_ = RefreshAsync();
	}

	private void Detach()
	{
		if (_view is null)
			return;

		_view.Editor.Document.TextChanged -= HandleTextChanged;
		_view.Editor.TextArea.Caret.PositionChanged -= HandleCaretChanged;
		_view = null;
	}

	private void HandleTextChanged(object? sender, EventArgs e)
	{
		_refreshTimer?.Dispose();
		_refreshTimer = _dispatcher.Schedule(s_refreshDelay, () => _ = RefreshAsync());
	}

	private void HandleCaretChanged(object? sender, EventArgs e)
	{
		_followTimer?.Dispose();
		_followTimer = _dispatcher.Schedule(s_followDelay, FollowCaret);
	}

	private void HandleActivated(object? sender, ResultActivatedEventArgs e)
		=> _ = NavigateAsync(e.Nodes[0]);

	private void Fill(IReadOnlyList<DocumentSymbol> symbols, DocumentUri? uri, string text, ScriptLanguageId? language)
	{
		_parents.Clear();
		_ranges.Clear();

		IReadOnlyList<ResultNode> roots = [];

		if (uri is not null)
		{
			roots = language is { } id && _groupers.TryGetValue(id, out IOutlineGrouper? grouper)
				? [.. grouper.Group(symbols).Select(group => ToGroup(group, uri, text))]
				: BuildNodes(symbols, parentKey: string.Empty, uri, text);
		}

		Tree.SetRoots(roots);
		IsEmpty = roots.Count == 0;
	}

	private ResultNode ToGroup(OutlineGroup group, DocumentUri uri, string text)
	{
		string key = "group:" + group.Key;

		IReadOnlyList<ResultNode> children = BuildNodes(group.Symbols, key, uri, text);

		foreach (ResultNode child in children)
			_parents[child.Key] = key;

		return new ResultNode(key, _localization["~TombIDE.Outline.Groups." + group.Key], children) { Badge = children.Count.ToString(CultureInfo.CurrentCulture) };
	}

	// A symbol is keyed by its place in the tree, not by its offsets: the kind and the name, with the number among the siblings that share both.
	private IReadOnlyList<ResultNode> BuildNodes(IReadOnlyList<DocumentSymbol> symbols, string parentKey, DocumentUri uri, string text)
	{
		var counts = new Dictionary<string, int>(StringComparer.Ordinal);
		var nodes = new List<ResultNode>(symbols.Count);

		foreach (DocumentSymbol symbol in symbols)
		{
			string identity = symbol.Kind + ":" + symbol.Name;
			int number = counts.GetValueOrDefault(identity);

			counts[identity] = number + 1;

			string key = parentKey + "/" + identity + "#" + number.ToString(CultureInfo.InvariantCulture);
			TextRange? range = symbol.Range ?? symbol.SelectionRange;

			if (parentKey.Length > 0)
				_parents[key] = parentKey;

			if (range is { } whole)
				_ranges.Add((whole.Offset, whole.EndOffset, key));

			TextRange? target = symbol.SelectionRange ?? range;
			IReadOnlyList<ResultNode> children = BuildNodes(symbol.Children, key, uri, text);

			nodes.Add(new ResultNode(key, symbol.Name, children)
			{
				Tooltip = symbol.Detail,
				IconKey = StudioIcons.GetKey(SymbolIcons.For(symbol.Kind)),
				Payload = target is { } place && place.EndOffset <= text.Length ? new OutlineEntry(uri, TextLineMap.GetPositionRange(text.AsSpan(), place)) : null
			});
		}

		return nodes;
	}
}

/// <summary>
/// The place that a row of the Outline stands for.
/// </summary>
/// <param name="Document">The document.</param>
/// <param name="Range">The range of the symbol name, as lines and characters.</param>
internal sealed record OutlineEntry(DocumentUri Document, TextPositionRange Range);
