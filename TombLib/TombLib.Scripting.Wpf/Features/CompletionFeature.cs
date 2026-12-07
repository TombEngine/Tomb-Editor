using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using Nickelony.CodeKit.Markdown;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The completion popup of one editor: its presenter, its controller and the scope tracker that keeps completion out of
/// comments and strings.
/// </summary>
internal sealed class CompletionFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly CommentSyntax _comments;

	private CompletionScopeTracker? _scopes;

	public CompletionFeature(
		TextEditor editor,
		ICompletionProvider provider,
		DocumentUri documentUri,
		CommentSyntax comments,
		ScriptEditorPresentation presentation,
		ILogger? logger,
		Func<CompletionItem, ImageSource?>? imageFor = null)
	{
		_editor = editor;
		_comments = comments;

		CreateScopes();
		editor.DocumentChanged += HandleDocumentChanged;

		// A language server provider runs the command its server attached to an item, after the commit applied the edits.
		CompletionItemAdapterHooks itemHooks = new()
		{
			TryRunCommandAsync = provider is ICodeActionCommandRunner runner ? runner.TryRunAsync : null,
			GetImage = imageFor
		};

		// The documentation of a library function and of a server item is Markdown, so the tooltip renders it as the hover does.
		CompletionPresenterHooks hooks = new()
		{
			BuildMarkdownContent = markdown => presentation.RenderMarkdown(markdown, MarkdownRenderOptions.Default with { TryOpenLinkFallback = HoverFeature.OpenInBrowser }),
			ItemAdapterHooks = itemHooks
		};

		Presenter = new CompletionPresenter(
			editor.TextArea,

			// The kernel keeps the items that hold the typed letters as a subsequence, which the engine's own match would hide.
			new CompletionPresentationOptions { FilterList = false, ShowKind = true },
			hooks,
			logger);

		Controller = CompletionControllerFactory.Create(
			editor.TextArea,
			documentUri,
			provider,
			Presenter,
			hooks: new CompletionControllerHooks { GetScopeAt = comments == default ? null : offset => _scopes?.GetScopeAt(offset) ?? CompletionScopeKinds.Code },
			kernel: new CompletionSessionKernel(filter: CompletionFilter.FilterByFuzzyWord),
			logger: logger);
	}

	/// <summary>
	/// Gets the presenter of the popup.
	/// </summary>
	public CompletionPresenter Presenter { get; }

	/// <summary>
	/// Gets the controller that asks the provider.
	/// </summary>
	public CompletionController Controller { get; }

	/// <summary>
	/// Asks the provider for completions at the caret and shows them.
	/// </summary>
	/// <returns><see langword="true"/> when a list was shown.</returns>
	public Task<bool> RequestAsync()
		=> Controller.RequestAsync();

	/// <inheritdoc/>
	public void Dispose()
	{
		// The presenter goes after the controller, which never disposes it.
		_editor.DocumentChanged -= HandleDocumentChanged;

		Controller.Dispose();
		Presenter.Dispose();
		_scopes?.Dispose();
	}

	// The tracker reads the document it was built for, so a document that the application swaps gets a tracker of its own.
	private void HandleDocumentChanged(object? sender, EventArgs e)
	{
		_scopes?.Dispose();

		CreateScopes();
	}

	private void CreateScopes()
		=> _scopes = _comments == default || _editor.Document is not { } document ? null : new CompletionScopeTracker(document, _comments);
}
