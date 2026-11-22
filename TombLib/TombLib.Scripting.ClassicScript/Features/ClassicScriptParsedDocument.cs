using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// One parsed version of the text of a ClassicScript file, with the line starts that turn the positions of the language service
/// (line and character) into the offsets of the editor.
/// </summary>
internal sealed class ClassicScriptParsedDocument
{
	private readonly int[] _lineStarts;

	public ClassicScriptParsedDocument(string text, ClassicScriptDocumentKind kind, ClassicScriptDocument document)
	{
		Text = text;
		Kind = kind;
		Document = document;

		_lineStarts = FindLineStarts(text);
	}

	/// <summary>
	/// Gets the text that was parsed.
	/// </summary>
	public string Text { get; }

	/// <summary>
	/// Gets the kind the document was parsed as.
	/// </summary>
	public ClassicScriptDocumentKind Kind { get; }

	/// <summary>
	/// Gets the syntax model of the text.
	/// </summary>
	public ClassicScriptDocument Document { get; }

	/// <summary>
	/// Gets the offset of a position, kept inside the text.
	/// </summary>
	/// <param name="position">The position of the language service.</param>
	/// <returns>The offset.</returns>
	public int GetOffset(ScriptPosition position)
	{
		int line = Math.Clamp(position.Line, 0, _lineStarts.Length - 1);

		return Math.Min(_lineStarts[line] + Math.Max(position.Character, 0), Text.Length);
	}

	/// <summary>
	/// Gets the range of the editor that a range of the language service covers.
	/// </summary>
	/// <param name="range">The range of the language service.</param>
	/// <returns>The range, which is empty only when the range is.</returns>
	public TextRange GetRange(ScriptRange range)
	{
		int start = GetOffset(range.Start);
		int end = Math.Max(GetOffset(range.End), start);

		return TextRange.FromBounds(start, end);
	}

	// CRLF, LF and CR each end a line, as the language service splits a file.
	private static int[] FindLineStarts(string text)
	{
		var starts = new List<int> { 0 };

		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
				i++;
			else if (text[i] is not ('\r' or '\n'))
				continue;

			starts.Add(i + 1);
		}

		return [.. starts];
	}
}
