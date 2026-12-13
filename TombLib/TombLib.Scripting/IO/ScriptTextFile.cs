using Nickelony.Toolkit.TextFiles;
using System;
using System.IO;
using System.Text;

namespace TombLib.Scripting.IO;

/// <summary>
/// Reads script and language files in the encoding they were saved in and encodes text for the engines, which read Windows-1252.
/// </summary>
public static class ScriptTextFile
{
	private static readonly TextEncoding[] s_noBomEncodings = [TextEncoding.Utf8, TextEncoding.Windows1252];

	/// <summary>
	/// Reads a text file in its detected encoding: a byte-order mark decides (UTF-8, UTF-16), and a file without one is read as strict
	/// UTF-8 when it is valid UTF-8 and as Windows-1252 otherwise.
	/// </summary>
	/// <param name="filePath">The file to read.</param>
	/// <returns>The text of the file.</returns>
	public static string Read(string filePath)
	{
		return Decode(File.ReadAllBytes(filePath), out _);
	}

	/// <summary>
	/// Decodes the bytes of a text file as <see cref="Read"/> does, and tells whether the text came from UTF-8 that no byte-order mark marks.
	/// </summary>
	/// <param name="bytes">The bytes of the file.</param>
	/// <param name="isUnmarkedUtf8">
	/// <see langword="true"/> when the file holds characters outside ASCII, no byte-order mark, and valid UTF-8, so that the text has fewer
	/// characters than the file has bytes (a compiler that reads every byte as one Windows-1252 character counts the file differently).
	/// </param>
	/// <returns>The text of the file.</returns>
	public static string Decode(ReadOnlySpan<byte> bytes, out bool isUnmarkedUtf8)
	{
		_ = ScriptEncodings.Windows1252;

		string text = TextFileCodec.Decode(bytes, s_noBomEncodings, out TextEncoding encoding, out bool hasBom);

		isUnmarkedUtf8 = !hasBom && encoding == TextEncoding.Utf8 && !Ascii.IsValid(bytes);

		return text;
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
