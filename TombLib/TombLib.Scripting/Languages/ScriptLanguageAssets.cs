using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Names the static editor assets of a language: its language configuration and its TextMate grammar.
/// </summary>
/// <remarks>
/// Comment syntax, brackets, indentation rules and the word pattern come from the language configuration file only;
/// there is no separate comment syntax type.
/// </remarks>
/// <param name="LanguageConfiguration">The <c>language-configuration.json</c> file: comments, brackets, indentation and word pattern.</param>
/// <param name="Grammar">The TextMate grammar file.</param>
/// <param name="GrammarScopeName">The root scope name of the grammar, for example <c>source.lua</c>.</param>
public sealed record ScriptLanguageAssets(ScriptResourceFile LanguageConfiguration, ScriptResourceFile Grammar, string GrammarScopeName);
