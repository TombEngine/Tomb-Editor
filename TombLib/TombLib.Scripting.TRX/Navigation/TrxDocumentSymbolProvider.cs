using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.Navigation;

/// <summary>
/// Lists the level objects of the <c>levels</c> array of a TRX game flow file (plan phase 6, document symbols): each object is a symbol with its whole range, so the
/// editor pins the header of the level that holds the first visible line, the breadcrumbs name it and the Outline pane lists it.
/// </summary>
/// <remarks>
/// <para>
/// A level is named by its <c>"title"</c> property when it has one, else by the comment above it (<c>// Level 2: Caves</c>), else by its <c>"path"</c> file name, else by its
/// position. A file in which the array cannot be found unambiguously (it is being typed, or it is no game flow file) has no symbols.
/// </para>
/// </remarks>
public sealed class TrxDocumentSymbolProvider : IDocumentSymbolProvider
{
	private static readonly Regex s_levelComment = new(@"^\s*//\s*(?:Level\s+)?\d+\s*[:.]\s*(?<name>.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		string text = request.DocumentText;

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out _))
			return Task.FromResult<IReadOnlyList<DocumentSymbol>>([]);

		var symbols = new List<DocumentSymbol>(info.Elements.Count);

		for (int i = 0; i < info.Elements.Count; i++)
		{
			TrxLevelElement element = info.Elements[i];
			(string name, TextRange selection) = NameOf(text, element, i);

			// The range starts at the line that names the level (a comment above the object), so the pinned header is that line while the caret is in the object.
			int start = Math.Min(selection.Offset, element.Start);

			symbols.Add(new DocumentSymbol(name, DocumentSymbolKind.Module, TextRange.FromBounds(start, element.End), selection));
		}

		return Task.FromResult(DocumentSymbolFilter.FilterByName(symbols, request.FilterText));
	}

	// The name and the place of the text that names the level: the value of its title, the comment above it, the value of its path, or the brace.
	private static (string Name, TextRange Selection) NameOf(string text, TrxLevelElement element, int index)
	{
		string objectText = text[element.Start..element.End];
		List<TrxToken> tokens = TrxTokenizer.Tokenize(objectText);
		TextRange? path = null;
		string pathValue = string.Empty;
		int depth = 0;

		for (int i = 0; i < tokens.Count; i++)
		{
			TrxToken token = tokens[i];

			if (token.Kind == TrxTokenKind.Punctuation)
			{
				char c = objectText[token.Start];

				if (c is '{' or '[')
					depth++;
				else if (c is '}' or ']')
					depth--;

				continue;
			}

			if (token.IsComment || depth != 1 || i + 2 >= tokens.Count || objectText[tokens[i + 1].Start] != ':' || tokens[i + 2].Kind != TrxTokenKind.String)
				continue;

			string key = TrxLevelsLocator.Unquote(objectText.Substring(token.Start, token.Length));
			TrxToken valueToken = tokens[i + 2];
			string value = TrxLevelsLocator.Unquote(objectText.Substring(valueToken.Start, valueToken.Length));
			var valueRange = new TextRange(element.Start + valueToken.Start, valueToken.Length);

			if (key == "title" && value.Length > 0)
				return (value, valueRange);

			if (key == "path")
			{
				path = valueRange;
				pathValue = value;
			}
		}

		if (CommentAbove(text, element.Start) is { } comment)
			return comment;

		return path is { } range
			? (Path.GetFileNameWithoutExtension(pathValue), range)
			: ("Level " + (index + 1).ToString(CultureInfo.InvariantCulture), new TextRange(element.Start, 1));
	}

	private static (string Name, TextRange Selection)? CommentAbove(string text, int elementStart)
	{
		int lineStart = elementStart;

		while (lineStart > 0 && text[lineStart - 1] is not ('\r' or '\n'))
			lineStart--;

		if (lineStart == 0)
			return null;

		int previousEnd = lineStart - 1;

		// Past the line break (CRLF or LF) to the end of the line above.
		if (text[previousEnd] == '\n' && previousEnd > 0 && text[previousEnd - 1] == '\r')
			previousEnd--;

		int start = previousEnd;

		while (start > 0 && text[start - 1] is not ('\r' or '\n'))
			start--;

		return s_levelComment.Match(text[start..previousEnd]) is { Success: true } match
			? (match.Groups["name"].Value, new TextRange(start, previousEnd - start))
			: null;
	}
}
