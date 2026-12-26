#nullable enable

namespace TombEditor.Commands.LevelGuide;

/// <summary>The ids of the level guide group: the toolbox, which says what to take for which wish, and the guides for agents on building spaces that Lara can use and on lighting them.</summary>
public static class LevelGuideCommandIds
{
    /// <summary>Reads what to take for which wish in the engine of the level (<see cref="ToolboxArguments"/>, answering <see cref="ToolboxAnswer"/>).</summary>
    public const string ReadToolbox = "rules.toolbox";

    /// <summary>Reads the level-building guide with the movement limits of the level filled in (<see cref="LevelGuideArguments"/>, answering <see cref="LevelGuideAnswer"/>).</summary>
    public const string Read = "rules.guide";

    /// <summary>Reads the guide on what the engine of the level can do (<see cref="EngineGuideArguments"/>, answering <see cref="TombLib.AgentGuides.EngineGuideAnswer"/>).</summary>
    public const string ReadEngine = "rules.engine-guide";

    /// <summary>Reads the guide on triggers and currents for the engine of the level (<see cref="LevelGuideArguments"/>, answering <see cref="TriggerGuideAnswer"/>).</summary>
    public const string ReadTriggers = "rules.trigger-guide";

    /// <summary>Reads the guide on playing a level on the side (<see cref="LevelGuideArguments"/>, answering <see cref="PlayTestGuideAnswer"/>).</summary>
    public const string ReadPlay = "rules.play-guide";

    /// <summary>Lists the guides on how the levels of a game are designed, or reads one (<see cref="DesignGuideArguments"/>, answering <see cref="DesignGuideAnswer"/>).</summary>
    public const string ReadDesign = "rules.design-guide";
}
