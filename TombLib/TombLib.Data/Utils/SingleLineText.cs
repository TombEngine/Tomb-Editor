#nullable enable

using System;
using System.Globalization;

namespace TombLib.Utils;

/// <summary>Makes a text of the user fit into a field of one line.</summary>
public static class SingleLineText
{
    /// <summary>Puts a text on one line and cuts it to a length.</summary>
    /// <param name="text">The text. Each run of line breaks and tabs in it becomes a space.</param>
    /// <param name="maxLength">The length that the text has at most, as <see cref="string.Length"/> counts it. Only whole characters stay: a letter keeps its accents, and an emoji of several parts is kept or dropped as a whole.</param>
    /// <returns>The text, without spaces at its end where it was cut.</returns>
    public static string Fit(string text, int maxLength)
    {
        string line = string.Join(' ', text.Split(['\r', '\n', '\t', '\v', '\f', '\u0085', '\u2028', '\u2029'], StringSplitOptions.RemoveEmptyEntries));

        if (line.Length <= maxLength)
            return line;

        int length = 0;

        while (length + StringInfo.GetNextTextElementLength(line, length) is var next && next <= maxLength)
            length = next;

        return line[..length].TrimEnd();
    }
}
