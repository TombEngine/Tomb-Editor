using Nickelony.CodeKit.Editor.Brackets;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Folding;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.TRX.Folding;

/// <summary>
/// Folds the objects and arrays of a TRX (JSON5) document: a <c>{</c> or <c>[</c> that closes on a later line folds up to the line
/// before a closing bracket that starts its line.
/// </summary>
/// <remarks>
/// Brackets inside strings (double or single quoted) and comments (<c>//</c> and <c>/* */</c>) are ignored, and an unmatched bracket
/// folds nothing, so a document that is being typed keeps the folds of its finished parts.
/// </remarks>
public sealed class TrxFoldingRangeProvider : IFoldingRangeProvider
{
	private static readonly StructuralFoldingOptions s_options = new()
	{
		FoldByIndentation = false,
		BracketPairs = [BracketPair.Braces, BracketPair.SquareBrackets],
		Comments = new CommentSyntax("//", new BlockCommentSyntax("/*", "*/"), StringLiteralStyles.DoubleQuoted | StringLiteralStyles.SingleQuoted)
	};

	private readonly StructuralFoldingRangeProvider _provider = new(s_options);

	/// <inheritdoc/>
	public Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
		=> _provider.GetFoldingRangesAsync(request, cancellationToken);
}
