using System;

namespace TombEditor.Extensions;

/// <summary>
/// What a portal has besides its sectors (<see cref="LevelObject.Area"/>) and the room behind it (<see cref="LevelObject.TargetRoom"/>).
/// </summary>
/// <param name="Side">The side of its room.</param>
/// <param name="Opacity">What fills the opening.</param>
/// <param name="Effect">The effect.</param>
/// <param name="Mirrored">What the portal shows besides the room when it is a mirror.</param>
public sealed record LevelPortal(PortalSide Side, LevelPortalOpacity Opacity, LevelPortalEffect Effect, MirrorContents Mirrored);

/// <summary>
/// The sides of a room that a portal can be at.
/// </summary>
public enum PortalSide
{
    /// <summary>The floor.</summary>
    Floor,

    /// <summary>The ceiling.</summary>
    Ceiling,

    /// <summary>The outer wall at the greatest Z.</summary>
    North,

    /// <summary>The outer wall at the greatest X.</summary>
    East,

    /// <summary>The outer wall at the smallest Z.</summary>
    South,

    /// <summary>The outer wall at the smallest X.</summary>
    West
}

/// <summary>
/// What fills the opening of a portal. A later version can add some.
/// </summary>
public enum LevelPortalOpacity
{
    /// <summary>Nothing: the room behind it is seen.</summary>
    None,

    /// <summary>Faces that stop Lara.</summary>
    SolidFaces,

    /// <summary>Faces that Lara passes through.</summary>
    TraversableFaces
}

/// <summary>
/// The effects of a portal. A later version can add some.
/// </summary>
public enum LevelPortalEffect
{
    /// <summary>None.</summary>
    None,

    /// <summary>A mirror, as in the classic games.</summary>
    Mirror
}

/// <summary>
/// What a mirror can show. A later version can add some.
/// </summary>
[Flags]
public enum MirrorContents
{
    /// <summary>Nothing besides the room.</summary>
    None = 0,

    /// <summary>The moveables.</summary>
    Moveables = 1,

    /// <summary>The static meshes.</summary>
    Statics = 2,

    /// <summary>The sprites.</summary>
    Sprites = 4,

    /// <summary>The lights.</summary>
    Lights = 8,

    /// <summary>Lara.</summary>
    Lara = 16
}
