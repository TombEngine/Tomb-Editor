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

	private static readonly Encoding s_strictWindows1252 = CreateStrictWindows1252();

	/// <summary>
	/// Reads a text file in its detected encoding: a byte-order mark decides (UTF-8, UTF-16), and a file without one is read as strict
	/// UTF-8 when it is valid UTF-8 and as Windows-1252 otherwise.
	/// </summary>
	/// <param name="filePath">The file to read.</param>
	/// <returns>The text of the file.</returns>
	public static string Read(string filePath)
	{
		_ = ScriptEncodings.Windows1252;

		return TextFileCodec.Decode(File.ReadAllBytes(filePath), s_noBomEncodings, out _, out _);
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
		try
		{
			return s_strictWindows1252.GetBytes(text);
		}
		catch (EncoderFallbackException exception)
		{
			throw CreateException(text, filePath, exception);
		}
	}

	private static ScriptEncodingException CreateException(string text, string filePath, EncoderFallbackException exception)
	{
		int index = exception.Index;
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

		string character = exception.IsUnknownSurrogate()
			? char.ConvertFromUtf32(char.ConvertToUtf32(exception.CharUnknownHigh, exception.CharUnknownLow))
			: exception.CharUnknown.ToString();

		return new ScriptEncodingException(filePath, line, index - lineStart + 1, character);
	}

	private static Encoding CreateStrictWindows1252()
	{
		_ = ScriptEncodings.Windows1252;

		return Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
	}
}
