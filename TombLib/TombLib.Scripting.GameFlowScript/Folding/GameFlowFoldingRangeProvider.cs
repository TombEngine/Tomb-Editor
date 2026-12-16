using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.GameFlowScript.Folding;

/// <summary>
/// Folds the sections of a GameFlow script: a block section (<c>OPTIONS:</c>, <c>TITLE:</c>, <c>LEVEL:</c> and the others) folds from its header
/// down to the line before its <c>END:</c>, which stays visible.
/// </summary>
/// <remarks>
/// A section without an <c>END:</c> folds nothing, so a script that is being typed keeps the folds of its finished sections.
/// </remarks>
public sealed class GameFlowFoldingRangeProvider : IFoldingRangeProvider
{
	private readonly IGameFlowScriptLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowFoldingRangeProvider"/> class.
	/// </summary>
	/// <param name="lineService">The line service that recognizes section headers.</param>
	public GameFlowFoldingRangeProvider(IGameFlowScriptLineService lineService)
		=> _lineService = lineService;

	/// <inheritdoc/>
	public Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
	{
		var snapshot = new StringTextSnapshot(request.DocumentText);
		var ranges = new List<FoldingRange>();
		int? openLine = null;

		foreach (ITextLine line in snapshot.Lines)
		{
			cancellationToken.ThrowIfCancellationRequested();

			string lineText = snapshot.GetText(line.Offset, line.Length);

			if (_lineService.GetSectionHeaderText(lineText) is not { } header)
				continue;

			int lineIndex = line.LineNumber - 1;

			if (header.Equals(GameFlowSections.End, StringComparison.OrdinalIgnoreCase))
			{
				if (openLine is { } start && lineIndex - 1 > start)
					ranges.Add(new FoldingRange(start, lineIndex - 1));

				openLine = null;
			}
			else if (GameFlowSections.IsBlockSection(header))
			{
				openLine = lineIndex;
			}
		}

		return Task.FromResult<IReadOnlyList<FoldingRange>?>(ranges);
	}
}
