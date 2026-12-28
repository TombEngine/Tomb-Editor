#nullable enable

using TombLib.LevelData.Lighting.Fog;

namespace TombLib.LevelData.Engines;

/// <summary>What the fog of an engine looks like. Whether a bulb has a color of its own is one of the <see cref="LightRules"/>.</summary>
public sealed record FogRules
{
    /// <summary>The first distance fog of the classic games, in sectors.</summary>
    public const float ClassicStart = 12.0f;

    /// <summary>Where the distance fog of the classic games is complete, in sectors.</summary>
    public const float ClassicEnd = 20.0f;

    /// <summary>Gets how a fog bulb is drawn.</summary>
    public required FogBulbFormula BulbFormula { get; init; }

    /// <summary>Gets how many bulbs the game draws at a time, the nearest first.</summary>
    public required int MaxVisibleBulbs { get; init; }

    /// <summary>Gets the distance in sectors from which on the game leaves a bulb out, or <see langword="null"/> when there is none.</summary>
    public required float? BulbReach { get; init; }

    /// <summary>Gets how the picture fades into the distance.</summary>
    public required DistanceFogFormula DistanceFormula { get; init; }

    /// <summary>Gets the distance fog of a level whose script says nothing, or <see langword="null"/> when there is none.</summary>
    public required DistanceFog? DefaultDistance { get; init; }

    /// <summary>
    /// Gets a value indicating whether an option of the player ("Volumetric FX") decides between two pictures: with the bulbs and black in the distance, or without them and the fog color of the
    /// script in the distance. A script of TRNG can force either.
    /// </summary>
    public required bool HasBulbsOrDistanceColor { get; init; }

    /// <summary>Gets where the game reads the fog of a level from.</summary>
    public required FogScript Script { get; init; }

    /// <summary>Gets the number by which a script tells which game it belongs to, or <see langword="null"/> when the scripts do not tell. Only TRX has scripts of several games in one folder.</summary>
    public int? ScriptGame { get; init; }

    /// <summary>Gets a value indicating whether the engine has fog bulbs.</summary>
    public bool HasBulbs
        => BulbFormula != FogBulbFormula.None;

    /// <summary>Gets a value indicating whether the distance fog of the engine is known.</summary>
    public bool HasDistance
        => DistanceFormula != DistanceFogFormula.None;
}
