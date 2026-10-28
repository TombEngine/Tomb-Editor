using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Completion;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion.Commit;
using Nickelony.IDEKit.LanguageFeatures.Markup;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.UI.Rendering;
using TombLib.Scripting.UI.Resources;

namespace TombLib.Scripting.UI.Completion;

/// <summary>
/// Implements AvalonEdit's completion-item UI contract for the shared scripting completion model. The item commits
/// through the shared <see cref="CompletionItemAdapter"/>, so it applies the item's additional text edits and expands
/// its snippets as the shared completion window does.
/// </summary>
public sealed class CompletionData : ICompletionData, INotifyPropertyChanged
{
	private const double DescriptionMaxWidth = ToolTipDefaults.PopupMaxWidth;
	private const double DescriptionTextMaxWidth = ToolTipDefaults.TextMaxWidth;

	private static readonly SolidColorBrush DescriptionBorderBrush = TextEditorColorPalette.ToolTipBorder;
	private static readonly SolidColorBrush DescriptionBackgroundBrush = TextEditorColorPalette.ToolTipBackground;
	private static readonly SolidColorBrush DescriptionForegroundBrush = TextEditorColorPalette.ToolTipForeground;
	private static readonly object NoDescriptionSentinel = new();

	private readonly object _resolveSync = new();
	private readonly Func<CompletionItem, ImageSource?>? _getImage;
	private readonly CompletionItemAdapterHooks _commitHooks;

	private CompletionItem _item;
	private string? _displayDetail;
	private object? _cachedDescription;
	private Task<CompletionItem>? _resolveTask;

	/// <summary>
	/// Initializes a completion item with the given display text.
	/// </summary>
	public CompletionData(string text)
		: this(new CompletionItem(text))
	{ }

	/// <summary>
	/// Initializes a completion item with the given display text, insert text and description.
	/// </summary>
	public CompletionData(string text, string insertText, string description = "")
		: this(new CompletionItem(text) { InsertText = insertText, Documentation = description })
	{ }

	/// <summary>
	/// Initializes a completion item from a <see cref="CompletionItem"/>, with optional hooks for
	/// icon lookup, apply gating and insertion normalization.
	/// </summary>
	/// <param name="item">The completion item to present and commit.</param>
	/// <param name="getImage">Returns the icon of an item, or <see langword="null"/> for none.</param>
	/// <param name="canApplyItem">Answers whether an item may still commit; a commit that is declined inserts nothing.</param>
	/// <param name="adjustInsertion">
	/// Rewrites a multi-line insertion before it is committed, such as to indent it; it receives the document before the
	/// commit and the start offset of the range the insertion replaces. A single-line insertion is committed as it is.
	/// </param>
	public CompletionData(
		CompletionItem item,
		Func<CompletionItem, ImageSource?>? getImage = null,
		Func<CompletionItem, bool>? canApplyItem = null,
		Func<ITextSnapshot, int, CompletionInsertion, CompletionInsertion>? adjustInsertion = null)
	{
		ArgumentNullException.ThrowIfNull(item);
		_item = item;
		_getImage = getImage;
		_commitHooks = new CompletionItemAdapterHooks
		{
			CanCommit = canApplyItem,
			AdjustInsertion = adjustInsertion is null
				? null
				: (snapshot, replacementOffset, insertion) => ContainsLineBreak(insertion.Text)
					? adjustInsertion(snapshot, replacementOffset, insertion)
					: insertion
		};
		_displayDetail = FlattenSingleLineText(_item.Detail);
	}

	/// <inheritdoc/>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// Gets the item's icon. The image provider is optional and may return null; the null-forgiving
	/// operator keeps the non-nullable AvalonEdit <see cref="ICompletionData.Image"/> contract while
	/// the WPF binding renders null as no icon.
	/// </summary>
	public ImageSource Image => _getImage?.Invoke(_item)!;

	/// <inheritdoc/>
	public string Text => _item.FilterText;

	/// <inheritdoc/>
	public string DisplayText => _item.Label;

	/// <summary>
	/// Gets the single-line detail text shown beside the label, or null when there is none.
	/// </summary>
	public string? DisplayDetail => _displayDetail;

	/// <summary>
	/// Gets the visibility of the detail text in the completion row.
	/// </summary>
	public Visibility DetailVisibility => string.IsNullOrEmpty(_displayDetail) ? Visibility.Collapsed : Visibility.Visible;

	/// <inheritdoc/>
	public object Content => DisplayText;

	/// <inheritdoc/>
	public object? Description
	{
		get
		{
			_cachedDescription ??= BuildDescriptionContent() ?? NoDescriptionSentinel;
			return ReferenceEquals(_cachedDescription, NoDescriptionSentinel) ? null : _cachedDescription;
		}
	}

	/// <inheritdoc/>
	public double Priority => _item.Priority;

	/// <summary>
	/// Gets whether the item supports asynchronous resolution of its description.
	/// </summary>
	public bool CanResolve => _item.CanResolve;

	/// <summary>
	/// Applies the completion item to the document at the given completion segment, honoring any
	/// configured apply gate and insertion normalization.
	/// </summary>
	/// <remarks>
	/// The shared adapter applies the insertion and the item's additional text edits in one undo unit. The adapter holds
	/// one item, so a new one is built for each commit from the current item, which a resolve or a rebase may have replaced.
	/// </remarks>
	public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
		=> new CompletionItemAdapter(_item, _commitHooks).Complete(textArea, completionSegment, insertionRequestEventArgs);

	/// <summary>
	/// Resolves and returns the item's description, or the cached description when the item does
	/// not support asynchronous resolution.
	/// </summary>
	public async Task<object?> GetDescriptionAsync(CancellationToken cancellationToken = default)
	{
		if (!CanResolve)
			return Description;

		Task<CompletionItem> resolveTask;

		lock (_resolveSync)
		{
			if (_resolveTask is null || _resolveTask.IsFaulted || _resolveTask.IsCanceled)
				_resolveTask = _item.ResolveAsync(cancellationToken);

			resolveTask = _resolveTask;
		}

		try
		{
			CompletionItem resolvedItem = cancellationToken.CanBeCanceled
				? await resolveTask.WaitAsync(cancellationToken).ConfigureAwait(true)
				: await resolveTask.ConfigureAwait(true);

			ApplyResolvedItem(resolvedItem);
			return Description;
		}
		catch
		{
			// Both cancellation and other failures reset the resolve task so the next request can
			// retry; the exception is rethrown for the caller to handle.
			lock (_resolveSync)
			{
				if (ReferenceEquals(_resolveTask, resolveTask))
					_resolveTask = null;
			}

			throw;
		}
	}

	/// <summary>
	/// Rebases the item's commit context onto the current document version and session generation,
	/// dropping any in-flight resolve task so the next request re-resolves.
	/// </summary>
	public void RebaseForCurrentDocument(int requestDocumentVersion, int requestGeneration)
	{
		_item = _item.WithRequestContext(requestDocumentVersion, requestGeneration).WithoutTextEdit();

		lock (_resolveSync)
			_resolveTask = null;
	}

	private static string? FlattenSingleLineText(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
			return null;

		string[] lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
		return lines.Length == 0 ? null : string.Join(" ", lines).Trim();
	}

	private static bool ContainsLineBreak(string text)
		=> text.IndexOfAny(['\r', '\n']) >= 0;

	/// <summary>
	/// Returns the documentation text to show, or <see langword="null"/> when there is none. Markdown keeps its code fences for the
	/// renderer; plain text drops the fence lines a server may still send around a code sample.
	/// </summary>
	private static string? GetDescriptionText(MarkupContent? documentation)
		=> documentation?.Kind == MarkupKind.Markdown && !string.IsNullOrWhiteSpace(documentation.Value)
			? documentation.Value
			: MarkupDisplayText.ToPlainText(documentation);

	private Border? BuildDescriptionContent()
	{
		bool hasDetail = !string.IsNullOrWhiteSpace(_item.Detail);
		string? descriptionText = GetDescriptionText(_item.Documentation);
		bool hasDescription = descriptionText is not null;

		if (!hasDetail && !hasDescription)
			return null;

		var panel = new StackPanel
		{
			MaxWidth = DescriptionMaxWidth
		};

		if (hasDetail)
		{
			panel.Children.Add(new TextBlock
			{
				Text = _item.Detail,
				Foreground = DescriptionForegroundBrush,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = DescriptionTextMaxWidth,
				FontWeight = FontWeights.SemiBold,
				Margin = hasDescription
					? new Thickness(0.0, 0.0, 0.0, 8.0)
					: new Thickness(0.0)
			});
		}

		if (descriptionText is string displayDescription)
		{
			panel.Children.Add(_item.Documentation?.Kind == MarkupKind.Markdown
				? MarkdownToolTipRenderer.CreateContent(displayDescription, DescriptionForegroundBrush, DescriptionBackgroundBrush, false)
				: MarkdownToolTipRenderer.CreatePlainTextContent(displayDescription, DescriptionForegroundBrush, false));
		}

		return new Border
		{
			Background = DescriptionBackgroundBrush,
			BorderBrush = DescriptionBorderBrush,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			Child = panel,
			MaxWidth = DescriptionMaxWidth
		};
	}

	private void ApplyResolvedItem(CompletionItem resolvedItem)
	{
		if (resolvedItem is null || ReferenceEquals(resolvedItem, _item))
			return;

		_item = resolvedItem;
		_displayDetail = FlattenSingleLineText(_item.Detail);
		_cachedDescription = null;

		OnPropertyChanged(nameof(Image));
		OnPropertyChanged(nameof(DisplayDetail));
		OnPropertyChanged(nameof(DetailVisibility));
		OnPropertyChanged(nameof(Description));
	}

	private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
		=> PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
