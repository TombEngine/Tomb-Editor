#nullable enable

using DarkUI.Controls;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.AsyncCoordination.Requests;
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
		string documentId,
		string content,
		string filter,
		Func<IDocumentSymbolProvider, bool> canApplyRefresh,
		Action<IReadOnlyList<DarkTreeNode>> applyNodes)
	{
		ArgumentNullException.ThrowIfNull(nodesProvider);
		ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
		ArgumentNullException.ThrowIfNull(canApplyRefresh);
		ArgumentNullException.ThrowIfNull(applyNodes);

		_ = RefreshAsync(nodesProvider, documentId, content ?? string.Empty, filter ?? string.Empty, canApplyRefresh, applyNodes);
	}

	private async Task RefreshAsync(
		IDocumentSymbolProvider nodesProvider,
		string documentId,
		string content,
		string filter,
		Func<IDocumentSymbolProvider, bool> canApplyRefresh,
		Action<IReadOnlyList<DarkTreeNode>> applyNodes)
	{
		try
		{
			await _latestRequestCoordinator.RunAsync(
				(nodesProvider, documentId, content, filter),
				static (state, token) => Task.Run(async () =>
				{
					IReadOnlyList<DocumentSymbol> symbols = await state.nodesProvider
						.GetDocumentSymbolsAsync(new DocumentSymbolRequest(state.documentId, state.content, state.filter), token)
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
