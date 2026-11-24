using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Editing;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Wpf.Editing;

/// <summary>
/// The pass that a save of the user makes over the text of an editor: the final newline and the trim of trailing whitespace, in one undo step, sparing the lines that a
/// reader of the text still holds or that a string owns.
/// </summary>
/// <remarks>
/// <para>
/// The planner of <c>Nickelony.CodeKit</c> spares the lines that hold a caret (<see cref="SavePassRequest.CaretOffsets"/>), and
/// <c>CodeEditorSavePassExtensions.ApplySavePass</c> passes the caret and the selection of one editor. This pass adds the carets of the other editors of the same document, which a
/// user may be typing in, and the lines of the multi-line strings of the language, whose whitespace is the text of the string: those lines are named to the planner as carets, so the
/// planner leaves them alone. <see cref="SavePassOptions"/> has no option for literal lines yet; once it has, the lines should go there and this class should shrink to a call.
/// </para>
/// <para>
/// A line that begins inside a string sits behind the end of the line before it, which therefore ends inside the string too, so that line is spared as well (the line that opens
/// the string, whose trailing whitespace is the first characters of the string).
/// </para>
/// </remarks>
internal static class ScriptSavePass
{
	/// <summary>
	/// Applies the pass to an editor.
	/// </summary>
	/// <param name="editor">The editor whose document is changed.</param>
	/// <param name="options">What the pass changes.</param>
	/// <param name="sparedOffsets">The offsets of the carets of the other editors of the document, or <see langword="null"/> for none; the line of each keeps its trailing whitespace.</param>
	/// <param name="literalLines">The one-based numbers of the lines that begin inside a string, or <see langword="null"/> while the grammar has not read the text; those lines keep their whitespace.</param>
	/// <returns><see langword="true"/> when the text changed.</returns>
	public static bool Apply(CodeEditor editor, SavePassOptions options, IReadOnlyList<int>? sparedOffsets = null, IReadOnlySet<int>? literalLines = null)
	{
		TextRange selection = editor.Selection;
		int caret = editor.CaretOffset;
		int[] own = selection.Length == 0 ? [caret] : [caret, selection.Offset, selection.EndOffset];

		ITextSnapshot snapshot = editor.CreateSnapshot();
		List<int> spared = [.. own];

		if (sparedOffsets is not null)
			spared.AddRange(sparedOffsets);

		if (options.TrimTrailingWhitespace && literalLines is { Count: > 0 })
			AddLiteralLines(snapshot, literalLines, spared);

		IReadOnlyList<TextIncrementalEdit> edits = SavePassPlanner.Plan(
			new SavePassRequest(snapshot, options) { CaretOffsets = spared, FallbackTerminator = editor.ChosenLineTerminator });

		if (edits.Count == 0)
			return false;

		TextEditPreparationResult preparation = TextEditKernel.Prepare(snapshot, edits);

		if (!preparation.Succeeded)
			return false;

		editor.EditTarget.Apply(preparation.Edits);

		// The caret and the selection stay on their text, also when the pass inserts the final newline behind the caret.
		int[] mapped = preparation.Edits.MapOffsets(own);
		int length = editor.TextLength;

		if (selection.Length == 0)
			editor.SetSelection(Math.Min(mapped[0], length), 0);
		else
			editor.SetSelection(Math.Min(mapped[1], length), Math.Max(0, Math.Min(mapped[2], length) - Math.Min(mapped[1], length)));

		editor.CaretOffset = Math.Min(mapped[0], length);

		return true;
	}

	private static void AddLiteralLines(ITextSnapshot snapshot, IReadOnlySet<int> literalLines, List<int> spared)
	{
		foreach (int line in literalLines)
		{
			spared.Add(OffsetOfLine(snapshot, line));

			// The line before it ends inside the string.
			spared.Add(OffsetOfLine(snapshot, line - 1));
		}
	}

	private static int OffsetOfLine(ITextSnapshot snapshot, int lineNumber)
		=> snapshot.GetLineByNumber(Math.Clamp(lineNumber, 1, snapshot.LineCount)).Offset;
}
