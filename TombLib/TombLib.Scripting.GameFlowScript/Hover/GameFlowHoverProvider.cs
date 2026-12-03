using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Identifiers;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Types;

namespace TombLib.Scripting.GameFlowScript.Hover;

/// <summary>
/// Resolves hover information for GameFlow definitions.
/// </summary>
public sealed class GameFlowHoverProvider : IHoverProvider
{
	/// <inheritdoc/>
	public Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetHoverInfo(request));
	}

	/// <summary>
	/// Gets the hover information for the given request.
	/// </summary>
	/// <param name="request">The hover request.</param>
	/// <returns>The hover information, or <c>null</c> when the hovered word is not a known definition.</returns>
	public HoverInformation? GetHoverInfo(HoverRequest request)
	{
		string? hoveredWord = GetWordFromOffset(request.DocumentText, request.HoveredOffset);

		if (string.IsNullOrWhiteSpace(hoveredWord))
			return null;

		if (Contains(GameFlowDefinitionCatalog.Sections, hoveredWord))
			return CreateHoverInfo($"GameFlow section \"{hoveredWord}\".", hoveredWord, GameFlowObjectType.Section);

		if (Contains(GameFlowDefinitionCatalog.SpecialProperties, hoveredWord))
			return CreateHoverInfo($"GameFlow special property \"{hoveredWord}\".", hoveredWord, GameFlowObjectType.SpecialProperty);

		if (Contains(GameFlowDefinitionCatalog.Properties, hoveredWord))
			return CreateHoverInfo($"GameFlow property \"{hoveredWord}\".", hoveredWord, GameFlowObjectType.Property);

		if (Contains(GameFlowDefinitionCatalog.Constants, hoveredWord))
			return CreateHoverInfo($"GameFlow constant \"{hoveredWord}\".", hoveredWord, GameFlowObjectType.Constant);

		return null;
	}

	private static HoverInformation CreateHoverInfo(string content, string symbolName, GameFlowObjectType objectType)
		=> new(content)
		{
			SymbolName = symbolName,
			DefinitionDiscriminator = new GameFlowObjectDiscriminator(objectType)
		};

	private static bool Contains(IReadOnlyList<string> values, string value)
	{
		for (int index = 0; index < values.Count; index++)
		{
			if (string.Equals(values[index], value, StringComparison.OrdinalIgnoreCase))
				return true;
		}

		return false;
	}

	// The word is the default identifier token (letters, digits, underscores); the GameFlow
	// definition catalogs only contain identifier-like symbols. Probes on whitespace or
	// punctuation resolve to the adjacent identifier or no word, instead of forming a
	// punctuation-only run.
	private static string? GetWordFromOffset(string documentText, int offset)
	{
		if (offset < 0 || offset > documentText.Length)
			return null;

		var snapshot = new StringTextSnapshot(documentText);
		TextRange? range = IdentifierOperations.FindTokenRange(snapshot, offset, IdentifierCharacterPolicy.Default);

		if (range is null)
			return null;

			return range.Value.GetTextFrom(snapshot).Trim();
	}
}
