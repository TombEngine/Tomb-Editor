using Nickelony.CodeKit.LanguageFeatures.Completion;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Scripting.GameFlowScript.Completion;

/// <summary>
/// Builds completion items from the GameFlow definition catalog.
/// </summary>
public sealed class GameFlowCompletionProvider : ICompletionProvider
{
	/// <inheritdoc/>
	public Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetCompletionItems(request));
	}

	/// <summary>
	/// Gets the completion items for the given request.
	/// </summary>
	/// <param name="request">The completion request.</param>
	/// <returns>The full set of contextually valid completion items.</returns>
	public IReadOnlyList<CompletionItem> GetCompletionItems(CompletionRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		var items = new List<CompletionItem>();
		var seenInsertionTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		AddItems(items, seenInsertionTexts, GameFlowDefinitionCatalog.Sections, ": ");
		AddItems(items, seenInsertionTexts, GameFlowDefinitionCatalog.SpecialProperties, ": ");
		AddItems(items, seenInsertionTexts, GameFlowDefinitionCatalog.Properties, ": ");
		AddItems(items, seenInsertionTexts, GameFlowDefinitionCatalog.Constants, string.Empty);

		// The provider returns the full contextually-valid candidate set; the session
		// coordinator owns word filtering so candidates are not filtered twice.
		return items;
	}

	private static void AddItems(List<CompletionItem> items, HashSet<string> seenInsertionTexts, IReadOnlyList<string> values, string suffix)
	{
		foreach (string value in values)
		{
			string insertionText = value + suffix;

			// A name that belongs to more than one category keeps its first insertion text, so the
			// intended category (sections, special properties, properties, then constants) wins.
			if (seenInsertionTexts.Add(insertionText))
				items.Add(new CompletionItem(value) { InsertText = insertionText });
		}
	}
}
