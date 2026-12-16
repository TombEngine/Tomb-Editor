using IrisScript.LanguageService;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// Folds the sections, the runs of comment lines, the runs of <c>#INCLUDE</c> lines and the commands that <c>&gt;</c> continues, as the
/// language service finds them.
/// </summary>
internal sealed class IrisScriptFoldingProvider : IFoldingRangeProvider
{
	private static readonly FoldingRangeKind s_sectionKind = FoldingRangeKind.CreateCustom("Section");

	private readonly IrisScriptProjectContext _context;

	public IrisScriptFoldingProvider(IrisScriptProjectContext context)
		=> _context = context;

	/// <inheritdoc/>
	public Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// The context reads the files of the project and parses them: on the pool, not on the UI thread that asks.
		return Task.Run(() => GetFoldingRanges(request.DocumentUri, request.DocumentText, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Gets the folding ranges of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="cancellationToken">A token that ends the work between its steps (a request that a newer one replaced).</param>
	/// <returns>The ranges, or <see langword="null"/> when the document is not a file of the project.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public IReadOnlyList<FoldingRange>? GetFoldingRanges(DocumentUri documentUri, string text, CancellationToken cancellationToken = default)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return null;

		cancellationToken.ThrowIfCancellationRequested();

		IReadOnlyList<IrisScriptFoldingRange> ranges = _context.Service.GetFoldingRanges(parsed.Document);
		var result = new List<FoldingRange>(ranges.Count);

		foreach (IrisScriptFoldingRange range in ranges)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (range.StartLine >= 0 && range.EndLine > range.StartLine)
				result.Add(new FoldingRange(range.StartLine, range.EndLine) { Kind = ToKind(range.Kind) });
		}

		return result;
	}

	// This switch is the only place that knows the enum.
	private static FoldingRangeKind ToKind(IrisScriptFoldingKind kind) => kind switch
	{
		IrisScriptFoldingKind.Section => s_sectionKind,
		IrisScriptFoldingKind.Continuation => FoldingRangeKind.None,
		IrisScriptFoldingKind.Comment => FoldingRangeKind.Comment,
		IrisScriptFoldingKind.Imports => FoldingRangeKind.Imports,
		_ => FoldingRangeKind.None
	};
}
