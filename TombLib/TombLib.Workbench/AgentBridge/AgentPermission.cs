using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// One command that an agent can reach, with what the Options window shows of it.
/// </summary>
/// <param name="CommandId">The id of the command.</param>
/// <param name="Kind">The kind of the command: a query reads only, an action changes something.</param>
/// <param name="Title">The title of the command, or its id when it has none.</param>
/// <param name="Description">What the command does, or <see langword="null"/> when it has no description.</param>
/// <param name="IsRecommended">
/// Whether Auto runs the command without asking when the user made no choice of their own: every query, and every action that the user reviews or can undo. A command that
/// saves the user's work or cannot be undone asks. A command that only Full control reaches is never recommended.
/// </param>
/// <param name="IsFullControlOnly">
/// Whether only Full control reaches the command, such as undo and redo of any step, the user's included: in Auto and in Ask before every edit an agent does not see it and
/// cannot run it, and "Customize what Auto allows" does not list it.
/// </param>
public sealed record AgentPermission(string CommandId, CommandKind Kind, string Title, string? Description, bool IsRecommended, bool IsFullControlOnly = false);
