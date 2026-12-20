using Nickelony.Toolkit.Commands.Mcp;
using System;
using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The relay mode of the agent bridge: started with <see cref="AgentBridgeOptions.DefaultRelayArgument"/>, the executable connects the standard input and output of the agent that started
/// it to the bridge of the running application and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// The entry point of the application checks for the relay before anything else, and runs it from a method of its own that names no UI type: the runtime loads the types that a method
/// names when it compiles the method, so a WPF or WinForms type there (or in <c>Main</c>) would load the UI libraries before the relay connects.
/// </para>
/// <para>
/// The bridge itself is off by default: the user turns it on for each tool in its options or in its menu. A relay that is started while it is off finds nobody listening, exits with code 1 after a few seconds
/// and says so on standard error.
/// </para>
/// </remarks>
public static class AgentBridgeRelay
{
    /// <summary>
    /// Determines whether the command line asks for the relay mode.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns><see langword="true"/> when an argument is <see cref="AgentBridgeOptions.DefaultRelayArgument"/> (ignoring case).</returns>
    public static bool IsRequested(IReadOnlyList<string> args)
    {
        foreach (string argument in args)
        {
            if (string.Equals(argument, AgentBridgeOptions.DefaultRelayArgument, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Runs the relay until the agent closes its input.
    /// </summary>
    /// <param name="bridgeName">The name of the bridge to connect to, as the application gave it to its <see cref="AgentBridgeHost"/>.</param>
    /// <returns><c>0</c> when the agent closed its input; <c>1</c> when the bridge could not be reached.</returns>
    /// <remarks>
    /// The entry point of a desktop host is a synchronous STA method, so it blocks on the relay; no synchronization context exists yet and no window either, so nothing can deadlock.
    /// </remarks>
    public static int Run(string bridgeName = AgentBridgeOptions.DefaultName)
        => CommandMcpRelay.RunAsync(bridgeName).GetAwaiter().GetResult();
}
