#nullable enable

using Nickelony.Toolkit.Commands.Mcp;
using System;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.Hosting;

/// <summary>
/// The relay mode of the agent bridge (plan T7, section 7): started with <see cref="Flag"/>, the executable connects the standard input and
/// output of the agent that started it to the bridge of the running TombIDE and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// Keep this class, and the check in <c>Program.Main</c>, free of UI types: the runtime loads the types that a method names when it compiles
/// the method, so anything WPF or WinForms here would load the UI libraries before the relay connects.
/// </para>
/// <para>
/// The bridge itself is off by default (T7): the user turns it on in Options > Agent bridge. A relay started while it is off finds nobody listening, exits with
/// code 1 after a few seconds and says so on standard error.
/// </para>
/// </remarks>
internal static class AgentRelay
{
	/// <summary>
	/// The command line flag that starts the relay; it must match the flag that the agent snippets of the bridge name.
	/// </summary>
	public const string Flag = "--mcp-relay";

	/// <summary>
	/// Determines whether the command line asks for the relay mode.
	/// </summary>
	/// <param name="args">The command line arguments.</param>
	/// <returns><see langword="true"/> when an argument is <see cref="Flag"/> (ignoring case).</returns>
	public static bool IsRequested(string[] args)
	{
		foreach (string argument in args)
		{
			if (string.Equals(argument, Flag, StringComparison.OrdinalIgnoreCase))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Runs the relay until the agent closes its input.
	/// </summary>
	/// <returns><c>0</c> when the agent closed its input; <c>1</c> when the bridge could not be reached.</returns>
	/// <remarks>
	/// The entry point of a WPF or WinForms host is a synchronous STA method, so it blocks on the relay; no synchronization context exists
	/// yet and no window either, so nothing can deadlock.
	/// </remarks>
	public static int Run()
		=> CommandMcpRelay.RunAsync(AgentBridgeOptions.DefaultName).GetAwaiter().GetResult();
}
