using System;
using System.Text;
using Nickelony.CodeKit.Editor.Formatting;
using TombLib.Scripting.ClassicScript.Resources;
using TombLib.Scripting.Extensions;

namespace TombLib.Scripting.ClassicScript.Cleaning;

/// <summary>
/// Formats ClassicScript document content by normalizing spacing around tokens.
/// </summary>
public sealed class ClassicScriptDocumentFormatter : IDocumentFormatter
{
	private readonly Func<ClassicScriptFormatOptions>? _options;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptDocumentFormatter"/> class.
	/// </summary>
	/// <param name="options">Gives the spacing each time a script is formatted, so a change of a setting applies to the next format without a new formatter; <see langword="null"/> keeps the properties as they are set.</param>
	public ClassicScriptDocumentFormatter(Func<ClassicScriptFormatOptions>? options = null)
		=> _options = options;

	/// <summary>
	/// Gets or sets whether a space is inserted before the equals sign.
	/// </summary>
	public bool SpaceBeforeEquals { get; set; } = ClassicScriptConfigurationDefaults.SpaceBeforeEquals;

	/// <summary>
	/// Gets or sets whether a space is inserted after the equals sign.
	/// </summary>
	public bool SpaceAfterEquals { get; set; } = ClassicScriptConfigurationDefaults.SpaceAfterEquals;

	/// <summary>
	/// Gets or sets whether a space is inserted before the comma.
	/// </summary>
	public bool SpaceBeforeComma { get; set; } = ClassicScriptConfigurationDefaults.SpaceBeforeComma;

	/// <summary>
	/// Gets or sets whether a space is inserted after the comma.
	/// </summary>
	public bool SpaceAfterComma { get; set; } = ClassicScriptConfigurationDefaults.SpaceAfterComma;

	/// <summary>
	/// Gets or sets whether multiple spaces are collapsed.
	/// </summary>
	public bool CollapseMultipleSpaces { get; set; } = ClassicScriptConfigurationDefaults.CollapseMultipleSpaces;

	/// <summary>
	/// Formats the given editor content.
	/// </summary>
	/// <param name="editorContent">The content to format.</param>
	/// <returns>The formatted content.</returns>
	public string FormatDocument(string editorContent)
	{
		Refresh();

		string[] lines = editorContent.Replace("\r", string.Empty).Split('\n');

		for (int i = 0; i < lines.Length; i++)
			lines[i] = FormatLine(lines[i]);

		return string.Join(Environment.NewLine, lines.TrimTrailingWhitespaceOnLines());
	}

	/// <summary>
	/// Formats one line: the spacing rules around <c>=</c> and <c>,</c>, collapsed spaces, and no trailing whitespace.
	/// </summary>
	/// <param name="line">The text of the line, without its line terminator.</param>
	/// <returns>The formatted line.</returns>
	public string FormatSingleLine(string line)
	{
		Refresh();

		return FormatLine(line).TrimEnd();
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
	/// <returns>The formatted output.</returns>
	public static string FormatCompilerOutput(string content)
	{
		string[] lines = content.Replace("\r", string.Empty).Split('\n');

		for (int i = 0; i < lines.Length; i++)
			lines[i] = RemoveSpacesBeforeEquals(lines[i]);

		return string.Join(Environment.NewLine, lines.TrimTrailingWhitespaceOnLines());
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
