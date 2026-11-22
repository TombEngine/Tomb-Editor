using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Folds the sections, the runs of comment lines, the runs of <c>#INCLUDE</c> lines and the commands that <c>&gt;</c> continues, as the
/// language service finds them.
/// </summary>
internal sealed class ClassicScriptFoldingProvider : IFoldingRangeProvider
{
	private readonly ClassicScriptProjectContext _context;

	public ClassicScriptFoldingProvider(ClassicScriptProjectContext context)
		=> _context = context;

	/// <inheritdoc/>
	public Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(GetFoldingRanges(request.DocumentUri, request.DocumentText));
	}

	/// <summary>
	/// Gets the folding ranges of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The ranges, or <see langword="null"/> when the document is not a file of the project.</returns>
	public IReadOnlyList<FoldingRange>? GetFoldingRanges(DocumentUri documentUri, string text)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return null;

		IReadOnlyList<ClassicScriptFoldingRange> ranges = _context.Service.GetFoldingRanges(parsed.Document);
		var result = new List<FoldingRange>(ranges.Count);

		foreach (ClassicScriptFoldingRange range in ranges)
		{
			if (range.StartLine >= 0 && range.EndLine > range.StartLine)
				result.Add(new FoldingRange(range.StartLine, range.EndLine) { Kind = ToKind(range.Kind) });
		}

		return result;
	}

	// TODO(phase 2 follow-ups, "folding kinds", T48): the language service splits Region into Section and Continuation; then Section maps to
	// FoldingRangeKind.CreateCustom("Section"), Continuation to FoldingRangeKind.None, Comment to Comment and Imports to Imports.
	// This switch is the only place that knows the enum.
	private static FoldingRangeKind ToKind(ClassicScriptFoldingKind kind) => kind switch
	{
		ClassicScriptFoldingKind.Comment => FoldingRangeKind.Comment,
		ClassicScriptFoldingKind.Imports => FoldingRangeKind.Imports,
		_ => FoldingRangeKind.Region
	};
}
