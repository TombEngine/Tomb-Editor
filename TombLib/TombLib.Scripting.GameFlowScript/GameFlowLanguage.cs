using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.GameFlowScript.Completion;
using TombLib.Scripting.GameFlowScript.Diagnostics;
using TombLib.Scripting.GameFlowScript.Folding;
using TombLib.Scripting.GameFlowScript.Hover;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.GameFlowScript;

/// <summary>
/// The GameFlow language: the <c>Script.txt</c> of the TR2 and TR3 engines.
/// </summary>
/// <remarks>
/// The feature set of a binding offers completion, hover, definition, diagnostics (unknown keywords, unclosed or doubly closed sections,
/// level names), folding of the block sections and the document symbols (the blocks, which pin their header and feed the breadcrumbs and the Outline). GameFlow has no options and no custom editors, and it knows no engine: whether a
/// TR3 engine needs the version 2 compiler is a builder concern.
/// </remarks>
public sealed class GameFlowLanguage : IScriptLanguage
{
	/// <inheritdoc/>
	public ScriptLanguageId Id => GameFlowIds.Language;

	/// <inheritdoc/>
	public string DisplayName => "GameFlow";

	// The language configuration and the TextMate grammar ship with this project (Configs/Languages/GameFlow).
	/// <inheritdoc/>
	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/GameFlow/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/GameFlow/gameflow.tmLanguage.json"),
		"source.gameflow");

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new GameFlowOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();

		foreach (JsonProperty property in options.Value.EnumerateObject())
			issues.Add(new(property.Name, "GameFlow has no options."));

		return issues.Count == 0 ? ScriptLanguageOptionsResult.Success(new GameFlowOptions()) : ScriptLanguageOptionsResult.Failure(issues);
	}

	/// <inheritdoc/>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
	{
		var lineService = new GameFlowScriptLineService();
		var documentService = new GameFlowScriptDocumentService(lineService);

		var features = new LanguageFeatures
		{
			Completion = new GameFlowCompletionProvider(),
			Hover = new GameFlowHoverProvider(),
			Definitions = new GameFlowDefinitionProvider(documentService),
			Diagnostics = new GameFlowDiagnosticsProvider(lineService),
			Folding = new GameFlowFoldingRangeProvider(lineService),
			DocumentSymbols = new GameFlowDocumentSymbolProvider(lineService)
		};

		return new LanguageFeatureSet(features);
	}
}
