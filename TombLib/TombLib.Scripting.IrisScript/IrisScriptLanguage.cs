using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.Cleaning;
using TombLib.Scripting.IrisScript.Commands;
using TombLib.Scripting.IrisScript.Completion;
using TombLib.Scripting.IrisScript.Documents;
using TombLib.Scripting.IrisScript.Features;
using TombLib.Scripting.IrisScript.Hover;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Navigation;
using TombLib.Scripting.IrisScript.ReferenceData;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Signatures;
using TombLib.Scripting.IrisScript.Syntaxes;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using NgDialect = IrisScript.IrisScriptDialect;

namespace TombLib.Scripting.IrisScript;

/// <summary>
/// The IrisScript language: the script and language files of the TR4 and TRNG engines.
/// </summary>
/// <remarks>
/// <para>
/// A binding has typed options (<see cref="IrisScriptOptions"/>: dialect, constants file, main language). The feature set of a
/// binding offers the completion, hover, signature help, definition and formatting providers, which read the reference data of
/// IrisScript, and the folding, outline, link and semantic token adapters over its language service (the semantic token source is
/// also the document synchronization target the editor host reports to, and the <see cref="IIrisScriptProjectNotifications"/> that a
/// file watcher reports changes on disk to). The diagnostics of both dialects (<c>tr4</c> and <c>trng</c>) come from the compiler
/// through <see cref="NgScripterDiagnosticsSource"/>, which the feature set owns together with its compiler host, and which needs a
/// <see cref="IrisScriptLanguageHost"/> (the dispatcher and the open buffers of the application).
/// </para>
/// <para>
/// The string table is a custom editor for the language files: the default editor of a <c>.txt</c> file whose first section is
/// one of the string sections.
/// </para>
/// </remarks>
public sealed class IrisScriptLanguage : IScriptLanguage
{
	/// <summary>
	/// The identifier of the string table editor, under which the application registers its editor factory.
	/// </summary>
	public const string StringTableEditorId = "irisScript.stringTable";

	/// <summary>
	/// The localization key of the name of the string table editor.
	/// </summary>
	public const string StringTableEditorNameKey = "IrisScriptLanguage.StringTableEditor";

	private const string DialectOption = "dialect";
	private const string ConstantsFileOption = "constantsFile";
	private const string MainLanguageOption = "mainLanguage";

	private readonly IrisScriptLanguageHost? _host;
	private readonly IrisScriptLabels _labels;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptLanguage"/> class.
	/// </summary>
	/// <param name="host">
	/// What the application supplies for the project-wide TRNG diagnostics, or <see langword="null"/> for a language without them
	/// (a binding then has no diagnostics source).
	/// </param>
	/// <param name="labels">The texts the language shows, or <see langword="null"/> for the English defaults.</param>
	public IrisScriptLanguage(IrisScriptLanguageHost? host = null, IrisScriptLabels? labels = null)
	{
		_host = host;
		_labels = labels ?? new IrisScriptLabels();

		var classifier = new IrisScriptFileClassificationService(new IrisScriptLineService());

		CustomEditors =
		[
			new CustomEditorContribution(
				StringTableEditorId,
				StringTableEditorNameKey,
				["*.txt"],
				text => classifier.GetFileKind(text) == IrisScriptFileKind.Strings,
				IsDefault: true)
		];
	}

	/// <inheritdoc/>
	public ScriptLanguageId Id => IrisScriptIds.Language;

	/// <inheritdoc/>
	public string DisplayName => "IrisScript";

	// The language configuration and the generic TextMate grammar are the files of IrisScript.LanguageService, which this project
	// copies to these places at build time (the exact color of a command or a mnemonic comes from the semantic tokens on top).
	/// <inheritdoc/>
	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/IrisScript/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/IrisScript/irisscript.tmLanguage.json"),
		"source.irisscript");

	/// <inheritdoc/>
	public ISemanticTokenScopeMap? SemanticTokenScopes => IrisScriptSemanticTokenScopeMap.Instance;

	/// <inheritdoc/>
	/// <remarks>The commands, the variables and the values of a script ignore the case.</remarks>
	public bool IsCaseSensitive => false;

	/// <inheritdoc/>
	/// <remarks>The only brackets of a script delimit the name of a section, and the grammar colors that.</remarks>
	public bool HasNestedBrackets => false;

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; }

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new IrisScriptOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();
		var parsed = new IrisScriptOptions();

		foreach (JsonProperty property in options.Value.EnumerateObject())
		{
			switch (property.Name)
			{
				case DialectOption:
					parsed = parsed with { Dialect = ParseDialect(property.Value, issues) ?? parsed.Dialect };
					break;

				case ConstantsFileOption:
					parsed = parsed with { ConstantsFile = ParseText(property, issues) ?? parsed.ConstantsFile };
					break;

				case MainLanguageOption:
					parsed = parsed with { MainLanguage = ParseText(property, issues) ?? parsed.MainLanguage };
					break;

				default:
					issues.Add(new(property.Name, "Unknown option."));
					break;
			}
		}

		return issues.Count == 0 ? ScriptLanguageOptionsResult.Success(parsed) : ScriptLanguageOptionsResult.Failure(issues);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// With a host, a binding creates its diagnostics source here, so the call must be made on the dispatcher thread
	/// of the host. Nothing runs until the application reports a change of the project.
	/// </remarks>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
	{
		IrisScriptOptions options = binding.GetOptions<IrisScriptOptions>() ?? new IrisScriptOptions();

		// The binding shares one language service, one cached environment and one parse of each document between all its features. The
		// unsaved texts come from what the editor host reports, never from the application thread.
		IrisScriptProjectContext context = CreateContext(binding, options);

		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService(context.Reference, options.Dialect);
		var syntaxCatalogService = new IrisScriptSyntaxCatalogService(context.Reference);
		var commandCatalogService = new IrisScriptCommandCatalogService(context.Reference);
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService, new BindingLogger<IrisScriptCommandService>(binding.Logger));
		var semanticTokens = new IrisScriptSemanticTokensSource(context, binding.Logger);
		var indexService = new IrisScriptIndexService(commandService, lineService, mnemonicCatalogService, new BindingLogger<IrisScriptIndexService>(binding.Logger));

		var features = new LanguageFeatures
		{
			// The file names of an #INCLUDE line come from the path of the document, so a wrapper answers that line and hands the rest on.
			Completion = new IrisScriptIncludeCompletionProvider(new IrisScriptCompletionProvider(commandService, mnemonicCatalogService, commandCatalogService)),
			Hover = new IrisScriptHoverProvider(lineService, commandService, mnemonicCatalogService),
			SignatureHelp = new IrisScriptSignatureHelpProvider(commandService),
			Definitions = new IrisScriptDefinitionProvider(commandService, context),
			Formatting = new IrisScriptFormattingProvider(new IrisScriptDocumentFormatter(_host?.GetFormatOptions)),
			Folding = new IrisScriptFoldingProvider(context),
			DocumentSymbols = new IrisScriptSymbolProvider(context),
			DocumentLinks = new IrisScriptLinkProvider(context, _labels),
			SemanticTokens = semanticTokens,
			DocumentSynchronization = semanticTokens
		};

		if (_host is null)
			return new IrisScriptFeatureSet(features, indexService, semanticTokens);

		var source = new NgScripterDiagnosticsSource(binding, options, _host.GetOpenBuffers, _host.Dispatcher, getOpenTexts: _host.GetOpenTexts);

		return new IrisScriptFeatureSet(features with { DiagnosticsSource = source, WorkspaceDiagnostics = source, ProjectCheck = source }, indexService, semanticTokens, source);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The semantic tokens only: they tell a command of the classic script from one that TRNG added, which the grammar cannot, so the sample of the Options window shows
	/// the colors that an editor of the project shows. The service reads the text it is given for the sample; the context around it still reads the project (Script.txt and
	/// the files it includes, the language files and the TRNG environment) on a pool thread, as the context of an editor does.
	/// </remarks>
	public LanguageFeatures CreatePreviewFeatures(LanguageBindingContext binding)
	{
		var semanticTokens = new IrisScriptSemanticTokensSource(CreateContext(binding, binding.GetOptions<IrisScriptOptions>() ?? new IrisScriptOptions()), binding.Logger);

		return new LanguageFeatures { SemanticTokens = semanticTokens, DocumentSynchronization = semanticTokens };
	}

	private static IrisScriptProjectContext CreateContext(LanguageBindingContext binding, IrisScriptOptions options)
		=> new(options.Dialect == IrisScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng, () => NgScripterOptionsBuilder.Create(binding, options), new IrisScriptOpenBuffers(binding.Logger));

	private static IrisScriptDialect? ParseDialect(JsonElement value, List<ScriptLanguageOptionsIssue> issues)
	{
		string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;

		switch (text)
		{
			case "tr4":
				return IrisScriptDialect.Tr4;

			case "trng":
				return IrisScriptDialect.Trng;

			default:
				issues.Add(new(DialectOption, "The dialect must be \"tr4\" or \"trng\"."));
				return null;
		}
	}

	private static string? ParseText(JsonProperty property, List<ScriptLanguageOptionsIssue> issues)
	{
		string? text = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;

		if (!string.IsNullOrWhiteSpace(text))
			return text;

		issues.Add(new(property.Name, "The option must be a non-empty string."));

		return null;
	}

	// The services log through a typed logger; the binding supplies one untyped logger for everything it owns.
	private sealed class BindingLogger<T> : ILogger<T>
	{
		private readonly ILogger _logger;

		public BindingLogger(ILogger logger)
			=> _logger = logger;

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> _logger.BeginScope(state);

		public bool IsEnabled(LogLevel logLevel)
			=> _logger.IsEnabled(logLevel);

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			=> _logger.Log(logLevel, eventId, state, exception, formatter);
	}
}
