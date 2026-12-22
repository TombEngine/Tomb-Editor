using System;
using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The bridges that the host of the studio serves beside the studio's own, with their commands: the AI agents page of the studio lists those commands too, because the user sets them
/// in the Options window of TombIDE. TombIDE gives the bridge of its shell (the projects); a studio that stands alone gives none.
/// </summary>
/// <param name="tools">Reads the tools and their commands when the page is made, once the host has registered its commands.</param>
public sealed class HostAgentTools(Func<IReadOnlyList<AgentToolPermissions>> tools)
{
	/// <summary>Gets the value for a host that serves no bridge of its own.</summary>
	public static HostAgentTools None { get; } = new(static () => []);

	/// <summary>Gets the tools that the host serves, each with the commands an agent can reach through it.</summary>
	public IReadOnlyList<AgentToolPermissions> Tools => tools();
}
