#nullable enable

using System.Text;

namespace TombEditor.Controls.Panel3D;

/// <summary>Puts the text of a label into shape.</summary>
internal static class LabelText
{
    /// <summary>Breaks the lines of a text that are too long, between two words.</summary>
    /// <param name="text">The text.</param>
    /// <param name="longest">The most characters of a line. A word that is longer stays whole.</param>
    /// <returns>The text with more lines.</returns>
    public static string BreakLines(string text, int longest)
    {
        var broken = new StringBuilder(text.Length + 8);

        foreach (string line in text.Split('\n'))
        {
            if (broken.Length > 0)
                broken.Append('\n');

            int length = 0;

            foreach (string word in line.Split(' '))
            {
                if (length > 0)
                {
                    bool fits = length + 1 + word.Length <= longest;

                    broken.Append(fits ? ' ' : '\n');
                    length = fits ? length + 1 : 0;
                }

                broken.Append(word);
                length += word.Length;
            }
        }

        return broken.ToString();
    }
}
