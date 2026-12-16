using System.Collections.Generic;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// The <see cref="ISemanticTokenScopeMap"/> of IrisScript: the scopes of <see cref="IrisScriptSemanticTokenScopes"/>.
/// </summary>
public sealed class IrisScriptSemanticTokenScopeMap : ISemanticTokenScopeMap
{
	/// <summary>
	/// Gets the map; it has no state.
	/// </summary>
	public static IrisScriptSemanticTokenScopeMap Instance { get; } = new();

	/// <inheritdoc/>
	public string? GetScope(string tokenType, IReadOnlyList<string> modifiers)
		=> IrisScriptSemanticTokenScopes.GetScope(tokenType, modifiers);
}
