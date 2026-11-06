using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Types;

namespace TombLib.Scripting.ClassicScript.ContentNodes;

/// <summary>
/// Provides the document symbols (outline entries) for a ClassicScript document.
/// </summary>
public sealed class ClassicScriptNodesProvider : IDocumentSymbolProvider
{
	private readonly ClassicScriptContentNodeService _nodeService;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptNodesProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service used to analyze document lines.</param>
	public ClassicScriptNodesProvider(IClassicScriptLineService lineService)
	{
		_nodeService = new ClassicScriptContentNodeService(lineService);
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetDocumentSymbols(request));
	}

	/// <summary>
	/// Gets the document symbols for the request synchronously; the outline is computed from the request text alone.
	/// </summary>
	public IReadOnlyList<DocumentSymbol> GetDocumentSymbols(DocumentSymbolRequest request)
	{
		IReadOnlyList<ClassicScriptContentNodeGroup> groups = _nodeService.GetNodeGroups(request.DocumentText, request.FilterText);

		// Group roots are modules and entries are variables, matching the outline vocabulary the editors display.
		var groupProjection = new DocumentSymbolOutlineHooks<ClassicScriptContentNodeGroup> { NameSelector = static group => group.Header, KindSelector = static _ => DocumentSymbolKind.Module };
		var itemProjection = new DocumentSymbolOutlineHooks<ClassicScriptContentNode>
		{
			NameSelector = static node => node.Text,
			KindSelector = static _ => DocumentSymbolKind.Variable,
			DataSelector = static node => new ClassicScriptObjectDiscriminator(node.ObjectType)
		};

		return DocumentSymbolOutlineBuilder.Build(groups, groupProjection, static group => group.Nodes, itemProjection);
	}
}
