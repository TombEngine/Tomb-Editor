#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// A floor that an object makes in the air over a sector: a bridge, a closed trapdoor. Lara stands on it, and walks under it where there is room. It is flat or rises toward one side of the sector.
/// </summary>
/// <remarks>Its underside is one click below its top, as the bridges and the trapdoors of TRX have it (<c>game/objects/general/bridge_common.c</c>, <c>trapdoor.c</c>).</remarks>
/// <param name="low">The world height of its top at the lowest corner of the sector, Y up.</param>
/// <param name="rise">How much the top rises across the sector on X and on Z, in world units; negative when it falls that way.</param>
public sealed class Deck(float low, Vector2 rise = default)
{
    /// <summary>How far the underside of a deck is below its top, in world units.</summary>
    public const int Thickness = Level.FullClickHeight;

    // The engines let Lara slide on a bridge as on a floor that rises more than two clicks over a sector.
    private const float SteepRise = 2.0f * Level.FullClickHeight;

    /// <summary>Gets or sets whether Lara can stand on it.</summary>
    public bool CanStand { get; set; } = true;

    /// <summary>Gets or sets whether Lara can get through it, as through an open trapdoor.</summary>
    public bool CanPass { get; set; }

    /// <summary>Gets whether Lara slides on it.</summary>
    public bool IsSteep
        => rise.X > SteepRise || rise.X < -SteepRise || rise.Y > SteepRise || rise.Y < -SteepRise;

    /// <summary>Gets the world height of its top at a point of the sector.</summary>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The height, Y up.</returns>
    public float TopAt(float u, float v)
        => low + Along(rise.X, u) + Along(rise.Y, v);

    /// <summary>Gets the world height of its underside at a point of the sector.</summary>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns>The height, Y up.</returns>
    public float UndersideAt(float u, float v)
        => TopAt(u, v) - Thickness;

    private static float Along(float rise, float fraction)
        => rise >= 0.0f ? rise * fraction : -rise * (1.0f - fraction);
}
