using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The Lua language as the studio serves it: the language of the library, with the use of the language server switched by a setting.
/// </summary>
/// <remarks>
/// <para>
/// With the setting off a binding gets a feature set with no providers, so its files keep the grammar, the folding and the editing behaviours of the language
/// configuration and no server is started or waited for. The setting is read when a feature set is created, which is the first use of the binding and every
/// restart.
/// </para>
/// </remarks>
internal sealed class StudioLuaLanguage(LuaLanguage inner, Func<bool> useServer) : IScriptLanguage
{
	/// <inheritdoc/>
	public ScriptLanguageId Id => inner.Id;

	/// <inheritdoc/>
	public string DisplayName => inner.DisplayName;

	/// <inheritdoc/>
	public ScriptLanguageAssets Assets => inner.Assets;

	/// <inheritdoc/>
	public ISemanticTokenScopeMap? SemanticTokenScopes => ((IScriptLanguage)inner).SemanticTokenScopes;

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors => inner.CustomEditors;

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
		=> inner.ParseOptions(options);

	/// <inheritdoc/>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
		=> useServer() ? inner.CreateFeatures(binding) : new LanguageFeatureSet(LanguageFeatures.None);
}
