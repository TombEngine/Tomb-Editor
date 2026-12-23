using System;
using System.Collections.Generic;
using System.IO;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The relay mode of the agent bridge: started with <see cref="AgentBridgeOptions.DefaultRelayArgument"/>, the executable connects the standard input and output of the agent that started
/// it to the bridge of a running instance of its tool and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// The entry point of the application checks for the relay before anything else, and runs it from a method of its own that names no UI type: the runtime loads the types that a method
/// names when it compiles the method, so a WPF type there (or in <c>Main</c>) would load the UI libraries before the relay connects.
/// </para>
/// <para>
/// Each running window of a tool serves a bridge of its own, and the relay finds them in the list of the running instances beside the agent settings file of the suite
/// (<see cref="AgentInstanceRelay"/>): it connects to the only one by itself, and the agent lists them and picks one when several run. The bridge itself is off by default: the user
/// turns it on for each tool in its options or in its menu. A relay that finds no instance stays and tells the agent so at each call, until the agent picks one that the user started.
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
    /// Runs the relay of a tool when the first argument of the command line is <see cref="AgentBridgeOptions.DefaultRelayArgument"/> (ignoring case), and sets the exit code of the
    /// process.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <param name="tool">The tool whose running instances the relay connects to.</param>
    /// <param name="agentSettingsFile">The agent settings file of the suite, beside which the list of the running instances is kept.</param>
    /// <returns><see langword="true"/> when the relay ran, so the entry point ends.</returns>
    /// <remarks>
    /// Only the first argument counts, unlike <see cref="IsRequested"/>: a file name or a later switch that happens to be the relay argument opens the program as usual. The entry point of
    /// Tomb Editor, WadTool and SoundTool calls it after the Velopack hook and the copy of the settings of an earlier version, which are a side effect of starting in relay mode, and
    /// before it opens its settings, builds the container or checks the other instances.
    /// </remarks>
    public static bool TryRun(IReadOnlyList<string> args, AgentTool tool, string agentSettingsFile)
    {
        if (args.Count == 0 || !string.Equals(args[0], AgentBridgeOptions.DefaultRelayArgument, StringComparison.OrdinalIgnoreCase))
            return false;

        Environment.ExitCode = Run(tool, agentSettingsFile);

        return true;
    }

    /// <summary>
    /// Runs the relay of a tool until the agent closes its input.
    /// </summary>
    /// <param name="tool">The tool whose running instances the relay connects to.</param>
    /// <param name="agentSettingsFile">The agent settings file of the suite, beside which the list of the running instances is kept (<see cref="AgentInstanceRegistry.BesideSettingsFile"/>).</param>
    /// <returns><c>0</c> when the agent closed its input.</returns>
    /// <remarks>
    /// The entry point of a desktop host is a synchronous STA method, so it blocks on the relay; no synchronization context exists yet and no window either, so nothing can deadlock.
    /// </remarks>
    public static int Run(AgentTool tool, string agentSettingsFile)
    {
        AgentInstanceRelay relay = AgentInstanceRelay.Create(tool, AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), Console.Error);

        using Stream input = Console.OpenStandardInput();
        using Stream output = Console.OpenStandardOutput();

        return relay.RunAsync(input, output).GetAwaiter().GetResult();
    }
}
