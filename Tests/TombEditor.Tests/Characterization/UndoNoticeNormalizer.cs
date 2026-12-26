using System.Text;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Reads the text of a command golden without the place and the number of the notices of the undo stack. A command that the host runs is one undo step, recorded when the run ends, so its
/// <c>UndoStackChangedEvent</c> comes last and once; the interactive command raised it at each push, so it came first and as often as it pushed. The rest of the events keep their order, and the
/// payload of the last notice stays (what the Undo and Redo items of the menu see), so a run that raised no notice or a notice with other flags stays different.
/// The goldens are not changed: both the golden and the text of the host run are read through this class.
/// </summary>
internal static class UndoNoticeNormalizer
{
    private const string Notice = "UndoStackChangedEvent";

    /// <summary>
    /// Takes the notices of the undo stack out of the events of a golden text, expands the counts of equal events and writes them again, and notes the payload of the last notice.
    /// </summary>
    /// <param name="text">The text of a golden or of a report, with any line endings.</param>
    /// <returns>The text with LF line endings.</returns>
    public static string Normalize(string text)
    {
        var result = new StringBuilder();
        var events = new List<string>();
        string? lastNotice = null;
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
                    lastNotice = name[Notice.Length..].Trim();
                else
                    events.AddRange(Enumerable.Repeat(name, count));

                continue;
            }

            if (inEvents)
            {
                Flush(result, events, lastNotice);
                inEvents = false;
            }

            result.Append(line).Append('\n');

            if (line.StartsWith("events:", StringComparison.Ordinal))
            {
                inEvents = true;
                events.Clear();
                lastNotice = null;
            }
        }

        if (inEvents)
            Flush(result, events, lastNotice);

        return result.ToString();
    }

    /// <summary>
    /// Counts the notices of the undo stack in the events of a text, expanding the counts of equal events.
    /// </summary>
    /// <param name="text">The text of a golden or of a report.</param>
    /// <returns>The number of notices.</returns>
    public static int CountNotices(string text)
    {
        int count = 0;

        foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string line = raw.Trim();

            if (!raw.StartsWith("  ", StringComparison.Ordinal) || !line.StartsWith(Notice, StringComparison.Ordinal))
                continue;

            int space = line.LastIndexOf(" x", StringComparison.Ordinal);

            count += space > 0 && int.TryParse(line.AsSpan(space + 2), out int parsed) ? parsed : 1;
        }

        return count;
    }

    private static void Flush(StringBuilder result, List<string> events, string? lastNotice)
    {
        for (int i = 0; i < events.Count;)
        {
            int count = 1;

            while (i + count < events.Count && events[i + count] == events[i])
                count++;

            result.Append("  ").Append(events[i]).Append(count == 1 ? string.Empty : " x" + count).Append('\n');
            i += count;
        }

        result.Append("undo stack notices: ").Append(lastNotice is null ? "none" : "last " + lastNotice).Append('\n');
    }
}
