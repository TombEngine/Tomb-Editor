using System.Collections.Generic;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Maps the semantic token types of a language to the TextMate scopes of the editor themes, so a theme that has no semantic token
/// rule for the language still colours its tokens.
/// </summary>
/// <remarks>
/// A language whose semantic tokens are the standard types of the language server protocol (Lua) needs no map: the
/// <c>semanticTokenColors</c> of the theme style them. A language with its own token types (ClassicScript) names the scope that each
/// type takes, and the editor resolves that scope through the token rules of the theme, which every theme has.
/// </remarks>
public interface ISemanticTokenScopeMap
{
	/// <summary>
	/// Gets the scope of a token.
	/// </summary>
	/// <param name="tokenType">The type of the token, as the legend of the language names it.</param>
	/// <param name="modifiers">The modifiers of the token.</param>
	/// <returns>The scope, or <see langword="null"/> for a token that the grammar colours already.</returns>
	string? GetScope(string tokenType, IReadOnlyList<string> modifiers);
}
