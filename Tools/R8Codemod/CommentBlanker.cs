using System.Text;
using System.Text.RegularExpressions;

namespace R8Codemod;

/// <summary>
/// Blanks the comments of a XAML or C# file and keeps every offset and line break, so that a match found in the blanked text can be edited at
/// the same place of the original. It is the same scan as the host guard tests (<c>SourceScanner</c> of DarkUI.WPF.Tests), which count on the blanked text.
/// </summary>
internal static class CommentBlanker
{
    private const char Backslash = '\x5C';

    /// <summary>Blanks the comments of a XAML file.</summary>
    public static string Xaml(string text)
        => Regex.Replace(text, "<!--.*?-->", static match => Blank(match.Value), RegexOptions.Singleline);

    /// <summary>
    /// Blanks the comments of a C# file. Strings and characters are left alone, so a double slash inside a string is not taken for a comment.
    /// </summary>
    public static string CSharp(string text)
    {
        var result = new StringBuilder(text.Length);
        int i = 0;

        while (i < text.Length)
        {
            char c = text[i];

            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    result.Append(' ');
                    i++;
                }
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);

                end = end < 0 ? text.Length : end + 2;
                result.Append(Blank(text[i..end]));
                i = end;
            }
            else if (c == '"')
            {
                i = CopyString(text, i, result);
            }
            else if (c == '\'')
            {
                i = CopyCharacter(text, i, result);
            }
            else
            {
                result.Append(c);
                i++;
            }
        }

        return result.ToString();
    }

    private static int CopyString(string text, int start, StringBuilder result)
    {
        bool verbatim = start > 0 && (text[start - 1] == '@' || (start > 1 && text[start - 1] == '$' && text[start - 2] == '@') || (start > 1 && text[start - 1] == '@' && text[start - 2] == '$'));

        // A raw string literal opens with three quotes and closes with three.
        if (string.CompareOrdinal(text, start, "\"\"\"", 0, 3) == 0)
        {
            int close = text.IndexOf("\"\"\"", start + 3, StringComparison.Ordinal);

            close = close < 0 ? text.Length : close + 3;
            result.Append(text, start, close - start);

            return close;
        }

        int i = start + 1;

        result.Append('"');

        while (i < text.Length)
        {
            char c = text[i];

            result.Append(c);
            i++;

            if (!verbatim && c == Backslash && i < text.Length)
            {
                result.Append(text[i]);
                i++;
            }
            else if (c == '"')
            {
                if (verbatim && i < text.Length && text[i] == '"')
                {
                    result.Append('"');
                    i++;
                    continue;
                }

                break;
            }
            else if (c == '\n' && !verbatim)
            {
                break;
            }
        }

        return i;
    }

    private static int CopyCharacter(string text, int start, StringBuilder result)
    {
        int i = start + 1;

        result.Append('\'');

        while (i < text.Length && i < start + 8)
        {
            char c = text[i];

            result.Append(c);
            i++;

            if (c == Backslash && i < text.Length)
            {
                result.Append(text[i]);
                i++;
            }
            else if (c == '\'')
            {
                break;
            }
        }

        return i;
    }

    private static string Blank(string text)
        => string.Concat(text.Select(static c => c is '\n' or '\r' ? c : ' '));
}
