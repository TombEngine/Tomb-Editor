using System;
using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// One tool of the suite that can serve an AI agent through its agent bridge.
/// </summary>
/// <param name="Id">
/// The id of the tool: its key in the suite settings file of the agents, the name of its bridge (the pipe and the relay derive from it) and the name of its entry in the
/// configuration of an agent.
/// </param>
/// <param name="DisplayName">The name of the tool for the user; a product name, which is not translated.</param>
/// <param name="ExecutableName">The file name of the executable in the folder of the suite, which an agent starts with the relay argument.</param>
/// <param name="IsAvailable">
/// Whether the tool starts its bridge from the switch yet. The switch of a tool that does not is shown and kept, but cannot be turned on, and the tool is left out of the
/// setup of the agents, because its executable would open a window instead of relaying.
/// </param>
public sealed record AgentTool(string Id, string DisplayName, string ExecutableName, bool IsAvailable)
{
    /// <summary>Gets the name of the bridge of the tool, which is its id.</summary>
    public string BridgeName => Id;
}

/// <summary>
/// The tools of the suite that have an agent bridge, in the order the AI agents page lists them.
/// </summary>
public static class AgentTools
{
    /// <summary>The id of Tomb Editor.</summary>
    public const string TombEditorId = "tombeditor";

    /// <summary>The id of WadTool.</summary>
    public const string WadToolId = "wadtool";

    /// <summary>The id of SoundTool.</summary>
    public const string SoundToolId = "soundtool";

    /// <summary>The id of TombIDE.</summary>
    public const string TombIdeId = AgentBridgeOptions.DefaultName;

    /// <summary>Gets Tomb Editor, which has its switch but does not start a bridge yet.</summary>
    public static AgentTool TombEditor { get; } = new(TombEditorId, "Tomb Editor", "TombEditor.exe", IsAvailable: false);

    /// <summary>Gets WadTool.</summary>
    public static AgentTool WadTool { get; } = new(WadToolId, "WadTool", "WadTool.exe", IsAvailable: true);

    /// <summary>Gets SoundTool.</summary>
    public static AgentTool SoundTool { get; } = new(SoundToolId, "SoundTool", "SoundTool.exe", IsAvailable: true);

    /// <summary>Gets TombIDE.</summary>
    public static AgentTool TombIde { get; } = new(TombIdeId, "TombIDE", "TombIDE.exe", IsAvailable: true);

    /// <summary>Gets every tool of the suite.</summary>
    public static IReadOnlyList<AgentTool> All { get; } = [TombEditor, WadTool, SoundTool, TombIde];

    /// <summary>
    /// Finds a tool by its id.
    /// </summary>
    /// <param name="id">The id of the tool.</param>
    /// <returns>The tool, or <see langword="null"/> when the suite has none of that id.</returns>
    public static AgentTool? Find(string id)
    {
        foreach (AgentTool tool in All)
        {
            if (string.Equals(tool.Id, id, StringComparison.Ordinal))
                return tool;
        }

        return null;
    }
}
