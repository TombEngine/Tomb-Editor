using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Types;

namespace TombLib.Scripting.IrisScript.ContentNodes;

/// <summary>
/// Provides the document symbols (outline entries) for an IrisScript document.
/// </summary>
public sealed class IrisScriptNodesProvider : IDocumentSymbolProvider
{
	private readonly IrisScriptContentNodeService _nodeService;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptNodesProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service used to analyze document lines.</param>
	public IrisScriptNodesProvider(IIrisScriptLineService lineService)
	{
		_nodeService = new IrisScriptContentNodeService(lineService);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult<IReadOnlyList<DocumentSymbol>?>(GetDocumentSymbols(request));
	}

	/// <summary>
	/// Gets the document symbols for the request synchronously; the outline is computed from the request text alone.
	/// </summary>
	public IReadOnlyList<DocumentSymbol> GetDocumentSymbols(DocumentSymbolRequest request)
	{
		IReadOnlyList<IrisScriptContentNodeGroup> groups = _nodeService.GetNodeGroups(request.DocumentText, string.Empty);

		// Group roots are modules and entries are variables, matching the outline vocabulary the editors display.
		var groupProjection = new DocumentSymbolOutlineHooks<IrisScriptContentNodeGroup> { NameSelector = static group => group.Header, KindSelector = static _ => DocumentSymbolKind.Module };
		var itemProjection = new DocumentSymbolOutlineHooks<IrisScriptContentNode>
		{
			NameSelector = static node => node.Text,
			KindSelector = static _ => DocumentSymbolKind.Variable,
			DataSelector = static node => new IrisScriptObjectDiscriminator(node.ObjectType)
		};

		return DocumentSymbolOutlineBuilder.Build(groups, groupProjection, static group => group.Nodes, itemProjection);
	}
}
