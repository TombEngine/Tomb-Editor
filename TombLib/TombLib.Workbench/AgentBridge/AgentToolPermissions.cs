namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// A tool of the suite that the running program serves, with the commands an agent can reach through its bridge. The AI agents page lists the commands of these tools only,
/// because only the program that registers a command knows it.
/// </summary>
/// <param name="Tool">The tool.</param>
/// <param name="Permissions">The commands of the tool, with their recommendations.</param>
public sealed record AgentToolPermissions(AgentTool Tool, AgentPermissionSet Permissions);
