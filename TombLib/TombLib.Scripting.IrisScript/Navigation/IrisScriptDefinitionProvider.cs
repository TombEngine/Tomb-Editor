using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Features;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Types;

namespace TombLib.Scripting.IrisScript.Navigation;

/// <summary>
/// Resolves definition locations for IrisScript objects.
/// </summary>
/// <remarks>
/// A request with a discriminator (an object of the Outline) is looked up by name in its document. A request with an offset (F12 and Ctrl+click on the item
/// at the caret) is looked up in the files of the project: an <c>#INCLUDE</c>, a <c>#DEFINE</c>, a level, a plugin. An item that the language itself defines
/// (a command, a constant, a section header, a directive) has no place in a file, so the request finds nothing and the application shows its Script Catalog entry: the hover of
/// the same offset names the entry (<c>HoverInformation.SymbolName</c>, a header with its brackets), so hover, F12 and Ctrl+click always agree on what an item is.
/// </remarks>
public sealed class IrisScriptDefinitionProvider : IDefinitionProvider
{
	private readonly IIrisScriptCommandService _commandService;
	private readonly IrisScriptSourceDefinitions? _sources;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptDefinitionProvider"/> class.
	/// </summary>
	/// <param name="commandService">The command service used to locate objects.</param>
	public IrisScriptDefinitionProvider(IIrisScriptCommandService commandService)
		=> _commandService = commandService;

	internal IrisScriptDefinitionProvider(IIrisScriptCommandService commandService, IrisScriptProjectContext context)
	{
		_commandService = commandService;
		_sources = new IrisScriptSourceDefinitions(context);
	}

	/// <inheritdoc/>
	public Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// The files of the project are read to find a place in them: on the pool, not on the thread that asks.
		if (_sources is not null && request.Discriminator is null && request.SymbolOffset is not null)
			return Task.Run(() => GetDefinition(request), cancellationToken);

		return Task.FromResult(GetDefinition(request));
	}

	/// <summary>
	/// Gets the definition location for the given request.
	/// </summary>
	/// <param name="request">The definition request.</param>
	/// <returns>The definition location, or <c>null</c> when the object cannot be located.</returns>
	public DefinitionLocation? GetDefinition(DefinitionRequest request)
	{
		if (_sources is { } sources && request.Discriminator is null && request.SymbolOffset is { } offset)
			return sources.Find(request.DocumentUri, request.DocumentText, offset);

		if (request.Discriminator is not IrisScriptObjectDiscriminator discriminator || string.IsNullOrWhiteSpace(request.SymbolName))
			return null;

		var source = new StringTextSnapshot(request.DocumentText);
		int? lineNumber = _commandService.FindDocumentLineOfObject(source, request.SymbolName, discriminator.ObjectType);

		if (lineNumber is null)
			return null;

		// The finder reports a one-based line; the location record uses zero-based positions.
		var lineStart = new TextPosition(lineNumber.Value - 1, 0);

		return new DefinitionLocation(new TextPositionRange(lineStart, lineStart));
	}
}
