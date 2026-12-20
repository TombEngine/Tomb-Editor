#nullable enable

using System;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// The relay mode of the agent bridge: an agent starts <c>TombEditor.exe --mcp-relay</c>, which connects the agent to a running window of the editor (the agent picks one when several run) and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// The entry point calls <see cref="TryRun"/> before it touches the configuration, the container, the single-instance mutex or any check of the other instances, so a relay never takes the
/// mutex that tells a second editor to hand its file to the first. This class names no UI type. The Velopack hook and the copy of the settings of an earlier version run before the relay,
/// in that order; the copy is a side effect of starting in relay mode.
/// </para>
/// <para>
/// The relay argument must be the first argument. <see cref="AgentBridgeRelay.IsRequested"/> accepts it anywhere in the command line, so a file name or a later switch that happens to be
/// <c>--mcp-relay</c> would start the relay; this class asks it about the first argument only.
/// </para>
/// </remarks>
public static class TombEditorAgentRelay
{
    /// <summary>Runs the relay when the command line asks for it.</summary>
    /// <param name="args">The command line.</param>
    /// <returns><see langword="true"/> when the relay ran, so the entry point ends; the exit code of the process is set.</returns>
    public static bool TryRun(string[] args)
    {
        if (args.Length == 0 || !AgentBridgeRelay.IsRequested([args[0]]))
            return false;

        Environment.ExitCode = AgentBridgeRelay.Run(AgentTools.TombEditor, SuiteUserData.AgentSettingsFile);

        return true;
    }
}
