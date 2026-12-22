using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The batch that an approval question covers: every command that an agent asked to run as one change, which the user undoes in one step and which is kept whole or not at all.
/// </summary>
/// <param name="Title">The title that the agent gave the batch, which names its undo step, or <see langword="null"/> when it gave none.</param>
/// <param name="IsPreview">
/// <see langword="true"/> when the batch is a preview: its changes are taken back once every command ran. A change outside the undo history, such as a saved file, stays.
/// </param>
/// <param name="Commands">The commands of the batch, in the order they run.</param>
public sealed record AgentApprovalBatch(string? Title, bool IsPreview, IReadOnlyList<AgentApprovalBatchCommand> Commands);

/// <summary>One command of a batch that an approval question covers.</summary>
/// <param name="CommandId">The id of the command.</param>
/// <param name="Title">The title of the command, or its id when it has none.</param>
/// <param name="ArgumentsText">The arguments of the command as JSON text, shortened, or <see langword="null"/> when it has none.</param>
public sealed record AgentApprovalBatchCommand(string CommandId, string Title, string? ArgumentsText);
