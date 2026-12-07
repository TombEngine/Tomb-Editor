using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.GameFlowScript.Types;

namespace TombLib.Scripting.GameFlowScript.ContentNodes;

/// <summary>
/// Provides the document symbols (outline entries) for a GameFlow script document.
/// </summary>
public sealed class GameFlowNodesProvider : IDocumentSymbolProvider
{
	private readonly GameFlowContentNodeService _nodeService;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowNodesProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service used to analyze document lines.</param>
	public GameFlowNodesProvider(IGameFlowScriptLineService lineService)
	{
		ArgumentNullException.ThrowIfNull(lineService);
		_nodeService = new(lineService);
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
		IReadOnlyList<GameFlowContentNodeGroup> groups = _nodeService.GetNodeGroups(request.DocumentText, string.Empty);

		// Group roots are modules and entries are variables, matching the outline vocabulary the editors display.
		var groupProjection = new DocumentSymbolOutlineHooks<GameFlowContentNodeGroup> { NameSelector = static group => group.Header, KindSelector = static _ => DocumentSymbolKind.Module };
		var itemProjection = new DocumentSymbolOutlineHooks<GameFlowContentNode>
		{
			NameSelector = static node => node.Text,
			KindSelector = static _ => DocumentSymbolKind.Variable,
			DataSelector = static node => new GameFlowObjectDiscriminator(node.ObjectType)
		};

		return DocumentSymbolOutlineBuilder.Build(groups, groupProjection, static group => group.Nodes, itemProjection);
	}
}
