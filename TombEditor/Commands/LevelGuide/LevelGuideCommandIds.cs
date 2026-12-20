#nullable enable

namespace TombEditor.Commands.LevelGuide;

/// <summary>The ids of the level guide group: the guide for agents on building spaces that Lara can use and on lighting them.</summary>
public static class LevelGuideCommandIds
{
    /// <summary>Reads the level-building guide with the movement limits of the level filled in (<see cref="LevelGuideArguments"/>, answering <see cref="LevelGuideAnswer"/>).</summary>
    public const string Read = "rules.guide";
}
