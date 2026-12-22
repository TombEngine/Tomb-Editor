#nullable enable

namespace TombEditor.Commands.LevelGuide;

/// <summary>The core of the level guide group: the level-building guide for agents with the movement limits of the level filled in.</summary>
public interface ILevelGuideServices
{
    /// <summary>Reads the guide, or one section of it.</summary>
    /// <param name="arguments">The section to read.</param>
    /// <returns>The text with the movement limits of the level.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The guide has no section of the given id.</exception>
    LevelGuideAnswer Read(LevelGuideArguments arguments);
}
