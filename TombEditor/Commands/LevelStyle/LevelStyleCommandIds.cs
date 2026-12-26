#nullable enable

namespace TombEditor.Commands.LevelStyle;

/// <summary>The id of the Query that measures the proportions of the level and holds them against the sample levels of a design guide. It changes nothing.</summary>
public static class LevelStyleCommandIds
{
    /// <summary>Measures the level for a style (<see cref="LevelStyleArguments"/>, answering <see cref="LevelStyleResult"/>).</summary>
    public const string Measure = "level.style";
}
