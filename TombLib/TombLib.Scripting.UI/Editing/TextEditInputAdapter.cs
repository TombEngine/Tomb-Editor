using Nickelony.IDEKit.Core.Editing;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Editing;
using Nickelony.LanguageServer.Provider.Abstractions;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.UI.Editing;

internal static class TextEditInputAdapter
{
	public static IEnumerable<TextIncrementalEdit> Convert(
		ITextSnapshot snapshot,
		IEnumerable<TextEdit> edits)
	{
		ArgumentNullException.ThrowIfNull(snapshot);
		ArgumentNullException.ThrowIfNull(edits);

		foreach (TextEdit? edit in edits)
		{
			if (edit is null)
			{
				// A default entry has no replacement text, which the kernel reports as an issue.
				yield return default;
				continue;
			}

			if (!TryGetOffset(snapshot, edit.Range.Start.Line, edit.Range.Start.Character, out int startOffset)
				|| !TryGetOffset(snapshot, edit.Range.End.Line, edit.Range.End.Character, out int endOffset)
				|| endOffset < startOffset)
			{
				yield return new TextIncrementalEdit(new TextRange(snapshot.TextLength, 1), edit.NewText ?? string.Empty);
				continue;
			}

			yield return new TextIncrementalEdit(
				new TextRange(startOffset, endOffset - startOffset),
				edit.NewText ?? string.Empty);
		}
	}

	private static bool TryGetOffset(
		ITextSnapshot snapshot,
		int lineIndex,
		int character,
		out int offset)
	{
		offset = 0;

		if (lineIndex < 0 || lineIndex >= snapshot.LineCount || character < 0)
			return false;

		ITextLine line = snapshot.GetLineByNumber(lineIndex + 1);

		if (character > line.Length)
			return false;

		offset = line.Offset + character;
		return true;
	}
}
