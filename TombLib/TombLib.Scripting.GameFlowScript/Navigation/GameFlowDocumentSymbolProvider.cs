using Nickelony.CodeKit.Editor.Comments;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Resources;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.GameFlowScript.Navigation;

/// <summary>
/// Lists the blocks of a GameFlow script (plan phase 6, document symbols): each block section from its header to its <c>END:</c>, a level named by its text.
/// </summary>
/// <remarks>
/// A level is a <see cref="DocumentSymbolKind.Module"/> and any other block a <see cref="DocumentSymbolKind.Section"/>, so the editor pins the header of the
/// block that holds the first visible line and the breadcrumbs name it, and the Outline pane lists them. A block with no <c>END:</c> runs to the end of the
/// document, so a script that is being typed still shows its open block. The folding provider and this one read the same blocks.
/// </remarks>
public sealed class GameFlowDocumentSymbolProvider : IDocumentSymbolProvider
{
	private static readonly Regex s_levelProperty = new(GameFlowPatterns.LevelProperty, RegexOptions.IgnoreCase);
	private static readonly CommentSyntax s_comments = new("//", null, StringLiteralStyles.DoubleQuoted | StringLiteralStyles.TripleDoubleQuoted);

	private readonly IGameFlowScriptLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowDocumentSymbolProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service that recognizes section headers.</param>
	public GameFlowDocumentSymbolProvider(IGameFlowScriptLineService lineService)
		=> _lineService = lineService;

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		var snapshot = new StringTextSnapshot(request.DocumentText);
		var symbols = new List<DocumentSymbol>();
		Block? block = null;

		foreach (ITextLine line in snapshot.Lines)
		{
			cancellationToken.ThrowIfCancellationRequested();

			string lineText = snapshot.GetText(line.Offset, line.Length);

			if (_lineService.GetSectionHeaderText(lineText) is not { } header)
				continue;

			if (header.Equals(GameFlowSections.End, StringComparison.OrdinalIgnoreCase))
			{
				if (block is { } closing)
					symbols.Add(closing.ToSymbol(line.Offset + line.Length));

				block = null;
			}
			else if (GameFlowSections.IsBlockSection(header))
			{
				// A block that was open when another one starts has no END: it ends before the new header.
				if (block is { } unclosed)
					symbols.Add(unclosed.ToSymbol(line.Offset));

				block = new Block(NameOf(header, lineText), header.Equals(GameFlowSections.Level, StringComparison.OrdinalIgnoreCase), line.Offset, line.Length);
			}
		}

		if (block is { } last)
			symbols.Add(last.ToSymbol(request.DocumentText.Length));

		return Task.FromResult<IReadOnlyList<DocumentSymbol>>(DocumentSymbolFilter.FilterByName(symbols, request.FilterText));
	}

	private static string NameOf(string header, string lineText)
	{
		if (!header.Equals(GameFlowSections.Level, StringComparison.OrdinalIgnoreCase))
			return header;

		string name = s_levelProperty.Replace(CommentOperations.RemoveComments(lineText, s_comments), string.Empty).Trim();

		return name.Length == 0 ? header : name;
	}

	private readonly record struct Block(string Name, bool IsLevel, int HeaderOffset, int HeaderLength)
	{
		public DocumentSymbol ToSymbol(int endOffset)
			=> new(Name, IsLevel ? DocumentSymbolKind.Module : DocumentSymbolKind.Section, TextRange.FromBounds(HeaderOffset, Math.Max(endOffset, HeaderOffset + HeaderLength)), new TextRange(HeaderOffset, HeaderLength));
	}
}
