using Nickelony.Toolkit.TextFiles;
using System;
using System.IO;

namespace TombLib.Scripting.IO;

/// <summary>
/// Reads script and language files in the encoding they were saved in and encodes text for the engines, which read Windows-1252.
/// </summary>
public static class ScriptTextFile
{
	// The candidates of the editor for a file without a byte-order mark (DocumentFormats.Candidates of the studio): UTF-8, Windows-1252, then
	// Windows-1250 for a file with a byte that Windows-1252 leaves undefined. The code page provider must be registered before the list is made.
	private static readonly TextEncoding[] s_noBomEncodings = CreateNoBomEncodings();

	/// <summary>
	/// Reads a text file in its detected encoding: a byte-order mark decides (UTF-8, UTF-16), and a file without one is read as strict
	/// UTF-8 when it is valid UTF-8, else as Windows-1252, else as Windows-1250 (the detection of the editor).
	/// </summary>
	/// <param name="filePath">The file to read.</param>
	/// <returns>The text of the file.</returns>
	public static string Read(string filePath)
	{
		_ = ScriptEncodings.Windows1252;

		return TextFileCodec.Decode(File.ReadAllBytes(filePath), s_noBomEncodings, out _, out _);
	}

	private static TextEncoding[] CreateNoBomEncodings()
	{
		_ = ScriptEncodings.Windows1252;

		return [TextEncoding.Utf8, TextEncoding.Windows1252, TextEncoding.FromCodePage(1250)];
	}

	/// <summary>
	/// Encodes text as Windows-1252, without a byte-order mark.
	/// </summary>
	/// <param name="text">The text to encode.</param>
	/// <param name="filePath">The file the text belongs to, named in the exception.</param>
	/// <returns>The bytes.</returns>
	/// <exception cref="ScriptEncodingException">
	/// The text holds a character that Windows-1252 lacks; the exception names the file, the line and the position of the first one.
	/// </exception>
	public static byte[] EncodeWindows1252(string text, string filePath)
	{
		_ = ScriptEncodings.Windows1252;

		// The codec finds the first character that its Encode refuses, which includes the ones that Windows-1252 leaves undefined (U+0080 to U+009F).
		int index = TextFileCodec.IndexOfUnencodable(text, TextEncoding.Windows1252);

		if (index >= 0)
			throw CreateException(text, filePath, index);

		return TextFileCodec.Encode(text, TextEncoding.Windows1252, hasBom: false);
	}

	private static ScriptEncodingException CreateException(string text, string filePath, int index)
	{
		int line = 1;
		int lineStart = 0;

		for (int i = 0; i < index; i++)
		{
			if (text[i] == '\n' || (text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n')))
			{
				line++;
				lineStart = i + 1;
			}
		}

		// A pair of surrogates that the encoding cannot store is one character, whose index is the one of its high surrogate.
		string character = char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1])
			? text.Substring(index, 2)
			: text[index].ToString();

		return new ScriptEncodingException(filePath, line, index - lineStart + 1, character);
	}
}
