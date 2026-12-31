using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Diagnostics;
using TombLib.Scripting.TRX.Folding;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Navigation;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX;

/// <summary>
/// The TRX language: the JSON5 game flow files (<c>gameflow.json5</c> and its level files) of the TR1X, TR2X and TR3X engines.
/// </summary>
/// <remarks>
/// The feature set of a binding offers schema-driven completion and hover, definition and folding, and, when the binding options
/// name the engine version, the removed-keyword diagnostics. The GameFlow schema is read through the resource locator of the
/// binding. The language has no custom editors and no engine knowledge: the version is data in the options.
/// </remarks>
public sealed class TrxLanguage : IScriptLanguage
{
	private const string EngineVersionOption = "engineVersion";

	/// <summary>
	/// The identifier of the TRX language, which a profile names.
	/// </summary>
	public static ScriptLanguageId LanguageId { get; } = new("trx");

	/// <inheritdoc/>
	public ScriptLanguageId Id => LanguageId;

	/// <inheritdoc/>
	public string DisplayName => "TRX";

	// The language configuration and the TextMate grammar (JSON5) ship with this project (Configs/Languages/TRX).
	/// <inheritdoc/>
	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/TRX/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/TRX/trx.tmLanguage.json"),
		"source.trx");

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new TrxOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();
		Version? engineVersion = null;

		foreach (JsonProperty property in options.Value.EnumerateObject())
		{
			if (property.Name != EngineVersionOption)
			{
				issues.Add(new(property.Name, "Unknown option."));
				continue;
			}

			if (property.Value.ValueKind == JsonValueKind.String && Version.TryParse(property.Value.GetString(), out Version? parsed))
				engineVersion = parsed;
			else
				issues.Add(new(EngineVersionOption, "The engine version must be a version string such as \"4.8\"."));
		}

		return issues.Count == 0 ? ScriptLanguageOptionsResult.Success(new TrxOptions(engineVersion)) : ScriptLanguageOptionsResult.Failure(issues);
	}

	/// <inheritdoc/>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
	{
		TrxOptions options = binding.GetOptions<TrxOptions>() ?? new TrxOptions();

		var schemaService = new TRXGameFlowSchemaService(TRXResourcePaths.GetGameFlowSchemaPath(binding.Resources), binding.Logger);
		var lineService = new TRXLineService();
		var documentService = new TRXDocumentService(lineService);

		var features = new LanguageFeatures
		{
			Completion = new TRXGameFlowCompletionService(schemaService, binding.Logger),
			Hover = new TRXGameFlowHoverService(schemaService, binding.Logger),
			Definitions = new TRXDefinitionProvider(documentService),
			Folding = new TrxFoldingRangeProvider(),
			DocumentSymbols = new TrxDocumentSymbolProvider(),
			Diagnostics = options.EngineVersion is { } engineVersion ? new TrxDiagnosticsProvider(lineService, engineVersion) : null
		};

		return new LanguageFeatureSet(features);
	}
}
