using System;
using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.Agent;

/// <summary>
/// The choice between the two agent bridges of TombIDE on the command line of the relay. <c>TombIDE.exe --mcp-relay</c> connects an agent to the bridge of a studio (the scripts of
/// one open project), <c>TombIDE.exe --mcp-relay projects</c> to the bridge of the shell (the projects, the levels, the plugins, the builds and the game).
/// </summary>
/// <remarks>
/// The entry point calls this before any window exists, so the class names no type of WPF or of the shell.
/// </remarks>
internal static class ProjectAgentRelay
{
	/// <summary>The argument after the relay switch that selects the bridge of the shell.</summary>
	public const string Argument = AgentTools.TombIdeProjectsRelayArgument;

	/// <summary>
	/// Picks the tool whose bridges a relay connects to.
	/// </summary>
	/// <param name="args">The command line, which asks for the relay.</param>
	/// <returns><see cref="AgentTools.TombIdeProjects"/> when an argument is <see cref="Argument"/> (ignoring case); otherwise <see cref="AgentTools.TombIde"/>, the studios.</returns>
	public static AgentTool SelectTool(IReadOnlyList<string> args)
	{
		foreach (string argument in args)
		{
			if (string.Equals(argument, Argument, StringComparison.OrdinalIgnoreCase))
				return AgentTools.TombIdeProjects;
		}

		return AgentTools.TombIde;
	}
}
