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
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SelectionRanges;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.LanguageFeatures.WorkspaceSymbols;
using System;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The language-feature providers of one language binding, each present exactly when the language can answer it.
/// </summary>
/// <remarks>
/// <para>
/// A feature exists exactly when its provider is present: there is no separate capabilities flag set to keep in sync.
/// A language implements only the slots it can answer; every other slot stays <see langword="null"/>. There is one slot
/// for every CodeKit provider that the CodeKit language sample wires (29), so a language that hands every slot to one
/// language-server provider, as Lua does, gets all the server features without further work. Two further slots,
/// workspace symbols and workspace diagnostics, serve the workspace-wide views.
/// </para>
/// <para>
/// A feature set owns its backends (a language server provider, an analysis host) and disposes them in
/// <see cref="IAsyncDisposable.DisposeAsync"/>; it is created per binding and disposed when the workspace closes or the
/// binding is removed. One answerer per language: either a language server provider or in-process providers, never both.
/// </para>
/// </remarks>
public interface ILanguageFeatureSet : IAsyncDisposable
{
	/// <summary>
	/// Gets the provider that answers completion requests.
	/// </summary>
	ICompletionProvider? Completion => null;

	/// <summary>
	/// Gets the provider that answers hover requests.
	/// </summary>
	IHoverProvider? Hover => null;

	/// <summary>
	/// Gets the provider that answers signature-help requests.
	/// </summary>
	ISignatureHelpProvider? SignatureHelp => null;

	/// <summary>
	/// Gets the provider that answers code-action requests.
	/// </summary>
	ICodeActionProvider? CodeActions => null;

	/// <summary>
	/// Gets the provider that answers diagnostics requests, or <see langword="null"/> when the language publishes diagnostics instead.
	/// </summary>
	IDiagnosticsProvider? Diagnostics => null;

	/// <summary>
	/// Gets the source that publishes diagnostics, or <see langword="null"/> when the language answers requests instead.
	/// </summary>
	IDiagnosticsSource? DiagnosticsSource => null;

	/// <summary>
	/// Gets the source that publishes the diagnostics of files that are not open, which the project-wide Problems scope reads.
	/// </summary>
	IWorkspaceDiagnosticsSource? WorkspaceDiagnostics => null;

	/// <summary>
	/// Gets the source that publishes semantic tokens.
	/// </summary>
	ISemanticTokensSource? SemanticTokens => null;

	/// <summary>
	/// Gets the provider that answers formatting requests.
	/// </summary>
	IFormattingProvider? Formatting => null;

	/// <summary>
	/// Gets the provider that answers range formatting requests.
	/// </summary>
	IRangeFormattingProvider? RangeFormatting => null;

	/// <summary>
	/// Gets the provider that answers on-type formatting requests.
	/// </summary>
	IOnTypeFormattingProvider? OnTypeFormatting => null;

	/// <summary>
	/// Gets the provider that answers rename requests.
	/// </summary>
	IRenameProvider? Rename => null;

	/// <summary>
	/// Gets the provider that answers definition requests.
	/// </summary>
	IDefinitionProvider? Definitions => null;

	/// <summary>
	/// Gets the provider that answers type definition requests.
	/// </summary>
	ITypeDefinitionProvider? TypeDefinitions => null;

	/// <summary>
	/// Gets the provider that answers declaration requests.
	/// </summary>
	IDeclarationProvider? Declarations => null;

	/// <summary>
	/// Gets the provider that answers implementation requests.
	/// </summary>
	IImplementationProvider? Implementations => null;

	/// <summary>
	/// Gets the provider that answers reference requests.
	/// </summary>
	IReferenceProvider? References => null;

	/// <summary>
	/// Gets the provider that answers document highlight requests.
	/// </summary>
	IDocumentHighlightProvider? DocumentHighlights => null;

	/// <summary>
	/// Gets the provider that answers selection range requests, which grow and shrink the selection.
	/// </summary>
	ISelectionRangeProvider? SelectionRanges => null;

	/// <summary>
	/// Gets the provider that answers document link requests, which underline the ranges that open a file.
	/// </summary>
	IDocumentLinkProvider? DocumentLinks => null;

	/// <summary>
	/// Gets the provider that answers inlay hint requests, which draw labels between the characters of the shown lines.
	/// </summary>
	IInlayHintProvider? InlayHints => null;

	/// <summary>
	/// Gets the provider that answers inline completion requests, which draw a suggestion as faded text after the caret.
	/// </summary>
	IInlineCompletionProvider? InlineCompletions => null;

	/// <summary>
	/// Gets the provider that answers code lens requests, which draw lines of text above the declarations.
	/// </summary>
	ICodeLensProvider? CodeLenses => null;

	/// <summary>
	/// Gets the provider that answers document color requests, which draw a swatch in front of each color.
	/// </summary>
	IDocumentColorProvider? DocumentColors => null;

	/// <summary>
	/// Gets the provider that answers linked editing requests, which keep ranges that change together equal while the user types.
	/// </summary>
	ILinkedEditingRangeProvider? LinkedEditing => null;

	/// <summary>
	/// Gets the provider that answers inline value requests, which draw the values of a stopped debugger at the ends of lines.
	/// </summary>
	IInlineValueProvider? InlineValues => null;

	/// <summary>
	/// Gets the provider that answers call hierarchy requests.
	/// </summary>
	ICallHierarchyProvider? CallHierarchy => null;

	/// <summary>
	/// Gets the provider that answers type hierarchy requests.
	/// </summary>
	ITypeHierarchyProvider? TypeHierarchy => null;

	/// <summary>
	/// Gets the provider that answers the document-symbol requests of the outline.
	/// </summary>
	IDocumentSymbolProvider? DocumentSymbols => null;

	/// <summary>
	/// Gets the provider that answers the folding-range requests of the folding margin.
	/// </summary>
	IFoldingRangeProvider? Folding => null;

	/// <summary>
	/// Gets the provider that answers workspace symbol requests across the files of the binding.
	/// </summary>
	IWorkspaceSymbolProvider? WorkspaceSymbols => null;

	/// <summary>
	/// Gets the target that receives the open, change and close of documents, for a language that needs them (Lua).
	/// </summary>
	IDocumentSynchronizationTarget? DocumentSynchronization => null;
}
