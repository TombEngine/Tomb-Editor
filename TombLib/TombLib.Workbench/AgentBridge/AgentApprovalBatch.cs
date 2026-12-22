using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The batch that an approval question covers: every command that an agent asked to run as one change, which the user undoes in one step and which is kept whole or not at all.
/// </summary>
/// <param name="Title">The title that the agent gave the batch, which names its undo step, or <see langword="null"/> when it gave none.</param>
/// <param name="IsPreview">
/// <see langword="true"/> when the batch is a preview: its changes are taken back once every command ran.
/// </param>
/// <param name="Commands">The commands of the batch, in the order they run.</param>
/// <remarks>The bridge refuses a batch that holds a command that cannot be undone before it asks, so the question can say that one undo step takes the whole batch back.</remarks>
public sealed record AgentApprovalBatch(string? Title, bool IsPreview, IReadOnlyList<AgentApprovalBatchCommand> Commands)
{
    /// <summary>
    /// Picks the commands that a question lists: every command that needs the approval, however many there are, and then the others while the list is shorter than a limit.
    /// </summary>
    /// <param name="limit">The number of commands at which the others end.</param>
    /// <returns>The commands to list, those that need the approval first; each group is in the order the commands run (<see cref="AgentApprovalBatchCommand.Position"/>).</returns>
    public IReadOnlyList<AgentApprovalBatchCommand> PickListed(int limit)
    {
        AgentApprovalBatchCommand[] asking = [.. Commands.Where(static command => command.NeedsApproval)];

        return [.. asking, .. Commands.Where(static command => !command.NeedsApproval).Take(Math.Max(0, limit - asking.Length))];
    }
}

/// <summary>One command of a batch that an approval question covers.</summary>
/// <param name="Position">The place of the command in the batch, counted from one.</param>
/// <param name="CommandId">The id of the command.</param>
/// <param name="Title">The title of the command, or its id when it has none.</param>
/// <param name="ArgumentsText">The arguments of the command as JSON text, shortened, or <see langword="null"/> when it has none.</param>
/// <param name="NeedsApproval"><see langword="true"/> when the mode asks about the command, so it is why the question is shown; <see langword="false"/> when it would run without a question.</param>
/// <param name="EffectText">What the command would do now that its arguments do not say (<see cref="AgentCallEffect.Text"/>), or <see langword="null"/> for nothing.</param>
public sealed record AgentApprovalBatchCommand(int Position, string CommandId, string Title, string? ArgumentsText, bool NeedsApproval, string? EffectText = null);
