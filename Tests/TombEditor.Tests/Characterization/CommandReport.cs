using System.Text;
using TestSupport;
using TombEditor.Commands;

namespace TombEditor.Tests.Characterization;

/// <summary>Writes the golden text of what a command did.</summary>
internal static class CommandReport
{
    /// <summary>Creates the text of a golden from the measurements of a command.</summary>
    /// <param name="execution">What was measured.</param>
    public static string Create(CommandExecution execution)
    {
        List<string> difference = LineDiff.Compare(execution.DumpBefore, execution.DumpAfter);
        CommandObj command = execution.Command;
        var text = new StringBuilder();

        text.AppendLine("command: " + command.Name);
        text.AppendLine("friendly name: " + command.FriendlyName);
        text.AppendLine("type: " + command.Type);
        text.AppendLine("case: " + (execution.Case.Name.Length == 0 ? "(primary)" : execution.Case.Name));
        text.AppendLine("selection: " + execution.Case.Selection.Describe());

        if (CommandRunner.SilentOwnerCommands.Contains(command.Name))
            text.AppendLine("note: the command runs with no window owner, so its confirmation is skipped (silent mode); the golden is the effect of a confirmed Yes");

        text.AppendLine();
        text.AppendLine("outcome: " + (execution.Exception is { } exception ? "threw " + CommandRunner.DescribeException(exception) : "completed"));
        text.AppendLine("level: " + (difference.Count == 0 ? "unchanged" : "changed, " + difference.Count + " lines differ from the fixture"));
        AppendSection(text, "messages", execution.Messages);
        AppendEvents(text, execution.Events);
        AppendSection(text, "configuration changes", execution.ConfigurationChanges);
        text.AppendLine("editor before: " + execution.EditorBefore);
        text.AppendLine("editor after: " + execution.EditorAfter);

        if (difference.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("level difference (- fixture, + after the command):");

            foreach (string line in difference)
                text.AppendLine(line);
        }

        return text.ToString();
    }

    private static void AppendSection(StringBuilder text, string title, IReadOnlyList<string> lines)
    {
        text.AppendLine(title + ": " + (lines.Count == 0 ? "none" : string.Empty));

        foreach (string line in lines)
            text.AppendLine("  " + line);
    }

    // Consecutive equal events are written once with their count.
    private static void AppendEvents(StringBuilder text, IReadOnlyList<string> events)
    {
        var lines = new List<string>();

        for (int i = 0; i < events.Count;)
        {
            int count = 1;

            while (i + count < events.Count && events[i + count] == events[i])
                count++;

            lines.Add(count == 1 ? events[i] : events[i] + " x" + count);
            i += count;
        }

        AppendSection(text, "events", lines);
    }
}
