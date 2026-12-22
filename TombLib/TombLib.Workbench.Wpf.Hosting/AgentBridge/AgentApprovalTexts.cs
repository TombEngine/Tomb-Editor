using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The texts of the approval question, which the studio replaces from its own string table.
/// </summary>
public sealed record AgentApprovalTexts
{
    /// <summary>
    /// The number of commands of a batch at which the question stops listing those that run without a question and counts the rest. The commands that need the approval are always listed
    /// (<see cref="AgentApprovalBatch.PickListed"/>).
    /// </summary>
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

        if (request.EffectText is { } effect)
            text.AppendLine(effect);

        text.AppendLine();
        text.Append("The client calls itself \"").Append(request.ClientName).AppendLine("\". That name is its own claim and no proof of who is asking.");

        return text.ToString();
    }

    // One question covers every command of a batch: it lists those that it is asked for first, each with its place in the batch, then the others, and counts those past the limit.
    private static string FormatEnglishBatch(AgentApprovalRequest request, AgentApprovalBatch batch)
    {
        var text = new StringBuilder();

        text.Append("An AI agent wants to run ").Append(batch.Commands.Count).AppendLine(" commands in this application as one change, which you can undo in one step.");

        if (batch.IsPreview)
            text.AppendLine("It is a preview: the changes are taken back once the commands ran.");

        text.AppendLine();

        if (!string.IsNullOrWhiteSpace(batch.Title))
            text.Append("Change: ").AppendLine(batch.Title);

        IReadOnlyList<AgentApprovalBatchCommand> listed = batch.PickListed(MaxListedBatchCommands);

        AppendCommands("These commands need your approval:", listed.Where(static command => command.NeedsApproval));
        AppendCommands("These commands run without a question:", listed.Where(static command => !command.NeedsApproval));

        if (batch.Commands.Count > listed.Count)
            text.Append("... and ").Append(batch.Commands.Count - listed.Count).AppendLine(" more.");

        text.AppendLine();
        text.Append("The client calls itself \"").Append(request.ClientName).AppendLine("\". That name is its own claim and no proof of who is asking.");

        return text.ToString();

        void AppendCommands(string heading, IEnumerable<AgentApprovalBatchCommand> commands)
        {
            foreach ((int index, AgentApprovalBatchCommand command) in commands.Index())
            {
                if (index == 0)
                    text.AppendLine(heading);

                text.Append(command.Position).Append(". ").Append(command.Title).Append(" (").Append(command.CommandId).Append(')');

                if (command.ArgumentsText is { } arguments)
                    text.Append(": ").Append(arguments);

                text.AppendLine();

                if (command.EffectText is { } effect)
                    text.AppendLine(effect);
            }
        }
    }
}
