using System.Collections.Generic;
using System.Text.Json;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Editor tooling for one file format. A language knows nothing about engines, game versions or TombIDE.
/// </summary>
/// <remarks>
/// What an engine does with a language (which files, which builders, which catalogs, which level integration) is
/// described by the engine profile, not by the language. A language therefore has no capabilities flags (a feature
/// exists when its provider does), no comment syntax type (it comes from the language configuration file), no
/// document kind, no builder factory and no protected files.
/// </remarks>
public interface IScriptLanguage
{
	/// <summary>
	/// Gets the identifier of the language, for example <c>irisScript</c>, <c>gameFlow</c>, <c>trx</c> or <c>lua</c>.
	/// </summary>
	ScriptLanguageId Id { get; }

	/// <summary>
	/// Gets the name of the language as shown to the user; it is a proper name and is not localized.
	/// </summary>
	string DisplayName { get; }

	/// <summary>
	/// Gets the language configuration and the TextMate grammar of the language.
	/// </summary>
	ScriptLanguageAssets Assets { get; }

	/// <summary>
	/// Gets the scopes that the semantic token types of the language take in an editor theme, or <see langword="null"/> when the
	/// semantic token styles of the theme apply as they are (the language publishes the standard token types).
	/// </summary>
	ISemanticTokenScopeMap? SemanticTokenScopes => null;

	/// <summary>
	/// Gets a value indicating whether a name differs by its letter case (<c>Foo</c> and <c>foo</c> are two names), which decides what the marks of the word at the
	/// caret count as the same word. <see langword="true"/> by default; a language whose commands and variables ignore the case (IrisScript) says <see langword="false"/>.
	/// </summary>
	bool IsCaseSensitive => true;

	/// <summary>
	/// Gets a value indicating whether the brackets of the language nest in the code, so coloring them by depth helps the reader. <see langword="true"/> by default; a language
	/// whose only brackets are the delimiters of a section header (IrisScript: <c>[Level]</c>) says <see langword="false"/>, because its grammar colors those already.
	/// </summary>
	bool HasNestedBrackets => true;

	/// <summary>
	/// Gets the custom editors the language offers, for example the IrisScript string table for language files.
	/// </summary>
	IReadOnlyList<CustomEditorContribution> CustomEditors { get; }

	/// <summary>
	/// Turns the options of a language binding into a typed options object, or reports why they are invalid.
	/// </summary>
	/// <param name="options">The options of the binding, or <see langword="null"/> when it has none.</param>
	/// <returns>
	/// The typed options, or the validation issues; the defaults of the language when <paramref name="options"/>
	/// is <see langword="null"/>.
	/// </returns>
	ScriptLanguageOptionsResult ParseOptions(JsonElement? options);

	/// <summary>
	/// Creates the feature set of one binding.
	/// </summary>
	/// <param name="binding">What the binding sees: folders, options, document snapshots, resources and a logger.</param>
	/// <returns>The feature set; the caller owns it and disposes it when the workspace closes or the binding is removed.</returns>
	/// <remarks>
	/// The call is cheap and never blocks: servers and analysis hosts start lazily on first use.
	/// </remarks>
	ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding);

	/// <summary>
	/// Creates the features that the preview of a sample text shows: what a language can tell about a text on its own, without the open documents of the project, a
	/// server or an analysis host.
	/// </summary>
	/// <param name="binding">What the binding sees: folders, options and resources.</param>
	/// <returns>
	/// The features; <see cref="LanguageFeatures.None"/> by default. A language whose colors come from its features (semantic tokens) returns the ones that color the
	/// sample, and the caller gives the sample to <see cref="LanguageFeatures.DocumentSynchronization"/> like an editor gives it a document. They hold nothing that needs a dispose.
	/// </returns>
	LanguageFeatures CreatePreviewFeatures(LanguageBindingContext binding)
		=> LanguageFeatures.None;
}
