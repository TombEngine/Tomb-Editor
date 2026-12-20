using System;
using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.Agent;

/// <summary>
/// The names of the two agent bridges of TombIDE and the choice between them on the command line of the relay. <c>TombIDE.exe --mcp-relay</c> connects an agent to the bridge of the studio
/// (the scripts of the open project), <c>TombIDE.exe --mcp-relay projects</c> to the bridge of the shell (the projects, the levels, the plugins, the builds and the game).
/// </summary>
/// <remarks>
/// The entry point calls this before any window exists, so the class names no type of WPF or of the shell: only strings.
/// </remarks>
internal static class ProjectAgentRelay
{
	/// <summary>The name of the bridge of the shell, which the pipe name derives from: the id of its entry in the agent settings of the suite.</summary>
	public const string BridgeName = AgentTools.TombIdeProjectsId;

	/// <summary>The argument after the relay switch that selects the bridge of the shell.</summary>
	public const string Argument = AgentTools.TombIdeProjectsRelayArgument;

	/// <summary>Gets the arguments that start the executable as the relay of the bridge of the shell, which the setup text of an agent names.</summary>
	public static IReadOnlyList<string> RelayArguments => AgentTools.TombIdeProjects.RelayArguments;

	/// <summary>
	/// Picks the bridge that a relay connects to.
	/// </summary>
	/// <param name="args">The command line, which asks for the relay.</param>
	/// <returns><see cref="BridgeName"/> when an argument is <see cref="Argument"/> (ignoring case); otherwise the name of the bridge of the studio.</returns>
	public static string SelectBridge(IReadOnlyList<string> args)
	{
		foreach (string argument in args)
		{
			if (string.Equals(argument, Argument, StringComparison.OrdinalIgnoreCase))
				return BridgeName;
		}

		return AgentBridgeOptions.DefaultName;
	}
}
