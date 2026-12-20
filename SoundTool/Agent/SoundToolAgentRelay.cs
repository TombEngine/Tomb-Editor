#nullable enable

using System;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

namespace SoundTool.Agent;

/// <summary>
/// The relay mode of the agent bridge: an agent starts <c>SoundTool.exe --mcp-relay</c>, which connects the agent to a running window of the program (the agent picks one when several run) and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// The entry point calls <see cref="TryRun"/> before it touches any UI. This class names no UI type, so the runtime loads no UI library to run the relay.
/// </para>
/// <para>
/// The relay argument must be the first argument. <see cref="AgentBridgeRelay.IsRequested"/> accepts it anywhere in the command line, so a file name or a later switch that happens to be
/// <c>--mcp-relay</c> would start the relay; this class asks it about the first argument only.
/// </para>
/// </remarks>
public static class SoundToolAgentRelay
{
    /// <summary>Runs the relay when the command line asks for it.</summary>
    /// <param name="args">The command line.</param>
    /// <returns><see langword="true"/> when the relay ran, so the entry point ends; the exit code of the process is set.</returns>
    public static bool TryRun(string[] args)
    {
        if (args.Length == 0 || !AgentBridgeRelay.IsRequested([args[0]]))
            return false;

        Environment.ExitCode = AgentBridgeRelay.Run(AgentTools.SoundTool, SuiteUserData.AgentSettingsFile);

        return true;
    }
}
