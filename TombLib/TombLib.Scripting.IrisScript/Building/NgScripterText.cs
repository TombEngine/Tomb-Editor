using Nickelony.CodeKit.Text;
using System;
using System.Text;
using System.Text.Unicode;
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
/// For every other file, and for an unsaved buffer, which the compiler reads as the editor holds it, the two readings are one text
/// (a single-byte code page reads one character per byte too, so the editor opening the file as Windows-1250 changes no offset).
/// Building a text never throws on the bytes of a file: the compiler reads every file, so the text does too.
/// </remarks>
internal sealed class NgScripterText
{
	// The offset in the editor text of each byte of the file, and one more for the end; null when the two readings are one text.
	private readonly int[]? _editorOffsets;
	private readonly int _editorLength;

	private NgScripterText(string compilerText, string editorText, int[]? editorOffsets)
	{
		Compiler = new StringTextSnapshot(compilerText);
		EditorText = editorText;
		_editorLength = editorText.Length;
		Editor = ReferenceEquals(compilerText, editorText) ? Compiler : new StringTextSnapshot(editorText);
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
	/// Gets the text as the editor shows it, as a string.
	/// </summary>
	public string EditorText { get; }

	/// <summary>
	/// Creates the text of a buffer, or of any text that the compiler and the editor read alike.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The text with one reading.</returns>
	public static NgScripterText Of(string text)
		=> new(text, text, null);

	/// <summary>
	/// Creates the text of a file from its bytes.
	/// </summary>
	/// <param name="bytes">The bytes of the file.</param>
	/// <param name="openText">
	/// The text of the editor that shows the file unchanged, or <see langword="null"/> when no editor does: the editor decodes the file as the
	/// user chose when the file was opened or reopened, which the bytes alone do not tell.
	/// </param>
	/// <returns>The text in both readings.</returns>
	public static NgScripterText FromBytes(ReadOnlySpan<byte> bytes, string? openText = null)
	{
		string compilerText = DecodeAsCompiler(bytes);

		// The compiler's own rule for the file that it warns about: no byte-order mark, characters outside ASCII, and valid UTF-8.
		if (HasByteOrderMark(bytes) || Ascii.IsValid(bytes) || !Utf8.IsValid(bytes))
			return openText is null || openText == compilerText ? Of(compilerText) : new NgScripterText(compilerText, openText, null);

		string utf8Text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
		string editorText = openText ?? utf8Text;

		// An editor that reopened the file as Windows-1252 holds the compiler's text, and one that holds anything else of another length cannot be mapped.
		return editorText.Length == utf8Text.Length
			? new NgScripterText(compilerText, editorText, CreateEditorOffsets(utf8Text, bytes.Length))
			: new NgScripterText(compilerText, editorText, null);
	}

	/// <summary>
	/// Converts a range of the compiler text to the range of the same characters in the editor text.
	/// </summary>
	/// <param name="range">The range in the compiler text.</param>
	/// <returns>The range in the editor text.</returns>
	public TextRange ToEditorRange(TextRange range)
	{
		// One reading: the range is the same, kept inside an editor text of another length (an open text of a multi-byte code page).
		if (_editorOffsets is not { } offsets)
		{
			int offset = Math.Clamp(range.Offset, 0, _editorLength);

			return new TextRange(offset, Math.Clamp(range.EndOffset, offset, _editorLength) - offset);
		}

		int start = offsets[Math.Clamp(range.Offset, 0, offsets.Length - 1)];
		int end = offsets[Math.Clamp(range.EndOffset, 0, offsets.Length - 1)];

		return new TextRange(start, end - start);
	}

	// The text as the compiler reads it: a byte-order mark names the encoding, else every byte is one Windows-1252 character. No decoder throws.
	private static string DecodeAsCompiler(ReadOnlySpan<byte> bytes)
	{
		return bytes switch
		{
			[0xEF, 0xBB, 0xBF, ..] => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false).GetString(bytes[3..]),
			[0xFF, 0xFE, 0x00, 0x00, ..] => new UTF32Encoding(bigEndian: false, byteOrderMark: false).GetString(bytes[4..]),
			[0xFF, 0xFE, ..] => Encoding.Unicode.GetString(bytes[2..]),
			[0xFE, 0xFF, ..] => Encoding.BigEndianUnicode.GetString(bytes[2..]),
			[0x00, 0x00, 0xFE, 0xFF, ..] => new UTF32Encoding(bigEndian: true, byteOrderMark: false).GetString(bytes[4..]),
			_ => ScriptEncodings.Windows1252.GetString(bytes)
		};
	}

	private static bool HasByteOrderMark(ReadOnlySpan<byte> bytes)
		=> bytes is [0xEF, 0xBB, 0xBF, ..] or [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..] or [0x00, 0x00, 0xFE, 0xFF, ..];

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
