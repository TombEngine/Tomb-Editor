#nullable enable

namespace TombEditor.Commands.Playability;

/// <summary>The id of the Query that plays the level through from Lara's start and answers what she reaches and what keeps the level from being finished. It changes nothing.</summary>
public static class PlayabilityCommandIds
{
    /// <summary>Plays the level through from Lara's start (<see cref="PlayabilityArguments"/>, answering <see cref="PlayabilityResult"/>).</summary>
    public const string Check = "level.playability";
}
