using System;
using System.Collections.Generic;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Maps the semantic token types of the ClassicScript language service to the TextMate scopes of the token scope table of the editor
/// themes (<c>Themes/README.md</c>), so any VS Code colour theme colours a token.
/// </summary>
/// <remarks>
/// A scope ends with the language suffix <c>.classicscript</c>, as the converted themes expect; a token the language does not know
/// (an unknown command, section or name) or that its dialect lacks takes a scope under <c>invalid</c>, which a theme colours as an
/// error. The number and text tokens have no scope: the grammar colours them already, and a semantic token would only repaint them.
/// </remarks>
public static class ClassicScriptSemanticTokenScopes
{
	/// <summary>
	/// The language suffix every scope ends with.
	/// </summary>
	public const string LanguageSuffix = ".classicscript";

	/// <summary>
	/// The modifier that marks a token the dialect of the binding lacks, such as an NG command of the TR4 dialect.
	/// </summary>
	public const string NotInDialectModifier = "notInDialect";

	private const string NotInDialectScope = "invalid.deprecated" + LanguageSuffix;

	private static readonly Dictionary<string, string> s_scopes = new(StringComparer.Ordinal)
	{
		["section"] = "entity.name.tag.section" + LanguageSuffix,
		["unknownSection"] = "invalid.illegal.section" + LanguageSuffix,
		["directive"] = "keyword.control.directive" + LanguageSuffix,
		["classicCommand"] = "support.function.command" + LanguageSuffix,
		["ngCommand"] = "entity.other.attribute-name.command" + LanguageSuffix,
		["unknownCommand"] = "invalid.illegal.command" + LanguageSuffix,
		["constant"] = "constant.language.mnemonic" + LanguageSuffix,
		["pluginConstant"] = "constant.language.mnemonic" + LanguageSuffix,
		["slot"] = "constant.language.mnemonic" + LanguageSuffix,
		["staticObject"] = "constant.language.mnemonic" + LanguageSuffix,
		["define"] = "constant.language.mnemonic" + LanguageSuffix,
		["unknownName"] = "invalid.illegal.name" + LanguageSuffix
	};

	/// <summary>
	/// Gets the scope of a token.
	/// </summary>
	/// <param name="tokenType">The type of the token, one of the <c>TokenTypes</c> of the language service legend.</param>
	/// <param name="modifiers">The modifiers of the token.</param>
	/// <returns>The scope, or <see langword="null"/> for a token that the grammar colours (numbers and text).</returns>
	public static string? GetScope(string tokenType, IReadOnlyList<string> modifiers)
	{
		if (!s_scopes.TryGetValue(tokenType, out string? scope))
			return null;

		foreach (string modifier in modifiers)
		{
			if (modifier == NotInDialectModifier)
				return NotInDialectScope;
		}

		return scope;
	}
}
