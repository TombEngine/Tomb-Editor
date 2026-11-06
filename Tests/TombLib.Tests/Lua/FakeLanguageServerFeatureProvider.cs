using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Lsp.Provider.Abstractions;

namespace TombLib.Tests;

/// <summary>
/// A language-server feature provider that answers every request with nothing; a test derives from it and overrides the requests it observes.
/// </summary>
internal abstract class FakeLanguageServerFeatureProvider : ILanguageServerFeatureProvider
{
	public virtual bool IsAvailable { get; set; } = true;

	public virtual LanguageServerFeatureProviderCapabilities Capabilities => LanguageServerFeatureProviderCapabilities.None;

	public event EventHandler? CapabilitiesChanged { add { } remove { } }

	public event EventHandler<StartupFailedEventArgs>? StartupFailed { add { } remove { } }

	public event EventHandler<WorkspaceFileWatchFailedEventArgs>? WorkspaceFileWatchFailed { add { } remove { } }

	public event EventHandler<DiagnosticsUpdatedEventArgs>? DiagnosticsUpdated { add { } remove { } }

	public event EventHandler<SemanticTokensUpdatedEventArgs>? SemanticTokensUpdated { add { } remove { } }

	public virtual void OpenDocument(string documentId, string documentText, long? documentVersion = null) { }

	public virtual void UpdateDocument(string documentId, string documentText, long? documentVersion = null) { }

	public virtual void CloseDocument(string documentId) { }

	public virtual void RenameDocument(string oldDocumentId, string newDocumentId, string documentText, long? documentVersion = null) { }

	public virtual void SaveDocument(string documentId) { }

	public virtual IReadOnlyList<Diagnostic> GetDiagnostics(string documentId) => [];

	public virtual IReadOnlyList<SemanticToken> GetSemanticTokens(string documentId) => [];

	public virtual Task<IReadOnlyList<CodeAction>> GetCodeActionsAsync(CodeActionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<CodeAction>>([]);

	public virtual Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<CompletionItem>>([]);

	public virtual Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<HoverInformation?>(null);

	public virtual Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<DefinitionLocation?>(null);

	public virtual Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<SignatureHelpInformation?>(null);

	public virtual Task<IReadOnlyList<ReferenceLocation>> GetReferencesAsync(ReferenceRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

	public virtual Task<WorkspaceEdit?> GetRenameEditsAsync(RenameRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<WorkspaceEdit?>(null);

	public virtual Task<WorkspaceEdit?> GetFormattingEditsAsync(FormattingRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<WorkspaceEdit?>(null);

	public virtual Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<FoldingRange>?>([]);

	public virtual Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<DocumentSymbol>>([]);

	public virtual Task<IReadOnlyList<WorkspaceSymbol>> GetWorkspaceSymbolsAsync(WorkspaceSymbolRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<WorkspaceSymbol>>([]);

	public virtual void Dispose() { }

	public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;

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
