#nullable enable

namespace TombLib.LevelData.ObjectProperties;

/// <summary>
/// Which properties of the moveables, static meshes, room sprites and portals a game version uses, with the limits of their values. The rules are those of the property windows of the
/// editor and of the level compilers, which write a property only where the engine reads it.
/// </summary>
public static class ObjectPropertySupport
{
    /// <summary>The highest activation code bits of a moveable: five bits, one per switch.</summary>
    public const int MaxCodeBits = 31;

    /// <summary>The largest component of the tint of a moveable or a static mesh: 1 is the color of the model and 2 the brightest that the engines show.</summary>
    public const float MaxTint = 2.0f;

    /// <summary>Tells whether the moveables of a game version have an OCB: from TR4 on (TRNG and Tomb Engine included); the moveable window greys it out before.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the OCB of a moveable counts.</returns>
    public static bool HasMoveableOcb(TRVersion.Game version)
        => version.Native() > TRVersion.Game.TR3;

    /// <summary>
    /// Tells whether the static meshes of a game version have an OCB: TRNG and TRNG Community Edition only, where it holds the flags of the static mesh (collision, glass, shatter, scale);
    /// the classic compiler writes it there only, and the static mesh window opens for those versions only.
    /// </summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the OCB of a static mesh counts.</returns>
    public static bool HasStaticOcb(TRVersion.Game version)
        => version.IsNG();

    /// <summary>Tells whether the static meshes of a game version have a scale of their own: Tomb Engine only (TRNG keeps a scale in the OCB flags).</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the scale of a static mesh can be set.</returns>
    public static bool HasStaticScale(TRVersion.Game version)
        => version == TRVersion.Game.TombEngine;

    /// <summary>Tells whether a game version has room sprites: TR1 and TR2, TRX included.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when room sprites exist.</returns>
    public static bool HasRoomSprites(TRVersion.Game version)
        => version.Native() <= TRVersion.Game.TR2;

    /// <summary>Tells whether the portals of a game version can be classic mirrors: Tomb Engine only.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the mirror effect of a portal counts.</returns>
    public static bool HasPortalMirror(TRVersion.Game version)
        => version == TRVersion.Game.TombEngine;
}
