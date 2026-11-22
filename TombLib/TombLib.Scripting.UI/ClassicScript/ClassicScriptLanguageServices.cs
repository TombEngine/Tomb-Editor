using TombLib.Scripting.ClassicScript.Completion;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Services;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using TombLib.Scripting.UI.ClassicScript.Completion;

namespace TombLib.Scripting.UI.ClassicScript;

/// <summary>
/// Aggregates the services used by the ClassicScript editor.
/// </summary>
public sealed class ClassicScriptLanguageServices
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptLanguageServices"/> class.
	/// </summary>
	/// <param name="definitionProvider">The definition provider.</param>
	/// <param name="hoverProvider">The hover provider.</param>
	/// <param name="signatureHelpProvider">The signature help provider.</param>
	/// <param name="diagnosticsProvider">The diagnostics provider.</param>
	/// <param name="lineService">The ClassicScript line service.</param>
	/// <param name="commandService">The ClassicScript command service.</param>
	/// <param name="indexService">The ClassicScript index service.</param>
	public ClassicScriptLanguageServices(
		IDefinitionProvider definitionProvider,
		IHoverProvider hoverProvider,
		ISignatureHelpProvider signatureHelpProvider,
		ClassicScriptDiagnosticsProvider diagnosticsProvider,
		IClassicScriptLineService lineService,
		IClassicScriptCommandService commandService,
		IClassicScriptIndexService indexService)
	{
		DefinitionProvider = definitionProvider;
		HoverProvider = hoverProvider;
		SignatureHelpProvider = signatureHelpProvider;
		DiagnosticsProvider = diagnosticsProvider;
		LineService = lineService;
		CommandService = commandService;
		IndexService = indexService;
	}

	/// <summary>
	/// Gets the definition provider.
	/// </summary>
	public IDefinitionProvider DefinitionProvider { get; }

	/// <summary>
	/// Gets the hover provider.
	/// </summary>
	public IHoverProvider HoverProvider { get; }

	/// <summary>
	/// Gets the signature help provider.
	/// </summary>
	public ISignatureHelpProvider SignatureHelpProvider { get; }

	/// <summary>
	/// Gets the diagnostics provider.
	/// </summary>
	public ClassicScriptDiagnosticsProvider DiagnosticsProvider { get; }

	/// <summary>
	/// Gets the ClassicScript line service.
	/// </summary>
	public IClassicScriptLineService LineService { get; }

	/// <summary>
	/// Gets the ClassicScript command service.
	/// </summary>
	public IClassicScriptCommandService CommandService { get; }

	/// <summary>
	/// Gets the ClassicScript index service.
	/// </summary>
	public IClassicScriptIndexService IndexService { get; }

	/// <summary>
	/// Creates a completion session coordinator for a single editor instance.
	/// The coordinator tracks per-request completion ordering (it is shared across editors
	/// only at the service level, never as a single instance), so each editor owns its own
	/// coordinator created through this composition root.
	/// </summary>
	/// <returns>A completion session coordinator bound to this service set.</returns>
	public ClassicScriptCompletionSessionCoordinator CreateCompletionCoordinator()
		=> new(LineService, CommandService, new ClassicScriptMnemonicCatalogService());
}
