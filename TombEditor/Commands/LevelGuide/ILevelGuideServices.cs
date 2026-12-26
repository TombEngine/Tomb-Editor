#nullable enable

using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>The core of the level guide group: the toolbox, which says what to take for which wish, the level-building guide for agents with the movement limits of the level filled in, the guide on its engine, the guide on triggers, the guides on the design of levels and the guide on playing a level on the side.</summary>
public interface ILevelGuideServices
{
    /// <summary>Reads what to take for which wish in the engine of the level, whole or one group of it.</summary>
    /// <param name="arguments">The group to read.</param>
    /// <returns>The text, with only what counts for the engine of the level.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The toolbox has no group of the given id.</exception>
    ToolboxAnswer ReadToolbox(ToolboxArguments arguments);

    /// <summary>Reads the guide, or one section of it.</summary>
    /// <param name="arguments">The section to read.</param>
    /// <returns>The text with the movement limits of the level.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The guide has no section of the given id.</exception>
    LevelGuideAnswer Read(LevelGuideArguments arguments);

    /// <summary>Reads the guide on what an engine can do, that of the level when no other is named, or one section of it.</summary>
    /// <param name="arguments">The section, the engine and the part to read.</param>
    /// <returns>The guide; an answer without a text when the engine has none.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">There is no engine of the given name, or the guide has no such part or section.</exception>
    EngineGuideAnswer ReadEngine(EngineGuideArguments arguments);

    /// <summary>Reads the guide on triggers and currents for the engine of the level, or one section of it.</summary>
    /// <param name="arguments">The section to read.</param>
    /// <returns>The guide.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The guide has no section of the given id.</exception>
    TriggerGuideAnswer ReadTriggers(LevelGuideArguments arguments);

    /// <summary>Reads the guide on playing a level on the side, or one section of it.</summary>
    /// <param name="arguments">The section to read.</param>
    /// <returns>The guide.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The guide has no section of the given id.</exception>
    PlayTestGuideAnswer ReadPlay(LevelGuideArguments arguments);

    /// <summary>Lists the guides on how the levels of a game are designed, or reads one of them or a section of it.</summary>
    /// <param name="arguments">The guide and the section to read.</param>
    /// <returns>The guides, with the text of the one that was asked for.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">There is no guide or no section of the given id, or a section was asked for without a guide.</exception>
    DesignGuideAnswer ReadDesign(DesignGuideArguments arguments);
}
