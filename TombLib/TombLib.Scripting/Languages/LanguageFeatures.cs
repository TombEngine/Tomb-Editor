using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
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
using Nickelony.Lsp.Provider.Abstractions;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The language-feature providers of one language binding, each present exactly when the language can answer it.
/// </summary>
/// <remarks>
/// <para>
/// A feature exists exactly when its provider is present: there is no separate capabilities flag set to keep in sync.
/// A language fills only the slots it can answer; every other slot stays <see langword="null"/>. There is one slot for
/// every CodeKit provider that the CodeKit language sample wires, two for the workspace-wide views (workspace
/// symbols and workspace diagnostics), and one for each further contract that a language server provider implements
/// next to its providers: document synchronization, will-save, file operations, workspace folders, feature refresh
/// and color presentations. A language that hands every slot to one language server provider, as Lua does, therefore
/// gets all the server features without further work and without a type test.
/// </para>
/// <para>
/// The slots are init-only properties, so an object initializer rejects a misspelled or mistyped slot at compile time,
/// and <c>with</c> composes a set from another one (a server-backed set with one slot replaced, for example). The record
/// is not positional, so adding a slot later does not break any caller. Resolvers such as <c>ICodeActionResolver</c> are
/// not slots: a host reads them with a type test on the provider that offered the item. Neither are the siblings that
/// only the code that owns the language server provider needs (the server capabilities, the workspace symbol readiness
/// and range semantic tokens): the language module observes the server through its own reference.
/// </para>
/// </remarks>
public sealed record LanguageFeatures
{
	/// <summary>
	/// Gets a set with no features: the text is highlighted and edited, and nothing more.
	/// </summary>
	public static LanguageFeatures None { get; } = new();

	/// <summary>
	/// Gets the provider that answers completion requests.
	/// </summary>
	public ICompletionProvider? Completion { get; init; }

	/// <summary>
	/// Gets the provider that answers hover requests.
	/// </summary>
	public IHoverProvider? Hover { get; init; }

	/// <summary>
	/// Gets the provider that answers signature-help requests.
	/// </summary>
	public ISignatureHelpProvider? SignatureHelp { get; init; }

	/// <summary>
	/// Gets the provider that answers code-action requests.
	/// </summary>
	public ICodeActionProvider? CodeActions { get; init; }

	/// <summary>
	/// Gets the provider that answers diagnostics requests, or <see langword="null"/> when the language publishes diagnostics instead.
	/// </summary>
	public IDiagnosticsProvider? Diagnostics { get; init; }

	/// <summary>
	/// Gets the source that publishes diagnostics, or <see langword="null"/> when the language answers requests instead.
	/// </summary>
	public IDiagnosticsSource? DiagnosticsSource { get; init; }

	/// <summary>
	/// Gets the source that publishes the diagnostics of files that are not open, which the project-wide Problems scope reads.
	/// </summary>
	public IWorkspaceDiagnosticsSource? WorkspaceDiagnostics { get; init; }

	/// <summary>
	/// Gets the check of the whole script on request, for a language that <see cref="DiagnosticsSource"/> or a build checks as a whole.
	/// </summary>
	public IProjectCheck? ProjectCheck { get; init; }

	/// <summary>
	/// Gets the source that publishes semantic tokens.
	/// </summary>
	public ISemanticTokensSource? SemanticTokens { get; init; }

	/// <summary>
	/// Gets the provider that answers formatting requests.
	/// </summary>
	public IFormattingProvider? Formatting { get; init; }

	/// <summary>
	/// Gets the provider that answers range formatting requests.
	/// </summary>
	public IRangeFormattingProvider? RangeFormatting { get; init; }

	/// <summary>
	/// Gets the provider that answers on-type formatting requests.
	/// </summary>
	public IOnTypeFormattingProvider? OnTypeFormatting { get; init; }

	/// <summary>
	/// Gets the provider that answers rename requests.
	/// </summary>
	public IRenameProvider? Rename { get; init; }

	/// <summary>
	/// Gets the provider that answers definition requests.
	/// </summary>
	public IDefinitionProvider? Definitions { get; init; }

	/// <summary>
	/// Gets the provider that answers type definition requests.
	/// </summary>
	public ITypeDefinitionProvider? TypeDefinitions { get; init; }

	/// <summary>
	/// Gets the provider that answers declaration requests.
	/// </summary>
	public IDeclarationProvider? Declarations { get; init; }

	/// <summary>
	/// Gets the provider that answers implementation requests.
	/// </summary>
	public IImplementationProvider? Implementations { get; init; }

	/// <summary>
	/// Gets the provider that answers reference requests.
	/// </summary>
	public IReferenceProvider? References { get; init; }

	/// <summary>
	/// Gets the provider that answers document highlight requests.
	/// </summary>
	public IDocumentHighlightProvider? DocumentHighlights { get; init; }

	/// <summary>
	/// Gets the provider that answers selection range requests, which grow and shrink the selection.
	/// </summary>
	public ISelectionRangeProvider? SelectionRanges { get; init; }

	/// <summary>
	/// Gets the provider that answers document link requests, which underline the ranges that open a file.
	/// </summary>
	public IDocumentLinkProvider? DocumentLinks { get; init; }

	/// <summary>
	/// Gets the provider that answers inlay hint requests, which draw labels between the characters of the shown lines.
	/// </summary>
	public IInlayHintProvider? InlayHints { get; init; }

	/// <summary>
	/// Gets the provider that answers inline completion requests, which draw a suggestion as faded text after the caret.
	/// </summary>
	public IInlineCompletionProvider? InlineCompletions { get; init; }

	/// <summary>
	/// Gets the provider that answers code lens requests, which draw lines of text above the declarations.
	/// </summary>
	public ICodeLensProvider? CodeLenses { get; init; }

	/// <summary>
	/// Gets the provider that answers document color requests, which draw a swatch in front of each color.
	/// </summary>
	public IDocumentColorProvider? DocumentColors { get; init; }

	/// <summary>
	/// Gets the provider that answers color presentation requests, which write a color picked in a swatch back as text.
	/// </summary>
	public IColorPresentationProvider? ColorPresentations { get; init; }

	/// <summary>
	/// Gets the provider that answers linked editing requests, which keep ranges that change together equal while the user types.
	/// </summary>
	public ILinkedEditingRangeProvider? LinkedEditing { get; init; }

	/// <summary>
	/// Gets the provider that answers inline value requests, which draw the values of a stopped debugger at the ends of lines.
	/// </summary>
	public IInlineValueProvider? InlineValues { get; init; }

	/// <summary>
	/// Gets the provider that answers call hierarchy requests.
	/// </summary>
	public ICallHierarchyProvider? CallHierarchy { get; init; }

	/// <summary>
	/// Gets the provider that answers type hierarchy requests.
	/// </summary>
	public ITypeHierarchyProvider? TypeHierarchy { get; init; }

	/// <summary>
	/// Gets the provider that answers the document-symbol requests of the outline.
	/// </summary>
	public IDocumentSymbolProvider? DocumentSymbols { get; init; }

	/// <summary>
	/// Gets the provider that answers the folding-range requests of the folding margin.
	/// </summary>
	public IFoldingRangeProvider? Folding { get; init; }

	/// <summary>
	/// Gets the provider that answers workspace symbol requests across the files of the binding.
	/// </summary>
	public IWorkspaceSymbolProvider? WorkspaceSymbols { get; init; }

	/// <summary>
	/// Gets the target that receives the open, change and close of documents, for a language that needs them (Lua).
	/// </summary>
	public IDocumentSynchronizationTarget? DocumentSynchronization { get; init; }

	/// <summary>
	/// Gets the target that is told that a document is about to be written and returns the last edits to apply first (Lua).
	/// </summary>
	public IWillSaveTarget? WillSave { get; init; }

	/// <summary>
	/// Gets the target that is told about the files that the host creates, renames and deletes, and returns the edits that
	/// go with them (Lua updates <c>require</c> paths).
	/// </summary>
	public IFileOperationTarget? FileOperations { get; init; }

	/// <summary>
	/// Gets the target that takes the workspace folders that the host adds and removes at run time.
	/// </summary>
	public IWorkspaceFolderTarget? WorkspaceFolders { get; init; }

	/// <summary>
	/// Gets the source that tells the host that the answers of a feature are stale, so it requests them again (semantic
	/// tokens, inlay hints, code lenses).
	/// </summary>
	public IFeatureRefreshSource? FeatureRefresh { get; init; }
}
