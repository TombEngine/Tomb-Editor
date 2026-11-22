using System;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Diagnostics;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.UI.TRX.Completion;

namespace TombLib.Scripting.UI.TRX;

/// <summary>
/// Aggregates the services used by the TRX editor.
/// </summary>
public sealed class TRXLanguageServices
{
	/// <summary>
	/// Initializes a new instance of the <see cref="TRXLanguageServices"/> class.
	/// </summary>
	/// <param name="schemaService">The GameFlow schema service.</param>
	/// <param name="lineService">The TRX line service.</param>
	/// <param name="documentService">The TRX document service.</param>
	/// <param name="definitionProvider">The definition provider.</param>
	/// <param name="completionProvider">The completion provider.</param>
	/// <param name="hoverProvider">The hover provider.</param>
	public TRXLanguageServices(
		ITRXGameFlowSchemaService schemaService,
		ITRXLineService lineService,
		ITRXDocumentService documentService,
		IDefinitionProvider definitionProvider,
		ICompletionProvider completionProvider,
		IHoverProvider hoverProvider)
	{
		ArgumentNullException.ThrowIfNull(schemaService);
		ArgumentNullException.ThrowIfNull(lineService);
		ArgumentNullException.ThrowIfNull(documentService);
		ArgumentNullException.ThrowIfNull(definitionProvider);
		ArgumentNullException.ThrowIfNull(completionProvider);
		ArgumentNullException.ThrowIfNull(hoverProvider);

		SchemaService = schemaService;
		LineService = lineService;
		DocumentService = documentService;
		DefinitionProvider = definitionProvider;
		CompletionProvider = completionProvider;
		HoverProvider = hoverProvider;
	}

	/// <summary>
	/// Gets the GameFlow schema service.
	/// </summary>
	public ITRXGameFlowSchemaService SchemaService { get; }

	/// <summary>
	/// Gets the TRX line service.
	/// </summary>
	public ITRXLineService LineService { get; }

	/// <summary>
	/// Gets the TRX document service.
	/// </summary>
	public ITRXDocumentService DocumentService { get; }

	/// <summary>
	/// Gets the definition provider.
	/// </summary>
	public IDefinitionProvider DefinitionProvider { get; }

	/// <summary>
	/// Gets the completion provider.
	/// </summary>
	public ICompletionProvider CompletionProvider { get; }

	/// <summary>
	/// Gets the hover provider.
	/// </summary>
	public IHoverProvider HoverProvider { get; }

	/// <summary>
	/// Creates a diagnostics provider for a single editor instance that targets the given engine version.
	/// </summary>
	/// <param name="engineVersion">The engine version whose removed-keyword rules apply.</param>
	/// <returns>A diagnostics provider bound to the engine version.</returns>
	public TrxDiagnosticsProvider CreateDiagnosticsProvider(Version engineVersion)
		=> new(LineService, engineVersion);

	/// <summary>
	/// Creates a completion session coordinator for a single editor instance.
	/// Each editor owns its own coordinator created through this composition root; the
	/// coordinator's analysis and filtering helpers are constructed here as well.
	/// </summary>
	/// <returns>A completion session coordinator bound to this service set.</returns>
	public TRXCompletionSessionCoordinator CreateCompletionCoordinator()
		=> new(CompletionProvider, new TrxTextAnalyzer(), new CompletionManager(LineService));
}
