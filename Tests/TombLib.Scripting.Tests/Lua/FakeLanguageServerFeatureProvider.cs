using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Hierarchy;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.InlayHints;
using Nickelony.CodeKit.LanguageFeatures.InlineCompletions;
using Nickelony.CodeKit.LanguageFeatures.InlineValues;
using Nickelony.CodeKit.LanguageFeatures.LinkedEditing;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Refresh;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SelectionRanges;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;

namespace TombLib.Scripting.Tests;

/// <summary>
/// A language-server feature provider that answers every request with nothing; a test derives from it and overrides the requests it observes.
/// </summary>
internal abstract class FakeLanguageServerFeatureProvider : ILanguageServerFeatureProvider
{
	public virtual bool IsAvailable { get; set; } = true;

	public virtual LanguageServerFeatureProviderCapabilities Capabilities => LanguageServerFeatureProviderCapabilities.None;

	public virtual bool IsLoading => false;

	public event EventHandler? CapabilitiesChanged;

	public event EventHandler<StartupFailedEventArgs>? StartupFailed;

	public event EventHandler<WorkspaceFileWatchFailedEventArgs>? WorkspaceFileWatchFailed { add { } remove { } }

	public event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged;

	public event EventHandler<SemanticTokensChangedEventArgs>? SemanticTokensChanged { add { } remove { } }

	public event EventHandler<WorkspaceDiagnosticsChangedEventArgs>? WorkspaceDiagnosticsChanged;

	public event EventHandler<FeatureRefreshRequestedEventArgs>? FeatureRefreshRequested { add { } remove { } }

	public virtual void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

	public virtual void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

	public virtual void CloseDocument(DocumentUri documentUri) { }

	public virtual void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null) { }

	public virtual void MarkDocumentSaved(DocumentUri documentUri) { }

	public virtual DiagnosticsSnapshot GetDiagnostics(DocumentUri documentUri) => DiagnosticsSnapshot.Empty;

	public virtual SemanticTokensSnapshot GetSemanticTokens(DocumentUri documentUri) => SemanticTokensSnapshot.Empty;

	public virtual IReadOnlyDictionary<DocumentUri, IReadOnlyList<WorkspaceDiagnostic>> GetWorkspaceDiagnostics()
		=> new Dictionary<DocumentUri, IReadOnlyList<WorkspaceDiagnostic>>();

	public virtual Task<WorkspaceFolderChangeOutcome> AddWorkspaceFolderAsync(string folderPath, CancellationToken cancellationToken = default)
		=> Task.FromResult(WorkspaceFolderChangeOutcome.Applied);

	public virtual Task<WorkspaceFolderChangeOutcome> RemoveWorkspaceFolderAsync(string folderPath, CancellationToken cancellationToken = default)
		=> Task.FromResult(WorkspaceFolderChangeOutcome.Applied);

	public virtual Task<WorkspaceEdit?> WillSaveDocumentAsync(DocumentUri documentUri, string documentText, DocumentSaveReason kind, CancellationToken cancellationToken = default)
		=> Task.FromResult<WorkspaceEdit?>(null);

	public virtual Task<WorkspaceEdit?> WillRunFileOperationAsync(FileOperationKind kind, IReadOnlyList<FileOperationDescriptor> files, CancellationToken cancellationToken = default)
		=> Task.FromResult<WorkspaceEdit?>(null);

	public virtual Task DidRunFileOperationAsync(FileOperationKind kind, IReadOnlyList<FileOperationDescriptor> files, CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	public virtual Task RequestSemanticTokensForRangeAsync(DocumentUri documentUri, TextRange range, CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	public virtual Task WaitUntilLoadedAsync(CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	public virtual Task<IReadOnlyList<CodeAction>> GetCodeActionsAsync(CodeActionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<CodeAction>>([]);

	public virtual Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<CompletionItem>>([]);

	public virtual Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<HoverInformation?>(null);

	public virtual Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<DefinitionLocation?>(null);

	public virtual Task<DefinitionLocation?> GetTypeDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<DefinitionLocation?>(null);

	public virtual Task<DefinitionLocation?> GetDeclarationAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<DefinitionLocation?>(null);

	public virtual Task<IReadOnlyList<DefinitionLocation>> GetImplementationsAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DefinitionLocation>>([]);

	public virtual Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<SignatureHelpInformation?>(null);

	public virtual Task<IReadOnlyList<ReferenceLocation>> GetReferencesAsync(ReferenceRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

	public virtual Task<RenameResult> GetRenameEditsAsync(RenameRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult(RenameResult.NothingToChange());

	public virtual Task<IReadOnlyList<TextEdit>?> GetFormattingEditsAsync(FormattingRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<TextEdit>?>(null);

	public virtual Task<IReadOnlyList<TextEdit>?> GetRangeFormattingEditsAsync(RangeFormattingRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<TextEdit>?>(null);

	public virtual Task<IReadOnlyList<TextEdit>?> GetOnTypeFormattingEditsAsync(OnTypeFormattingRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<TextEdit>?>(null);

	public virtual Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<FoldingRange>?>([]);

	public virtual Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DocumentSymbol>?>([]);

	public virtual Task<IReadOnlyList<WorkspaceSymbol>> GetWorkspaceSymbolsAsync(WorkspaceSymbolRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<WorkspaceSymbol>>([]);

	public virtual Task<IReadOnlyList<WorkspaceSymbol>> StreamWorkspaceSymbolsAsync(WorkspaceSymbolRequest request, IProgress<IReadOnlyList<WorkspaceSymbol>> progress, CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<WorkspaceSymbol>>([]);

	public virtual Task<IReadOnlyList<DocumentHighlight>> GetDocumentHighlightsAsync(DocumentHighlightRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DocumentHighlight>>([]);

	public virtual Task<IReadOnlyList<TextRange>> GetSelectionRangesAsync(SelectionRangeRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<TextRange>>([]);

	public virtual Task<IReadOnlyList<DocumentLink>?> GetDocumentLinksAsync(DocumentLinkRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DocumentLink>?>(null);

	public virtual Task<IReadOnlyList<InlayHint>?> GetInlayHintsAsync(InlayHintRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<InlayHint>?>(null);

	public virtual Task<IReadOnlyList<InlineCompletionItem>?> GetInlineCompletionsAsync(InlineCompletionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<InlineCompletionItem>?>(null);

	public virtual Task<IReadOnlyList<CodeLens>?> GetCodeLensesAsync(CodeLensRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<CodeLens>?>(null);

	public virtual Task<IReadOnlyList<DocumentColor>?> GetDocumentColorsAsync(DocumentColorRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DocumentColor>?>(null);

	public virtual Task<IReadOnlyList<ColorPresentation>> GetColorPresentationsAsync(ColorPresentationRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<ColorPresentation>>([]);

	public virtual Task<LinkedEditingRanges?> GetLinkedEditingRangesAsync(LinkedEditingRangeRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<LinkedEditingRanges?>(null);

	public virtual Task<IReadOnlyList<InlineValue>?> GetInlineValuesAsync(InlineValueRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<InlineValue>?>(null);

	public virtual Task<IReadOnlyList<HierarchyItem>> PrepareCallHierarchyAsync(HierarchyRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyItem>>([]);

	public virtual Task<IReadOnlyList<HierarchyCall>?> GetIncomingCallsAsync(HierarchyItem item, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyCall>?>(null);

	public virtual Task<IReadOnlyList<HierarchyCall>?> GetOutgoingCallsAsync(HierarchyItem item, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyCall>?>(null);

	public virtual Task<IReadOnlyList<HierarchyItem>> PrepareTypeHierarchyAsync(HierarchyRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyItem>>([]);

	public virtual Task<IReadOnlyList<HierarchyItem>?> GetSupertypesAsync(HierarchyItem item, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyItem>?>(null);

	public virtual Task<IReadOnlyList<HierarchyItem>?> GetSubtypesAsync(HierarchyItem item, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<HierarchyItem>?>(null);

	public virtual void Dispose() { }

	public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;

	/// <summary>
	/// Raises the event that reports the capabilities that the server negotiated.
	/// </summary>
	public void RaiseCapabilitiesChanged()
		=> CapabilitiesChanged?.Invoke(this, EventArgs.Empty);

	/// <summary>
	/// Raises the event that reports a failed start of the server.
	/// </summary>
	public void RaiseStartupFailed(StartupFailure failure)
		=> StartupFailed?.Invoke(this, new StartupFailedEventArgs(failure));

	/// <summary>
	/// Raises the event that reports the diagnostics of a file that is open.
	/// </summary>
	public void RaiseDiagnosticsUpdated(DocumentUri documentUri, IReadOnlyList<Diagnostic> diagnostics)
		=> DiagnosticsChanged?.Invoke(this, new DiagnosticsChangedEventArgs(documentUri, diagnostics, null));

	/// <summary>
	/// Raises the event that reports the diagnostics of a file that is not open.
	/// </summary>
	public void RaiseWorkspaceDiagnosticsUpdated(DocumentUri documentUri, IReadOnlyList<WorkspaceDiagnostic> diagnostics)
		=> WorkspaceDiagnosticsChanged?.Invoke(this, new WorkspaceDiagnosticsChangedEventArgs(documentUri, diagnostics));

	/// <summary>
	/// Returns the zero-based line and character of an offset, so a fake can record the position a test asserts on.
	/// </summary>
	protected static TextPosition PositionOf(string text, int offset)
	{
		int line = 0;
		int lineStart = 0;

		for (int i = 0; i < offset && i < text.Length; i++)
		{
			if (text[i] != '\n')
				continue;

			line++;
			lineStart = i + 1;
		}

		return new TextPosition(line, offset - lineStart);
	}
}
