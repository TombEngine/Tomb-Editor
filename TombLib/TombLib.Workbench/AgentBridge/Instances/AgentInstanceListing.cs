namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// Where a bridge enters itself in the list of the running instances while it serves, so that the relay of an agent finds it (<see cref="AgentBridgeOptions.Listing"/>).
/// </summary>
/// <param name="Registry">The list of the running instances of the suite.</param>
/// <param name="ToolId">The id of the tool that the bridge serves (<see cref="AgentTool.Id"/>).</param>
public sealed record AgentInstanceListing(AgentInstanceRegistry Registry, string ToolId);
