using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// One command that the user can allow to an agent, with what the Options window shows of it.
/// </summary>
/// <param name="CommandId">The id of the command.</param>
/// <param name="Kind">The kind of the command: a query reads only, an action changes something.</param>
/// <param name="Title">The title of the command, or its id when it has none.</param>
/// <param name="Description">What the command does, or <see langword="null"/> when it has no description.</param>
/// <param name="IsRecommended">
/// Whether the command is allowed when the user made no choice of their own: every query, and every action that the user reviews or can undo. A command that writes files or
/// cannot be undone starts off.
/// </param>
public sealed record AgentPermission(string CommandId, CommandKind Kind, string Title, string? Description, bool IsRecommended);
