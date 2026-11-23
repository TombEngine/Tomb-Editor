using System.Collections.Generic;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// The <see cref="ISemanticTokenScopeMap"/> of ClassicScript: the scopes of <see cref="ClassicScriptSemanticTokenScopes"/>.
/// </summary>
public sealed class ClassicScriptSemanticTokenScopeMap : ISemanticTokenScopeMap
{
	/// <summary>
	/// Gets the map; it has no state.
	/// </summary>
	public static ClassicScriptSemanticTokenScopeMap Instance { get; } = new();

	/// <inheritdoc/>
	public string? GetScope(string tokenType, IReadOnlyList<string> modifiers)
		=> ClassicScriptSemanticTokenScopes.GetScope(tokenType, modifiers);
}
