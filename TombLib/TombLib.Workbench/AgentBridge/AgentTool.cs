using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// One tool of the suite that can serve an AI agent through its agent bridge.
/// </summary>
/// <param name="Id">
/// The id of the tool: its key in the suite settings file of the agents, the name of its entry in the configuration of an agent, and the start of the bridge name of each of its
/// running instances (<see cref="Instances.AgentInstance.CreateBridgeName"/>), so the name of a pipe tells which tool serves it. It is at most 17 characters, so a bridge name fits.
/// </param>
/// <param name="DisplayName">The name of the tool for the user; a product name, which is not translated.</param>
/// <param name="ExecutableName">The file name of the executable in the folder of the suite, which an agent starts with the relay argument.</param>
/// <param name="IsAvailable">
/// Whether the tool starts its bridge from the switch yet. The switch of a tool that does not is shown and kept, but cannot be turned on, and the tool is left out of the
/// setup of the agents, because its executable would open a window instead of relaying.
/// </param>
public sealed record AgentTool(string Id, string DisplayName, string ExecutableName, bool IsAvailable)
{
    /// <summary>
    /// Gets the arguments that start the executable as the relay of this bridge, which the setup of the agents names. A program with two bridges tells them apart by an
    /// argument after the relay switch.
    /// </summary>
    public IReadOnlyList<string> RelayArguments { get; init; } = [AgentBridgeOptions.DefaultRelayArgument];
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

    /// <summary>The id of TombIDE: the bridge of its Scripting Studio, which serves the scripts of the open project.</summary>
    public const string TombIdeId = "tombide";

    /// <summary>The id of the projects of TombIDE: the bridge of its shell, which serves the projects, levels, plugins, builds and game, with or without an open project.</summary>
    public const string TombIdeProjectsId = "tombide-projects";

    /// <summary>The argument after the relay switch that selects the bridge of the projects of TombIDE.</summary>
    public const string TombIdeProjectsRelayArgument = "projects";

    /// <summary>Gets Tomb Editor.</summary>
    public static AgentTool TombEditor { get; } = new(TombEditorId, "Tomb Editor", "TombEditor.exe", IsAvailable: true);

    /// <summary>Gets WadTool.</summary>
    public static AgentTool WadTool { get; } = new(WadToolId, "WadTool", "WadTool.exe", IsAvailable: true);

    /// <summary>Gets SoundTool.</summary>
    public static AgentTool SoundTool { get; } = new(SoundToolId, "SoundTool", "SoundTool.exe", IsAvailable: true);

    /// <summary>Gets TombIDE, the bridge of its Scripting Studio.</summary>
    public static AgentTool TombIde { get; } = new(TombIdeId, "TombIDE", "TombIDE.exe", IsAvailable: true);

    /// <summary>Gets the projects of TombIDE, the second bridge of the same executable, which its relay reaches with an argument of its own.</summary>
    public static AgentTool TombIdeProjects { get; } = new(TombIdeProjectsId, "TombIDE projects", "TombIDE.exe", IsAvailable: true)
    {
        RelayArguments = [AgentBridgeOptions.DefaultRelayArgument, TombIdeProjectsRelayArgument]
    };

    /// <summary>Gets every tool of the suite.</summary>
    public static IReadOnlyList<AgentTool> All { get; } = [TombEditor, WadTool, SoundTool, TombIde, TombIdeProjects];
}
