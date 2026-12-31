using System;
using System.Text;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.Editor.Scanning;
using TombLib.Scripting.IrisScript.Resources;

namespace TombLib.Scripting.IrisScript.Cleaning;

/// <summary>
/// Formats IrisScript document content by normalizing spacing around tokens.
/// </summary>
public sealed class IrisScriptDocumentFormatter : IDocumentFormatter
{
	private static readonly CommentSyntax s_commentSyntax = new(";", null, StringLiteralStyles.None);

	private readonly Func<IrisScriptFormatOptions>? _options;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptDocumentFormatter"/> class.
	/// </summary>
	/// <param name="options">Gives the spacing each time a script is formatted, so a change of a setting applies to the next format without a new formatter; <see langword="null"/> keeps the properties as they are set.</param>
	public IrisScriptDocumentFormatter(Func<IrisScriptFormatOptions>? options = null)
		=> _options = options;

	/// <summary>
	/// Gets or sets whether a space is inserted before the equals sign.
	/// </summary>
	public bool SpaceBeforeEquals { get; set; } = IrisScriptConfigurationDefaults.SpaceBeforeEquals;

	/// <summary>
	/// Gets or sets whether a space is inserted after the equals sign.
	/// </summary>
	public bool SpaceAfterEquals { get; set; } = IrisScriptConfigurationDefaults.SpaceAfterEquals;

	/// <summary>
	/// Gets or sets whether a space is inserted before the comma.
	/// </summary>
	public bool SpaceBeforeComma { get; set; } = IrisScriptConfigurationDefaults.SpaceBeforeComma;

	/// <summary>
	/// Gets or sets whether a space is inserted after the comma.
	/// </summary>
	public bool SpaceAfterComma { get; set; } = IrisScriptConfigurationDefaults.SpaceAfterComma;

	/// <summary>
	/// Gets or sets whether multiple spaces are collapsed.
	/// </summary>
	public bool CollapseMultipleSpaces { get; set; } = IrisScriptConfigurationDefaults.CollapseMultipleSpaces;

	/// <summary>
	/// Formats the given editor content.
	/// </summary>
	/// <param name="editorContent">The content to format.</param>
	/// <returns>The formatted content; the line breaks (CR LF, a lone CR or a lone LF) are kept as the document has them.</returns>
	public string FormatDocument(string editorContent)
	{
		Refresh();

		return FormatLines(editorContent, FormatLineKeepingComment, null);
	}

	/// <summary>
	/// Formats one line: the spacing rules around <c>=</c> and <c>,</c>, collapsed spaces, and no trailing whitespace on a line without a comment. A comment (from the <c>;</c> to the end of the line) is left
	/// exactly as written, and so is the whitespace between the code and a trailing comment; no rule aligns trailing comments.
	/// </summary>
	/// <param name="line">The text of the line, without its line terminator.</param>
	/// <returns>The formatted line.</returns>
	public string FormatSingleLine(string line)
	{
		Refresh();

		return FormatLineKeepingComment(line);
	}

	private void Refresh()
	{
		if (_options?.Invoke() is not { } options)
			return;

		SpaceBeforeEquals = options.SpaceBeforeEquals;
		SpaceAfterEquals = options.SpaceAfterEquals;
		SpaceBeforeComma = options.SpaceBeforeComma;
		SpaceAfterComma = options.SpaceAfterComma;
		CollapseMultipleSpaces = options.CollapseMultipleSpaces;
	}

	/// <summary>
	/// Formats compiler output by removing spaces before equals signs.
	/// </summary>
	/// <param name="content">The compiler output to format.</param>
	/// <returns>The formatted output; every line break (CR LF, a lone CR or a lone LF) is written as CR LF, which is what the game reads.</returns>
	public static string FormatCompilerOutput(string content)
		=> FormatLines(content, static line => RemoveSpacesBeforeEquals(line).TrimEnd(), "\r\n");

	// A line break is a CR LF pair, a lone CR or a lone LF, and each one ends a line, so no line is ever joined to the next (a joined line would become part of a comment). The line breaks stay as
	// the text has them unless a replacement is given.
	private static string FormatLines(string content, Func<string, string> formatLine, string? lineBreak)
	{
		var builder = new StringBuilder(content.Length);
		int lineStart = 0;

		while (true)
		{
			int lineEnd = content.AsSpan(lineStart).IndexOfAny('\r', '\n');

			if (lineEnd < 0)
			{
				builder.Append(formatLine(content[lineStart..]));

				return builder.ToString();
			}

			lineEnd += lineStart;
			builder.Append(formatLine(content[lineStart..lineEnd]));

			int breakLength = content[lineEnd] == '\r' && lineEnd + 1 < content.Length && content[lineEnd + 1] == '\n' ? 2 : 1;

			if (lineBreak is null)
				builder.Append(content, lineEnd, breakLength);
			else
				builder.Append(lineBreak);

			lineStart = lineEnd + breakLength;
		}
	}

	// A ; starts a comment wherever it stands, also inside quotes (IrisScript has no string literals): the rule of the language service, the diagnostics and the writers, and of
	// the NG compiler. Only the code before it is formatted; the comment and the gap before it stay byte for byte. A line without a comment loses its trailing whitespace.
	private string FormatLineKeepingComment(string line)
	{
		int commentStart = CommentOperations.FindComment(line, s_commentSyntax) is { } comment ? comment.DelimiterStart : line.Length;

		if (commentStart == line.Length)
			return FormatLine(line).TrimEnd();

		string code = line[..commentStart];
		string trimmedCode = code.TrimEnd();

		return FormatLine(trimmedCode) + code[trimmedCode.Length..] + line[commentStart..];
	}

	private string FormatLine(string line)
	{
		var builder = new StringBuilder(line.Length);

		for (int index = 0; index < line.Length; index++)
		{
			char currentChar = line[index];

			if (currentChar is '=' or ',')
			{
				ApplySpacingBeforeToken(builder, currentChar);
				builder.Append(currentChar);
				index = SkipSpacesAfterToken(line, index);
				ApplySpacingAfterToken(builder, currentChar, line, index + 1);
				continue;
			}

			if (CollapseMultipleSpaces && currentChar == ' ' && builder.Length > 0 && builder[builder.Length - 1] == ' ')
				continue;

			builder.Append(currentChar);
		}

		return builder.ToString();
	}

	private void ApplySpacingBeforeToken(StringBuilder builder, char token)
	{
		while (builder.Length > 0 && builder[builder.Length - 1] == ' ')
			builder.Length--;

		bool needsSpace = token == '=' ? SpaceBeforeEquals : SpaceBeforeComma;

		if (needsSpace && builder.Length > 0)
			builder.Append(' ');
	}

	private void ApplySpacingAfterToken(StringBuilder builder, char token, string line, int nextIndex)
	{
		bool needsSpace = token == '=' ? SpaceAfterEquals : SpaceAfterComma;

		if (!needsSpace || nextIndex >= line.Length)
			return;

		builder.Append(' ');
	}

	private static int SkipSpacesAfterToken(string line, int index)
	{
		while (index + 1 < line.Length && line[index + 1] == ' ')
			index++;

		return index;
	}

	private static string RemoveSpacesBeforeEquals(string line)
	{
		var builder = new StringBuilder(line.Length);

		for (int index = 0; index < line.Length; index++)
		{
			char currentChar = line[index];

			if (currentChar == '=')
			{
				while (builder.Length > 0 && builder[builder.Length - 1] == ' ')
					builder.Length--;
			}

			builder.Append(currentChar);
		}

		return builder.ToString();
	}
}
