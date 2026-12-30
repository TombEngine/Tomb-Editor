#nullable enable

using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// A corner of added faces: a place on the face of the sector and how far the corner is from there. So the corner moves along when the face changes its height or its shape.
/// </summary>
/// <param name="Along">From 0 to <see cref="PlaceSize"/>: along X on a floor or a ceiling, from left to right on a wall as the room sees it.</param>
/// <param name="Up">From 0 to <see cref="PlaceSize"/>: along Z on a floor or a ceiling, from the lower to the upper edge on a wall.</param>
public readonly record struct AddedFaceCorner(ushort Along, ushort Up)
{
    /// <summary>The largest place along each side of a face, which is the size of a sector.</summary>
    public const int PlaceSize = (int)Level.SectorSizeUnit;

    /// <summary>Gets how far the corner is from its place along the X axis of the room, in world units.</summary>
    public short OffsetX { get; init; }

    /// <summary>Gets how far the corner is above its place, in world units.</summary>
    public short OffsetY { get; init; }

    /// <summary>Gets how far the corner is from its place along the Z axis of the room, in world units.</summary>
    public short OffsetZ { get; init; }

    /// <summary>Gets the color that the light of the corner is multiplied by. One is no change.</summary>
    public Vector3 Color { get; init; } = Vector3.One;

    /// <summary>Gets a value indicating whether the corner lies on the face of the sector.</summary>
    public bool IsOnFace => (OffsetX, OffsetY, OffsetZ) == (0, 0, 0);

    /// <summary>Gets the offset as a vector.</summary>
    public Vector3 Offset => new(OffsetX, OffsetY, OffsetZ);

    /// <summary>Turns and mirrors the corner with its sector.</summary>
    /// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
    /// <param name="isOnWall">Whether the face is a wall, along which only a mirror changes the places.</param>
    /// <returns>The corner after the change.</returns>
    internal AddedFaceCorner Transform(RectTransformation transformation, bool isOnWall)
    {
        Vector2 offset = transformation.Transform(new Vector2(OffsetX, OffsetZ), Vector2.Zero);

        Vector2 place = isOnWall
            ? new Vector2(transformation.MirrorX ? PlaceSize - Along : Along, Up)
            : transformation.Transform(new Vector2(Along, Up), new Vector2(PlaceSize));

        return this with { Along = (ushort)place.X, Up = (ushort)place.Y, OffsetX = (short)offset.X, OffsetZ = (short)offset.Y };
    }
}
