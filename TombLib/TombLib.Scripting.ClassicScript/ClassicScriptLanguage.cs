using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.ClassicScript.Cleaning;
using TombLib.Scripting.ClassicScript.Commands;
using TombLib.Scripting.ClassicScript.Completion;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Documents;
using TombLib.Scripting.ClassicScript.Features;
using TombLib.Scripting.ClassicScript.Hover;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Navigation;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using NgDialect = TRNGScriptCompiler.LanguageService.ClassicScriptDialect;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// The ClassicScript language: the script and language files of the TR4 and TRNG engines.
/// </summary>
/// <remarks>
/// <para>
/// A binding has typed options (<see cref="ClassicScriptOptions"/>: dialect, constants file, main language). The feature set of a
/// binding offers the completion, hover, signature help, definition and formatting providers, which read the reference data of
/// NG_Scripter.NET, and the folding, outline, link and semantic token adapters over its language service (the semantic token source is
/// also the document synchronization target the editor host reports to, and the <see cref="IClassicScriptProjectNotifications"/> that a
/// file watcher reports changes on disk to). Diagnostics depend on the
/// dialect: the <c>tr4</c> dialect uses the regex <see cref="ClassicScriptDiagnosticsProvider"/>; the <c>trng</c> dialect uses
/// <see cref="NgScripterDiagnosticsSource"/>, which the feature set owns together with its compiler host, and which needs a
/// <see cref="ClassicScriptLanguageHost"/> (the dispatcher and the open buffers of the application).
/// </para>
/// <para>
/// The string table is a custom editor for the language files: the default editor of a <c>.txt</c> file whose first section is
/// one of the string sections.
/// </para>
/// </remarks>
public sealed class ClassicScriptLanguage : IScriptLanguage
{
	/// <summary>
	/// The identifier of the string table editor, under which the application registers its editor factory.
	/// </summary>
	public const string StringTableEditorId = "classicScript.stringTable";

	/// <summary>
	/// The localization key of the name of the string table editor.
	/// </summary>
	public const string StringTableEditorNameKey = "ClassicScriptLanguage.StringTableEditor";

	private const string DialectOption = "dialect";
	private const string ConstantsFileOption = "constantsFile";
	private const string MainLanguageOption = "mainLanguage";

	private readonly ClassicScriptLanguageHost? _host;
	private readonly ClassicScriptLabels _labels;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptLanguage"/> class.
	/// </summary>
	/// <param name="host">
	/// What the application supplies for the project-wide TRNG diagnostics, or <see langword="null"/> for a language without them
	/// (the <c>trng</c> dialect then has no diagnostics source).
	/// </param>
	/// <param name="labels">The texts the language shows, or <see langword="null"/> for the English defaults.</param>
	public ClassicScriptLanguage(ClassicScriptLanguageHost? host = null, ClassicScriptLabels? labels = null)
	{
		_host = host;
		_labels = labels ?? new ClassicScriptLabels();

		var classifier = new ClassicScriptFileClassificationService(new ClassicScriptLineService());

		CustomEditors =
		[
			new CustomEditorContribution(
				StringTableEditorId,
				StringTableEditorNameKey,
				["*.txt"],
				text => classifier.GetFileKind(text) == ClassicScriptFileKind.Strings,
				IsDefault: true)
		];
	}

	/// <inheritdoc/>
	public ScriptLanguageId Id => ClassicScriptIds.Language;

	/// <inheritdoc/>
	public string DisplayName => "ClassicScript";

	// The language configuration and the generic TextMate grammar are the files of TRNGScriptCompiler.LanguageService, which this project
	// copies to these places at build time (the exact colour of a command or a mnemonic comes from the semantic tokens on top, D2).
	/// <inheritdoc/>
	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/ClassicScript/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "Languages/ClassicScript/classicscript.tmLanguage.json"),
		"source.classicscript");

	/// <inheritdoc/>
	public ISemanticTokenScopeMap? SemanticTokenScopes => ClassicScriptSemanticTokenScopeMap.Instance;

	/// <inheritdoc/>
	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; }

	/// <inheritdoc/>
	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new ClassicScriptOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();
		var parsed = new ClassicScriptOptions();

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
	/// With a host, the <c>trng</c> dialect creates its diagnostics source here, so the call must be made on the dispatcher thread
	/// of the host. Nothing runs until the application reports a change of the project.
	/// </remarks>
	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
	{
		ClassicScriptOptions options = binding.GetOptions<ClassicScriptOptions>() ?? new ClassicScriptOptions();

		// The binding shares one language service, one cached environment and one parse of each document between all its features. The
		// unsaved texts come from what the editor host reports, never from the application thread.
		var context = new ClassicScriptProjectContext(
			options.Dialect == ClassicScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng,
			() => NgScripterOptionsBuilder.Create(binding, options),
			new ClassicScriptOpenBuffers(binding.Logger));

		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService(context.Reference, options.Dialect);
		var syntaxCatalogService = new ClassicScriptSyntaxCatalogService(context.Reference);
		var commandCatalogService = new ClassicScriptCommandCatalogService(context.Reference);
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService, new BindingLogger<ClassicScriptCommandService>(binding.Logger));
		var semanticTokens = new ClassicScriptSemanticTokensSource(context, binding.Logger);
		var indexService = new ClassicScriptIndexService(commandService, lineService, mnemonicCatalogService, new BindingLogger<ClassicScriptIndexService>(binding.Logger));

		var features = new LanguageFeatures
		{
			// The file names of an #INCLUDE line come from the path of the document, so a wrapper answers that line and hands the rest on.
			Completion = new ClassicScriptIncludeCompletionProvider(new ClassicScriptCompletionProvider(commandService, mnemonicCatalogService, commandCatalogService)),
			Hover = new ClassicScriptHoverProvider(lineService, commandService, mnemonicCatalogService),
			SignatureHelp = new ClassicScriptSignatureHelpProvider(commandService),
			Definitions = new ClassicScriptDefinitionProvider(commandService),
			Formatting = new ClassicScriptFormattingProvider(new ClassicScriptDocumentFormatter(_host?.GetFormatOptions)),
			Folding = new ClassicScriptFoldingProvider(context),
			DocumentSymbols = new ClassicScriptSymbolProvider(context),
			DocumentLinks = new ClassicScriptLinkProvider(context, _labels),
			SemanticTokens = semanticTokens,
			DocumentSynchronization = semanticTokens
		};

		if (options.Dialect == ClassicScriptDialect.Tr4)
			return new ClassicScriptFeatureSet(features with { Diagnostics = new ClassicScriptDiagnosticsProvider(lineService, commandService, syntaxCatalogService) }, indexService, semanticTokens);

		if (_host is null)
			return new ClassicScriptFeatureSet(features, indexService, semanticTokens);

		var source = new NgScripterDiagnosticsSource(binding, options, _host.GetOpenBuffers, _host.Dispatcher);

		return new ClassicScriptFeatureSet(features with { DiagnosticsSource = source, WorkspaceDiagnostics = source }, indexService, semanticTokens, source);
	}

	private static ClassicScriptDialect? ParseDialect(JsonElement value, List<ScriptLanguageOptionsIssue> issues)
	{
		string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;

		switch (text)
		{
			case "tr4":
				return ClassicScriptDialect.Tr4;

			case "trng":
				return ClassicScriptDialect.Trng;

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
