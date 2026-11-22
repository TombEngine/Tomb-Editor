using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua.Server;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Lua;

/// <summary>
/// The Lua language: the scripts of the Tomb Engine, and any engine that runs Lua next to its own script format.
/// </summary>
/// <remarks>
/// <para>
/// Lua is served by one language server provider per binding. The provider implements every provider contract, so the feature set hands it
/// to every slot that takes one, including the workspace diagnostics of files that are not open, and owns it: disposing the set stops the
/// server. The provider starts the server lazily, so creating the set never blocks.
/// </para>
/// <para>
/// The language knows no engine and has no options. The <c>.luarc.json</c> of the project configures the server (see <see cref="LuaServerSetup"/>).
/// </para>
/// </remarks>
public sealed class LuaLanguage : IScriptLanguage
{
	private readonly Func<LanguageBindingContext, ILanguageServerFeatureProvider> _providerFactory;

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaLanguage"/> class that serves its bindings with the bundled Lua language server.
	/// </summary>
	public LuaLanguage()
		: this(LuaServerSetup.CreateProvider)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaLanguage"/> class with the factory that creates the provider of a binding.
	/// </summary>
	/// <param name="providerFactory">Creates the provider that the feature set of a binding owns.</param>
	internal LuaLanguage(Func<LanguageBindingContext, ILanguageServerFeatureProvider> providerFactory)
		=> _providerFactory = providerFactory;

	/// <inheritdoc/>
	public ScriptLanguageId Id => LuaIds.Language;

	/// <inheritdoc/>
	public string DisplayName => "Lua";

	// The language configuration ships with this project (Configs/Languages/Lua). The grammar is the one the editor of the current studio
	// already loads (TODO(phase 3, "Highlighting per D2"): it moves next to the language with the editor host).
	/// <inheritdoc/>
	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/Lua/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "TextEditors/Grammars/Lua/lua.tmLanguage.json"),
		"source.lua");

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new LuaOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();

		foreach (JsonProperty property in options.Value.EnumerateObject())
			issues.Add(new(property.Name, "Lua has no options; the .luarc.json of the project configures the language server."));

		return issues.Count == 0 ? ScriptLanguageOptionsResult.Success(new LuaOptions()) : ScriptLanguageOptionsResult.Failure(issues);
	}

	/// <inheritdoc/>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
	{
		ILanguageServerFeatureProvider provider = _providerFactory(binding);

		return new LanguageFeatureSet(CreateFeatures(provider), provider);
	}

	/// <summary>
	/// Hands a language server provider to every slot that takes one.
	/// </summary>
	/// <param name="provider">The provider.</param>
	/// <returns>The features; they do not own the provider.</returns>
	internal static LanguageFeatures CreateFeatures(ILanguageServerFeatureProvider provider)
	{
		return new LanguageFeatures
		{
			Completion = provider,
			Hover = provider,
			SignatureHelp = provider,
			CodeActions = provider,
			DiagnosticsSource = provider,
			WorkspaceDiagnostics = provider,
			SemanticTokens = provider,
			Formatting = provider,
			RangeFormatting = provider,
			OnTypeFormatting = provider,
			Rename = provider,
			Definitions = provider,
			TypeDefinitions = provider,
			Declarations = provider,
			Implementations = provider,
			References = provider,
			DocumentHighlights = provider,
			SelectionRanges = provider,
			DocumentLinks = provider,
			InlayHints = provider,
			InlineCompletions = provider,
			CodeLenses = provider,
			DocumentColors = provider,
			ColorPresentations = provider,
			LinkedEditing = provider,
			InlineValues = provider,
			CallHierarchy = provider,
			TypeHierarchy = provider,
			DocumentSymbols = provider,
			Folding = provider,
			WorkspaceSymbols = provider,
			DocumentSynchronization = provider,
			WillSave = provider,
			FileOperations = provider,
			WorkspaceFolders = provider,
			FeatureRefresh = provider
		};
	}
}
