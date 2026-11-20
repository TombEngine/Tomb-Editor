using Nickelony.CodeKit.Editor.Indentation;
using System;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Editing;

/// <summary>
/// Computes Lua-specific newline indentation.
/// </summary>
internal sealed class LuaIndentationStrategy : IIndentationPolicy
{
	/// <summary>
	/// Gets the shared policy instance.
	/// </summary>
	public static LuaIndentationStrategy Instance { get; } = new();

	private LuaIndentationStrategy() { }

	/// <inheritdoc/>
	public EnterAction GetEnterAction(in IndentationRequest request)
	{
		if (!request.UseSmartIndent)
			return EnterAction.None;

		bool increases = ShouldIncreaseIndentAfterLine(request.PreviousLineText);
		bool dedents = StartsWithDedentToken(request.CurrentLineText);

		// A break between an opener and its closer, as in `if x then|end`, opens an indented line for the body and moves the
		// closer to a further line at the indentation of the opener.
		if (increases && dedents)
			return EnterAction.IndentOutdent;

		if (increases)
			return EnterAction.Indent;

		return dedents ? EnterAction.Outdent : EnterAction.None;
	}

	/// <summary>
	/// Builds the text that should be inserted when Enter is pressed inside Lua code.
	/// </summary>
	/// <param name="context">The enter-insertion inputs.</param>
	/// <returns>The text to insert and the resulting caret position.</returns>
	public EnterInsertionResult BuildEnterInsertion(in EnterInsertionContext context)
	{
		string newLineText = string.IsNullOrEmpty(context.NewLineText) ? Environment.NewLine : context.NewLineText;

		string nextLineIndentation = context.CurrentLineIndentation;

		if (context.UseSmartIndent && ShouldIncreaseIndentAfterLine(context.LineTextBeforeCaret))
			nextLineIndentation += context.IndentationUnit;

		bool shouldSplitBeforeDedent = context.UseSmartIndent
			&& nextLineIndentation.Length > context.CurrentLineIndentation.Length
			&& StartsWithDedentToken(context.LineTextAfterCaret);

		if (!shouldSplitBeforeDedent)
		{
			string text = newLineText + nextLineIndentation;
			return new EnterInsertionResult(text, text.Length, 0);
		}

		string splitText = newLineText + nextLineIndentation + newLineText + context.CurrentLineIndentation;
		return new EnterInsertionResult(
			splitText,
			newLineText.Length + nextLineIndentation.Length,
			LuaIndentationText.GetLeadingWhitespaceLength(context.LineTextAfterCaret));
	}

	private static bool ShouldIncreaseIndentAfterLine(string lineText)
		=> ShouldIncreaseIndentAfterCode(LuaLineParser.ExtractCodeText(lineText).Trim());

	private static bool ShouldIncreaseIndentAfterCode(string codeText)
	{
		if (string.IsNullOrEmpty(codeText))
			return false;

		if (StartsWithWord(codeText, "repeat")
			|| StartsWithWord(codeText, "else")
			|| StartsWithWord(codeText, "elseif")
			|| EndsWithWord(codeText, "then")
			|| EndsWithWord(codeText, "do")
			|| ContainsWord(codeText, "function"))
		{
			return true;
		}

		return HasPositiveDelimiterBalance(codeText);
	}

	private static bool StartsWithDedentToken(string lineText)
	{
		string codeText = LuaLineParser.ExtractCodeText(lineText).TrimStart();

		if (string.IsNullOrEmpty(codeText))
			return false;

		return StartsWithWord(codeText, "end")
			|| StartsWithWord(codeText, "until")
			|| StartsWithWord(codeText, "else")
			|| StartsWithWord(codeText, "elseif")
			|| StartsWithClosingDelimiter(codeText[0]);
	}

	private static bool HasPositiveDelimiterBalance(string codeText)
	{
		int balance = 0;

		foreach (char character in codeText)
		{
			balance += character switch
			{
				'(' or '{' or '[' => 1,
				')' or '}' or ']' => -1,
				_ => 0
			};
		}

		return balance > 0;
	}

	private static bool StartsWithClosingDelimiter(char character)
		=> character is ')' or '}' or ']';

	private static bool StartsWithWord(string text, string word)
	{
		return text.StartsWith(word, StringComparison.Ordinal)
			&& (text.Length == word.Length || !LuaLineParser.IsIdentifierCharacter(text[word.Length]));
	}

	private static bool EndsWithWord(string text, string word)
	{
		if (!text.EndsWith(word, StringComparison.Ordinal))
			return false;

		int wordStart = text.Length - word.Length;
		return wordStart == 0 || !LuaLineParser.IsIdentifierCharacter(text[wordStart - 1]);
	}

	private static bool ContainsWord(string text, string word)
	{
		int searchIndex = 0;

		while (searchIndex < text.Length)
		{
			int wordIndex = text.IndexOf(word, searchIndex, StringComparison.Ordinal);

			if (wordIndex < 0)
				return false;

			bool hasLeadingBoundary = wordIndex == 0 || !LuaLineParser.IsIdentifierCharacter(text[wordIndex - 1]);
			int wordEnd = wordIndex + word.Length;
			bool hasTrailingBoundary = wordEnd == text.Length || !LuaLineParser.IsIdentifierCharacter(text[wordEnd]);

			if (hasLeadingBoundary && hasTrailingBoundary)
				return true;

			searchIndex = wordIndex + word.Length;
		}

		return false;
	}
}
