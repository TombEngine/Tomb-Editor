using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Names the static editor assets of a language: its language configuration and its TextMate grammar.
/// </summary>
/// <remarks>
/// <para>
/// Comment syntax, brackets, indentation rules and the word pattern come from the language configuration file only;
/// there is no separate comment syntax type.
/// </para>
/// <para>
/// Both files are optional. A language without a grammar shows its text in the colour of the editor, and a language without
/// a configuration has no comments, pairs or indentation rules; neither is a fault and neither logs a warning
/// (<see cref="None"/>, the assets of plain text). A file that a language names and that is missing is a fault.
/// </para>
/// </remarks>
/// <param name="LanguageConfiguration">
/// The <c>language-configuration.json</c> file: comments, brackets, indentation and word pattern; <see langword="null"/> for a language
/// that has none.
/// </param>
/// <param name="Grammar">The TextMate grammar file, or <see langword="null"/> for a language that has none.</param>
/// <param name="GrammarScopeName">
/// The root scope name of the grammar, for example <c>source.lua</c>; <see langword="null"/> when there is no grammar.
/// </param>
public sealed record ScriptLanguageAssets(ScriptResourceFile? LanguageConfiguration, ScriptResourceFile? Grammar, string? GrammarScopeName)
{
	/// <summary>
	/// Gets the assets of a language that has neither a language configuration nor a grammar (plain text).
	/// </summary>
	public static ScriptLanguageAssets None { get; } = new(null, null, null);

	/// <summary>
	/// Gets the full path of the language configuration file.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <returns>The full path, or <see langword="null"/> when the language has no language configuration.</returns>
	public string? ResolveLanguageConfiguration(IScriptResourceLocator locator)
		=> LanguageConfiguration?.Resolve(locator);

	/// <summary>
	/// Gets the full path of the TextMate grammar file.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <returns>The full path, or <see langword="null"/> when the language has no grammar.</returns>
	public string? ResolveGrammar(IScriptResourceLocator locator)
		=> Grammar?.Resolve(locator);
}
