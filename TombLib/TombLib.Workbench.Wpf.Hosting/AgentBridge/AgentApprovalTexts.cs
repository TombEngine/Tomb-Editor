using System;
using System.Text;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The texts of the approval question, which the studio replaces from its own string table.
/// </summary>
public sealed record AgentApprovalTexts
{
    /// <summary>The most commands of a batch that the question lists; it counts the rest.</summary>
    public const int MaxListedBatchCommands = 20;

    /// <summary>Gets the title of the question.</summary>
    public string Caption { get; init; } = "Agent request";

    /// <summary>Gets the text of the button that allows this call only.</summary>
    public string AllowOnce { get; init; } = "Allow once";

    /// <summary>Gets the text of the button that allows the command until the agent disconnects.</summary>
    public string AllowForSession { get; init; } = "Allow for this session";

    /// <summary>Gets the text of the button that allows every listed command, without another question, until an agent connects or disconnects.</summary>
    public string AllowAll { get; init; } = "Allow all listed commands for this session";

    /// <summary>Gets the text of the button that refuses, which Enter and Escape answer.</summary>
    public string Refuse { get; init; } = "Refuse";

    /// <summary>Gets the function that writes the question for a request.</summary>
    public Func<AgentApprovalRequest, string> FormatMessage { get; init; } = FormatEnglish;

    private static string FormatEnglish(AgentApprovalRequest request)
    {
        if (request.Batch is { } batch)
            return FormatEnglishBatch(request, batch);

        var text = new StringBuilder();

        text.AppendLine("An AI agent wants to run a command in this application.");
        text.AppendLine();
        text.Append("Command: ").Append(request.Title).Append(" (").Append(request.CommandId).AppendLine(")");

        if (!string.IsNullOrWhiteSpace(request.Description))
            text.Append("What it does: ").AppendLine(request.Description);

        if (request.ArgumentsText is { } arguments)
            text.Append("Arguments: ").AppendLine(arguments);

        text.AppendLine();
        text.Append("The client calls itself \"").Append(request.ClientName).AppendLine("\". That name is its own claim and no proof of who is asking.");

        return text.ToString();
    }

    // One question covers every command of a batch, so it lists them in the order they run and counts those past the limit.
    private static string FormatEnglishBatch(AgentApprovalRequest request, AgentApprovalBatch batch)
    {
        var text = new StringBuilder();

        text.Append("An AI agent wants to run ").Append(batch.Commands.Count).AppendLine(" commands in this application as one change, which you can undo in one step.");

        if (batch.IsPreview)
            text.AppendLine("It is a preview: the changes are taken back once the commands ran. A file that a command saves stays saved.");

        text.AppendLine();

        if (!string.IsNullOrWhiteSpace(batch.Title))
            text.Append("Change: ").AppendLine(batch.Title);

        for (int i = 0; i < batch.Commands.Count && i < MaxListedBatchCommands; i++)
        {
            AgentApprovalBatchCommand command = batch.Commands[i];

            text.Append(i + 1).Append(". ").Append(command.Title).Append(" (").Append(command.CommandId).Append(')');

            if (command.ArgumentsText is { } arguments)
                text.Append(": ").Append(arguments);

            text.AppendLine();
        }

        if (batch.Commands.Count > MaxListedBatchCommands)
            text.Append("... and ").Append(batch.Commands.Count - MaxListedBatchCommands).AppendLine(" more.");

        text.AppendLine();
        text.Append("The client calls itself \"").Append(request.ClientName).AppendLine("\". That name is its own claim and no proof of who is asking.");

        return text.ToString();
    }
}
