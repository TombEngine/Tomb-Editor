#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>The fog that the script of a game gives a level.</summary>
public sealed record LevelFog
{
    /// <summary>The fog of a level whose script was not looked at, or has nothing to say.</summary>
    public static LevelFog Unknown { get; } = new() { Source = LevelFogSource.NoScript };

    /// <summary>Gets how the values were found.</summary>
    public required LevelFogSource Source { get; init; }

    /// <summary>Gets the fog color of the script. In TR4 and TRNG it is the color of the bulbs, and of the distance fog when the game shows no bulbs.</summary>
    public Vector3? Color { get; init; }

    /// <summary>Gets where the distance fog begins and where it is complete, in sectors.</summary>
    public (float Start, float End)? Range { get; init; }

    /// <summary>Gets whether the script forces the option of the player for the fog bulbs ("Volumetric FX") on or off, or <see langword="null"/> when the player chooses.</summary>
    public bool? ForcesBulbs { get; init; }
}
