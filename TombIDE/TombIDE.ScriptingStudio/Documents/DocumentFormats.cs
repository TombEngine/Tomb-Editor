using Nickelony.Toolkit.TextFiles;
using System.Collections.Generic;
using System.Text;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The text formats of the studio (plan T47a): the encodings a file is opened in, the format of a new file, and the formats the status bar offers.
/// </summary>
internal static class DocumentFormats
{
	private static IReadOnlyList<TextFileFormat>? s_listed;
	private static IReadOnlyList<TextEncoding>? s_candidates;

	/// <summary>
	/// Gets the encodings a file without a byte-order mark is tried in, in this order: strict UTF-8 first, Windows-1252 for a file that is not valid UTF-8, and
	/// Windows-1250 for a file that Windows-1252 refuses.
	/// </summary>
	/// <remarks>
	/// A single-byte code page accepts nearly every byte sequence, so Windows-1252 comes before the others, and a file in another code page opens as Windows-1252 until the
	/// user reopens it with that code page. The compilers here read and write Windows-1252, and the WinForms studio (AvalonEdit with no encoding set)
	/// decoded everything as UTF-8 and destroyed the accented letters of such a file; the new studio does not. Windows-1252 leaves five bytes undefined (0x81, 0x8D, 0x8F, 0x90
	/// and 0x9D), which the Central European page uses (0x8D and 0x9D are letters of the Polish and Czech alphabets), so a file with one of them would not open at all: the last
	/// candidate takes it, and a file that opened that way is saved back in Windows-1250. The code pages are registered first, because Windows-1250 is not built into the runtime.
	/// </remarks>
	public static IReadOnlyList<TextEncoding> Candidates
		=> s_candidates ??= CreateCandidates();

	/// <summary>
	/// Gets the format of a new IrisScript (TR4, TRNG) or GameFlow (TR2, TR3) file: Windows-1252, no byte-order mark, CRLF. It is the native format of
	/// every compiler involved, and the game reads nothing else (owner decision, 2026-11-22).
	/// </summary>
	public static TextFileFormat NewGameScript { get; } = new(TextEncoding.Windows1252, HasBom: false, LineTerminatorStyle.CrLf);

	/// <summary>
	/// Gets the format of any other new file (Lua, JSON5, plain text): UTF-8, no byte-order mark, CRLF.
	/// </summary>
	public static TextFileFormat NewText { get; } = new(TextEncoding.Utf8, HasBom: false, LineTerminatorStyle.CrLf);

	/// <summary>
	/// Gets UTF-8 with a byte-order mark, the format that keeps a text a Windows-1252 file cannot store (the build rejects such a file until the character is
	/// removed).
	/// </summary>
	public static TextFileFormat Utf8WithBom { get; } = new(TextEncoding.Utf8, HasBom: true, LineTerminatorStyle.None);

	/// <summary>
	/// Gets the formats that the status bar lists, which carry the encoding and the byte-order mark and leave the line terminator style open.
	/// </summary>
	/// <remarks>
	/// A byte-order mark decides the encoding of a file that has one, so the reopen list ignores the mark. UTF-16 is saved with its mark, as the editors of
	/// Windows save it. The code pages are Windows-1252, Windows-1250 (Central European) and Windows-1251 (Cyrillic), which the Polish, Czech and Russian translations of the
	/// games are written in, and the two East Asian ones. The detection of an opened file (<c>Candidates</c>) knows only UTF-8 and Windows-1252, so a file in another code page
	/// opens as Windows-1252 until it is reopened with its own code page from this list; Save with Encoding offers the same list, so a file that was reopened can always be saved
	/// in the code page it was read in.
	/// </remarks>
	public static IReadOnlyList<TextFileFormat> Listed
		=> s_listed ??= [
			Of(TextEncoding.Utf8, hasBom: false),
			Of(TextEncoding.Utf8, hasBom: true),
			Of(TextEncoding.Utf16LittleEndian, hasBom: true),
			Of(TextEncoding.Utf16BigEndian, hasBom: true),
			Of(TextEncoding.Windows1252, hasBom: false),
			Of(TextEncoding.FromCodePage(1250), hasBom: false),
			Of(TextEncoding.FromCodePage(1251), hasBom: false),
			Of(TextEncoding.FromCodePage(932), hasBom: false),
			Of(TextEncoding.FromCodePage(936), hasBom: false)
		];

	/// <summary>
	/// Lets the process resolve the code pages that the runtime does not build in, such as Windows-1252. The libraries never register the provider, because
	/// it is process-wide state; the studio does, once.
	/// </summary>
	public static void RegisterCodePages()
		=> Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

	/// <summary>
	/// Finds the first character that an encoding cannot store.
	/// </summary>
	/// <param name="content">The text.</param>
	/// <param name="encoding">The encoding the text would be written in.</param>
	/// <returns>Where the first such character is, or <see langword="null"/> when the whole text can be written.</returns>
	public static UnencodableCharacter? FindUnencodable(string content, TextEncoding encoding)
	{
		RegisterCodePages();

		// The codec applies the rules of its Encode, which include the characters that a Windows single-byte page leaves undefined.
		int index = TextFileCodec.IndexOfUnencodable(content, encoding);

		if (index < 0)
			return null;

		int line = 1;
		int lineStart = 0;

		for (int i = 0; i < index; i++)
		{
			if (content[i] == '\n' || (content[i] == '\r' && (i + 1 >= content.Length || content[i + 1] != '\n')))
			{
				line++;
				lineStart = i + 1;
			}
		}

		// A pair of surrogates that the encoding cannot store is one character, whose index is the one of its high surrogate.
		string character = char.IsHighSurrogate(content[index]) && index + 1 < content.Length && char.IsLowSurrogate(content[index + 1])
			? content.Substring(index, 2)
			: content[index].ToString();

		return new UnencodableCharacter(line, index - lineStart + 1, character);
	}

	private static IReadOnlyList<TextEncoding> CreateCandidates()
	{
		RegisterCodePages();

		return [TextEncoding.Utf8, TextEncoding.Windows1252, TextEncoding.FromCodePage(1250)];
	}

	private static TextFileFormat Of(TextEncoding encoding, bool hasBom)
		=> new(encoding, hasBom, LineTerminatorStyle.None);
}

/// <summary>
/// A character that an encoding cannot store, and where it stands.
/// </summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Column">The column, counted from 1.</param>
/// <param name="Text">The character as text (a surrogate pair is one character).</param>
internal sealed record UnencodableCharacter(int Line, int Column, string Text);
