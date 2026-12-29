#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace TombLib.Utils;

/// <summary>
/// The kind of a token of a Lua script.
/// </summary>
internal enum LuaTokenKind
{
    Name,
    String,
    Punctuation,
    Other
}

/// <summary>
/// A token of a Lua script. For a string, <see cref="Start"/> and <see cref="End"/> are the places of the characters between the quotes, and <see cref="Quote"/> is the quote;
/// <see cref="Text"/> is the string with its escapes decoded.
/// </summary>
internal sealed record LuaToken(LuaTokenKind Kind, int Start, int End, string Text, char Quote = '\0');

/// <summary>
/// A scanner of Lua scripts that gives the names, strings, numbers and punctuation of a script and skips comments. It is not a parser: a script that is not valid Lua gives
/// the tokens that can be told apart.
/// </summary>
internal static class LuaScanner
{
    /// <summary>
    /// Splits a script into tokens.
    /// </summary>
    /// <param name="text">The script.</param>
    /// <returns>The tokens in order.</returns>
    public static List<LuaToken> Scan(string text)
    {
        var tokens = new List<LuaToken>();
        int position = 0;

        while (position < text.Length)
        {
            char character = text[position];

            if (char.IsWhiteSpace(character))
            {
                position++;
            }
            else if (character == '-' && position + 1 < text.Length && text[position + 1] == '-')
            {
                position = SkipComment(text, position);
            }
            else if (character is '"' or '\'')
            {
                tokens.Add(ReadString(text, ref position));
            }
            else if (character == '[' && LongBracketLevel(text, position) is { } level)
            {
                // A long string is one token without its text.
                int end = FindLongBracketEnd(text, position, level);

                tokens.Add(new LuaToken(LuaTokenKind.Other, position, end, string.Empty));
                position = end;
            }
            else if (char.IsLetter(character) || character == '_')
            {
                int start = position;

                while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_'))
                    position++;

                tokens.Add(new LuaToken(LuaTokenKind.Name, start, position, text[start..position]));
            }
            else if (char.IsDigit(character))
            {
                int start = position;

                while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '.'))
                    position++;

                tokens.Add(new LuaToken(LuaTokenKind.Other, start, position, text[start..position]));
            }
            else
            {
                tokens.Add(new LuaToken(LuaTokenKind.Punctuation, position, position + 1, character.ToString()));
                position++;
            }
        }

        return tokens;
    }

    /// <summary>
    /// Writes a value as the characters between the quotes of a Lua string.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="quote">The quote of the literal.</param>
    /// <returns>The escaped characters.</returns>
    public static string Escape(string value, char quote)
    {
        var builder = new StringBuilder(value.Length + 2);

        foreach (char character in value)
        {
            if (character == '\\' || character == quote)
                builder.Append('\\');

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static int SkipComment(string text, int position)
    {
        int after = position + 2;

        if (after < text.Length && text[after] == '[' && LongBracketLevel(text, after) is { } level)
            return FindLongBracketEnd(text, after, level);

        while (after < text.Length && text[after] != '\n')
            after++;

        return after;
    }

    // The level of a long bracket that opens at a position ([[ is level 0, [=[ is level 1), or null when it is no long bracket.
    private static int? LongBracketLevel(string text, int position)
    {
        int index = position + 1;
        int level = 0;

        while (index < text.Length && text[index] == '=')
        {
            level++;
            index++;
        }

        return index < text.Length && text[index] == '[' ? level : null;
    }

    private static int FindLongBracketEnd(string text, int position, int level)
    {
        string close = "]" + new string('=', level) + "]";
        int end = text.IndexOf(close, position + level + 2, StringComparison.Ordinal);

        return end < 0 ? text.Length : end + close.Length;
    }

    private static LuaToken ReadString(string text, ref int position)
    {
        char quote = text[position];
        int start = position + 1;
        int index = start;
        var builder = new StringBuilder();

        while (index < text.Length && text[index] != quote && text[index] != '\n')
        {
            if (text[index] == '\\' && index + 1 < text.Length)
            {
                char escaped = text[index + 1];

                builder.Append(escaped switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => escaped });
                index += 2;

                continue;
            }

            builder.Append(text[index]);
            index++;
        }

        int end = index;

        position = index < text.Length && text[index] == quote ? index + 1 : index;

        return new LuaToken(LuaTokenKind.String, start, end, builder.ToString(), quote);
    }
}
