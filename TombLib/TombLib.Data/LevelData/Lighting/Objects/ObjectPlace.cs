#nullable enable

using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>Where an object is that the lights of the rooms light. Positions are those of the level, with Y up.</summary>
/// <param name="Origin">The position of the object.</param>
/// <param name="Center">The center of the box around its first frame.</param>
/// <param name="Moveable">The slot of a moveable, or <see langword="null"/> for a static mesh.</param>
public readonly record struct ObjectPlace(Vector3 Origin, Vector3 Center, WadMoveableId? Moveable)
{
    // The games since TR3 take the light of Lara at her torso, and TR4 and TR5 at this height while she stands.
    private const float LaraHeight = 512.0f;

    /// <summary>Gets the center of an object, but a point at the torso of Lara.</summary>
    public Vector3 CenterOrTorso
        => Moveable == WadMoveableId.Lara ? Origin + new Vector3(0.0f, LaraHeight, 0.0f) : Center;
}
