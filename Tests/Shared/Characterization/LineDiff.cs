using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TestSupport;

/// <summary>A line based difference of two texts, without context lines.</summary>
public static class LineDiff
{
    /// <summary>Gets the lines that were removed (<c>- </c>) and added (<c>+ </c>) from one text to the other, in text order.</summary>
    /// <param name="before">The first text.</param>
    /// <param name="after">The second text.</param>
    public static List<string> Compare(string before, string after)
    {
        string[] first = Split(before);
        string[] second = Split(after);

        int start = 0;

        while (start < first.Length && start < second.Length && first[start] == second[start])
            start++;

        int endFirst = first.Length;
        int endSecond = second.Length;

        while (endFirst > start && endSecond > start && first[endFirst - 1] == second[endSecond - 1])
        {
            endFirst--;
            endSecond--;
        }

        int firstCount = endFirst - start;
        int secondCount = endSecond - start;
        var lengths = new int[firstCount + 1, secondCount + 1];

        for (int i = firstCount - 1; i >= 0; i--)
        {
            for (int j = secondCount - 1; j >= 0; j--)
            {
                lengths[i, j] = first[start + i] == second[start + j]
                    ? lengths[i + 1, j + 1] + 1
                    : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        var result = new List<string>();
        int a = 0;
        int b = 0;

        while (a < firstCount || b < secondCount)
        {
            if (a < firstCount && b < secondCount && first[start + a] == second[start + b])
            {
                a++;
                b++;
            }
            else if (a < firstCount && (b == secondCount || lengths[a + 1, b] >= lengths[a, b + 1]))
            {
                // A removed line comes before the added line that replaces it.
                result.Add("- " + first[start + a]);
                a++;
            }
            else
            {
                result.Add("+ " + second[start + b]);
                b++;
            }
        }

        return result;
    }

    /// <summary>Describes the difference of two texts for a failure message, in at most 40 lines.</summary>
    public static string Describe(string expected, string actual)
    {
        List<string> lines = Compare(expected, actual);
        var text = new StringBuilder();

        foreach (string line in lines.Take(40))
            text.Append(line).Append(Environment.NewLine);

        if (lines.Count > 40)
            text.Append("... and ").Append(lines.Count - 40).Append(" more lines").Append(Environment.NewLine);

        return text.ToString().TrimEnd();
    }

    private static string[] Split(string text)
        => text.Length == 0 ? [] : text.TrimEnd('\n').Split('\n');
}
