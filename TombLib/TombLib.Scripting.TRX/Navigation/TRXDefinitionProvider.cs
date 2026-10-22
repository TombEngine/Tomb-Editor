using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.Navigation;

/// <summary>
/// Resolves definition locations for TRX level names.
/// </summary>
public sealed class TRXDefinitionProvider : IDefinitionProvider
{
	private readonly ITRXDocumentService _documentService;

	/// <summary>
	/// Initializes a new instance of the <see cref="TRXDefinitionProvider"/> class.
	/// </summary>
	/// <param name="documentService">The document service used to locate level definitions.</param>
	public TRXDefinitionProvider(ITRXDocumentService documentService)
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

	/// <inheritdoc/>
	public DefinitionLocation? GetDefinition(DefinitionRequest request)
	{
		if (string.IsNullOrWhiteSpace(request.SymbolName))
			return null;

		var source = new StringTextSnapshot(request.DocumentText);
		int? lineNumber = _documentService.FindDocumentLineOfLevel(source, request.SymbolName);

		if (lineNumber is null)
			return null;

		// The finder reports a one-based line; the location record uses zero-based positions.
		var lineStart = new TextPosition(lineNumber.Value - 1, 0);

		return new DefinitionLocation(new TextPositionRange(lineStart, lineStart));
	}
}
