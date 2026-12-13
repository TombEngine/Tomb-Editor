using Nickelony.CodeKit.Text;
using System;
using System.Text;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// The text of a file that IrisScript reported diagnostics for, in the two readings that must agree on where a diagnostic is: the one
/// of the compiler, which the columns and lengths of its diagnostics count in, and the one of the editor, which draws the squiggles and
/// opens the Problems list.
/// </summary>
/// <remarks>
/// The two differ for a file that holds UTF-8 without a byte-order mark and characters outside ASCII. The compiler reads every byte of
/// such a file as one Windows-1252 character, and the editor decodes the UTF-8, so a character such as an arrow is three characters
/// for the compiler and one for the editor, and each diagnostic after it would start two characters too far right. The compiler text is
/// one character per byte, so an offset in it is a byte offset, which <see cref="ToEditorRange"/> turns into the offset of the editor.
/// For every other file, and for an unsaved buffer, which the compiler reads as the editor holds it, the two readings are one text.
/// </remarks>
internal sealed class NgScripterText
{
	// The offset in the editor text of each byte of the file, and one more for the end; null when the two readings are one text.
	private readonly int[]? _editorOffsets;

	private NgScripterText(ITextSnapshot compiler, ITextSnapshot editor, int[]? editorOffsets)
	{
		Compiler = compiler;
		Editor = editor;
		_editorOffsets = editorOffsets;
	}

	/// <summary>
	/// Gets the text as the compiler reads it, for the columns and lengths of its diagnostics.
	/// </summary>
	public ITextSnapshot Compiler { get; }

	/// <summary>
	/// Gets the text as the editor shows it, for the ranges that are drawn and listed.
	/// </summary>
	public ITextSnapshot Editor { get; }

	/// <summary>
	/// Creates the text of a buffer, or of any text that the compiler and the editor read alike.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The text with one reading.</returns>
	public static NgScripterText Of(string text)
		=> Of(new StringTextSnapshot(text));

	/// <summary>
	/// Creates the text of a snapshot that the compiler and the editor read alike.
	/// </summary>
	/// <param name="snapshot">The text.</param>
	/// <returns>The text with one reading.</returns>
	public static NgScripterText Of(ITextSnapshot snapshot)
		=> new(snapshot, snapshot, null);

	/// <summary>
	/// Creates the text of a file from its bytes.
	/// </summary>
	/// <param name="bytes">The bytes of the file.</param>
	/// <returns>The text in both readings.</returns>
	public static NgScripterText FromBytes(ReadOnlySpan<byte> bytes)
	{
		string editorText = ScriptTextFile.Decode(bytes, out bool isUnmarkedUtf8);

		if (!isUnmarkedUtf8)
			return Of(editorText);

		string compilerText = ScriptEncodings.Windows1252.GetString(bytes);

		return new NgScripterText(new StringTextSnapshot(compilerText), new StringTextSnapshot(editorText), CreateEditorOffsets(editorText, bytes.Length));
	}

	/// <summary>
	/// Converts a range of the compiler text to the range of the same characters in the editor text.
	/// </summary>
	/// <param name="range">The range in the compiler text.</param>
	/// <returns>The range in the editor text.</returns>
	public TextRange ToEditorRange(TextRange range)
	{
		if (_editorOffsets is not { } offsets)
			return range;

		int start = offsets[Math.Clamp(range.Offset, 0, offsets.Length - 1)];
		int end = offsets[Math.Clamp(range.EndOffset, 0, offsets.Length - 1)];

		return new TextRange(start, end - start);
	}

	private static int[] CreateEditorOffsets(string editorText, int byteCount)
	{
		var offsets = new int[byteCount + 1];
		int byteIndex = 0;

		for (int i = 0; i < editorText.Length; i++)
		{
			int length = editorText[i] switch
			{
				< '\u0080' => 1,
				< '\u0800' => 2,
				_ when char.IsHighSurrogate(editorText[i]) && i + 1 < editorText.Length && char.IsLowSurrogate(editorText[i + 1]) => 4,
				_ => 3
			};

			// Every byte of a character maps to the character, so a column inside a multi-byte sequence marks that character.
			for (int j = 0; j < length && byteIndex + j < byteCount; j++)
				offsets[byteIndex + j] = i;

			byteIndex += length;

			// A pair of surrogates is one four-byte character: its low surrogate takes no bytes of its own.
			if (length == 4)
				i++;
		}

		offsets[byteCount] = editorText.Length;

		return offsets;
	}
}
