using System.Text;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Reads the text of a command golden without the place of the notices of the undo stack. A command that the host runs is one undo step, recorded when the run ends, so its
/// <c>UndoStackChangedEvent</c> comes last; the legacy command raised it at each push, so it came first. The rest of the events keep their order, and a run that raised no notice stays different
/// from one that raised some.
/// </summary>
internal static class UndoNoticeNormalizer
{
    private const string Notice = "UndoStackChangedEvent";

    /// <summary>
    /// Takes the notices of the undo stack out of the events of a golden text, expands the counts of equal events and writes them again, and notes whether any notice was there.
    /// </summary>
    /// <param name="text">The text of a golden or of a report, with any line endings.</param>
    /// <returns>The text with LF line endings.</returns>
    public static string Normalize(string text)
    {
        var result = new StringBuilder();
        var events = new List<string>();
        bool anyNotice = false;
        bool inEvents = false;

        foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string line = raw.TrimEnd();

            if (inEvents && line.StartsWith("  ", StringComparison.Ordinal))
            {
                string name = line.Trim();
                int count = 1;
                int space = name.LastIndexOf(" x", StringComparison.Ordinal);

                if (space > 0 && int.TryParse(name.AsSpan(space + 2), out int parsed))
                {
                    count = parsed;
                    name = name[..space];
                }

                if (name.StartsWith(Notice, StringComparison.Ordinal))
                    anyNotice = true;
                else
                    events.AddRange(Enumerable.Repeat(name, count));

                continue;
            }

            if (inEvents)
            {
                Flush(result, events, anyNotice);
                inEvents = false;
            }

            result.Append(line).Append('\n');

            if (line.StartsWith("events:", StringComparison.Ordinal))
            {
                inEvents = true;
                events.Clear();
                anyNotice = false;
            }
        }

        if (inEvents)
            Flush(result, events, anyNotice);

        return result.ToString();
    }

    private static void Flush(StringBuilder result, List<string> events, bool anyNotice)
    {
        for (int i = 0; i < events.Count;)
        {
            int count = 1;

            while (i + count < events.Count && events[i + count] == events[i])
                count++;

            result.Append("  ").Append(events[i]).Append(count == 1 ? string.Empty : " x" + count).Append('\n');
            i += count;
        }

        result.Append("undo stack notices: ").Append(anyNotice ? "yes" : "no").Append('\n');
    }
}
