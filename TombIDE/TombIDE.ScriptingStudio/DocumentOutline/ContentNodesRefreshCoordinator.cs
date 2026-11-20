#nullable enable

using DarkUI.Controls;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.AsyncCoordination.Requests;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.DocumentOutline;

internal sealed class ContentNodesRefreshCoordinator
{
	private readonly LatestRequestGate _latestRequestCoordinator = new();

	public void InvalidatePendingRequests()
		=> _latestRequestCoordinator.Invalidate();

	public void RequestRefresh(
		IDocumentSymbolProvider nodesProvider,
		DocumentUri documentUri,
		string content,
		string filter,
		Func<IDocumentSymbolProvider, bool> canApplyRefresh,
		Action<IReadOnlyList<DarkTreeNode>> applyNodes)
	{
		ArgumentNullException.ThrowIfNull(nodesProvider);
		ArgumentNullException.ThrowIfNull(documentUri);
		ArgumentNullException.ThrowIfNull(canApplyRefresh);
		ArgumentNullException.ThrowIfNull(applyNodes);

		_ = RefreshAsync(nodesProvider, documentUri, content ?? string.Empty, filter ?? string.Empty, canApplyRefresh, applyNodes);
	}

	private async Task RefreshAsync(
		IDocumentSymbolProvider nodesProvider,
		DocumentUri documentUri,
		string content,
		string filter,
		Func<IDocumentSymbolProvider, bool> canApplyRefresh,
		Action<IReadOnlyList<DarkTreeNode>> applyNodes)
	{
		try
		{
			await _latestRequestCoordinator.RunAsync(
				(nodesProvider, documentUri, content, filter),
				static (state, token) => Task.Run(async () =>
				{
					IReadOnlyList<DocumentSymbol> symbols = await state.nodesProvider
						.GetDocumentSymbolsAsync(new DocumentSymbolRequest(state.documentUri, state.content, state.filter), token)
						.ConfigureAwait(false);

					return DocumentSymbolTreeNodeConverter.ToTreeNodes(symbols);
				}, token),
				(state, _) => canApplyRefresh(state.nodesProvider),
				applyNodes);
		}
		catch
		{
			// Node generation is best-effort; a failed or superseded refresh is simply skipped.
		}
	}
}
