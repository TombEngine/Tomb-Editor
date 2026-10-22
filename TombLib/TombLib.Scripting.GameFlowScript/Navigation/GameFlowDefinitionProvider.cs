using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.GameFlowScript.Types;

namespace TombLib.Scripting.GameFlowScript.Navigation;

/// <summary>
/// Resolves definition locations for GameFlow objects.
/// </summary>
public sealed class GameFlowDefinitionProvider : IDefinitionProvider
{
	private readonly IGameFlowScriptDocumentService _documentService;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowDefinitionProvider"/> class.
	/// </summary>
	/// <param name="documentService">The document service used to locate objects.</param>
	public GameFlowDefinitionProvider(IGameFlowScriptDocumentService documentService)
	{
		ArgumentNullException.ThrowIfNull(documentService);
		_documentService = documentService;
	}

	/// <inheritdoc/>
	public Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetDefinition(request));
	}

	/// <summary>
	/// Gets the definition location for the given request.
	/// </summary>
	/// <param name="request">The definition request.</param>
	/// <returns>The definition location, or <c>null</c> when the object cannot be located.</returns>
	public DefinitionLocation? GetDefinition(DefinitionRequest request)
	{
		if (request.Discriminator is not GameFlowObjectDiscriminator discriminator || string.IsNullOrWhiteSpace(request.SymbolName))
			return null;

		var source = new StringTextSnapshot(request.DocumentText);
		int? lineNumber = _documentService.FindDocumentLineOfObject(source, request.SymbolName, discriminator.ObjectType);

		if (lineNumber is null)
			return null;

		// The finder reports a one-based line; the location record uses zero-based positions.
		var lineStart = new TextPosition(lineNumber.Value - 1, 0);

		return new DefinitionLocation(new TextPositionRange(lineStart, lineStart));
	}
}
