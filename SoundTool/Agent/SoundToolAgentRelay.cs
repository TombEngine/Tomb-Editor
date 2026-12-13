#nullable enable

using System;
using TombLib.Workbench.AgentBridge;

namespace SoundTool.Agent;

/// <summary>
/// The relay mode of the agent bridge: an agent starts <c>SoundTool.exe --mcp-relay</c>, which connects the agent to the running program and creates no window.
/// </summary>
/// <remarks>
/// The entry point calls <see cref="TryRun"/> before it touches any UI. This class names no UI type, so the runtime loads no UI library to run the relay.
/// </remarks>
public static class SoundToolAgentRelay
{
    /// <summary>Runs the relay when the command line asks for it.</summary>
    /// <param name="args">The command line.</param>
    /// <returns><see langword="true"/> when the relay ran, so the entry point ends; the exit code of the process is set.</returns>
    public static bool TryRun(string[] args)
    {
        if (!AgentBridgeRelay.IsRequested(args))
            return false;

        Environment.ExitCode = AgentBridgeRelay.Run(SoundToolAgentRules.BridgeName);

        return true;
    }
}
