using System.Numerics;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// What a wad has in a slot. A count that the kind of the object does not have is 0.
/// </summary>
public sealed record WadObject
{
    /// <summary>Gets the slot.</summary>
    public required WadSlot Slot { get; init; }

    /// <summary>Gets the name of the slot in the engine of the wad, such as <c>LARA</c>. Two slots can have the same name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the number of meshes. A moveable has one for each bone.</summary>
    public int MeshCount { get; init; }

    /// <summary>Gets the number of triangles and quads of all meshes.</summary>
    public int PolygonCount { get; init; }

    /// <summary>Gets how the meshes are lit, or <see langword="null"/> when they differ or there are none.</summary>
    public WadLighting? Lighting { get; init; }

    /// <summary>Gets the factors by which WadTool has resized the object since it had its original size (<see cref="ResizeObject"/>).</summary>
    public Vector3 Scale { get; init; } = Vector3.One;

    /// <summary>
    /// Gets the factors by which the resizes changed the movement of the animations. They differ from <see cref="Scale"/> when a resize left the movement as it was, so the feet can slide.
    /// </summary>
    public Vector3 MovementScale { get; init; } = Vector3.One;

    /// <summary>Gets the number of animations of a moveable.</summary>
    public int AnimationCount { get; init; }

    /// <summary>Gets the number of sprites of a sprite sequence.</summary>
    public int SpriteCount { get; init; }
}
