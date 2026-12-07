using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.TRX.Resources;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.ContentNodes;

/// <summary>
/// Provides the document symbols (outline entries) for level names found in TRX documents.
/// </summary>
public sealed class TRXNodesProvider : IDocumentSymbolProvider
{
	private static readonly Regex s_levelCommentRegex = new(TrxPatterns.LevelCommentName, RegexOptions.IgnoreCase);

	private readonly ITRXLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="TRXNodesProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service used to strip comments from lines.</param>
	public TRXNodesProvider(ITRXLineService lineService)
	{
		ArgumentNullException.ThrowIfNull(lineService);
		_lineService = lineService;
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult<IReadOnlyList<DocumentSymbol>?>(GetDocumentSymbols(request));
	}

	/// <summary>
	/// Gets the level-name symbols for the supplied request.
	/// </summary>
	/// <param name="request">The document-symbol request.</param>
	/// <returns>The level-name symbols.</returns>
	public IReadOnlyList<DocumentSymbol> GetDocumentSymbols(DocumentSymbolRequest request)
	{
		var nodes = new List<string>();
		var source = new StringTextSnapshot(request.DocumentText);

		foreach (ITextLine line in source.Lines)
		{
			string lineText = source.GetText(line.Offset, line.Length);
			string? levelNode = GetLevelNode(lineText, string.Empty);

			if (levelNode is not null)
				nodes.Add(levelNode);
		}

		return DocumentSymbolOutlineBuilder.Build(
			nodes,
			new DocumentSymbolOutlineHooks<string> { NameSelector = static node => node, KindSelector = static _ => DocumentSymbolKind.Variable });
	}

	private string? GetLevelNode(string lineText, string filter)
	{
		if (TRXLevelNameParser.LevelPropertyRegex.IsMatch(lineText))
		{
			string strippedLineText = _lineService.RemoveComments(lineText);
			string levelName = TRXLevelNameParser.ExtractTitleName(strippedLineText);

			if (!string.IsNullOrWhiteSpace(levelName) && levelName.Contains(filter, StringComparison.OrdinalIgnoreCase))
				return levelName;
		}

		// The fallback runs against the raw line text so that a level-name comment is still
		// discoverable when the line also matches the title property (malformed mixed input).
		Match regexMatch = s_levelCommentRegex.Match(lineText);

		if (regexMatch.Success)
		{
			string levelName = regexMatch.Groups[3].Value.Trim();

			if (!string.IsNullOrWhiteSpace(levelName) && levelName.Contains(filter, StringComparison.OrdinalIgnoreCase))
				return levelName;
		}

		return null;
	}
}
