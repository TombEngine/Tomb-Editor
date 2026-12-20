using System;
using System.Text;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// The texts of the approval question, which the studio replaces from its own string table.
/// </summary>
public sealed record AgentApprovalTexts
{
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
}
