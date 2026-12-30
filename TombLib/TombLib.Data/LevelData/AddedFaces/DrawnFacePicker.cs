#nullable enable

using System;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>Finds the face that a room shows where a ray goes, one of its sectors or an added one.</summary>
public static class DrawnFacePicker
{
    /// <summary>The most that the distances of two faces at one place differ by rounding. The one that is drawn over the other is hit then.</summary>
    internal const float FlatGap = 0.5f;

    /// <summary>Finds the face that is seen first. A face of a sector that added faces cover is not there.</summary>
    /// <param name="room">The room.</param>
    /// <param name="ray">The ray in the room, with a direction of the length 1.</param>
    /// <param name="maxDistance">The distance that the face has to be nearer than.</param>
    /// <param name="withLoose">Whether the added faces that cover none of a sector are hit too, such as plants.</param>
    /// <returns>The face, or <see langword="null"/> when the ray hits none.</returns>
    public static DrawnFaceHit? Pick(Room room, Ray ray, float maxDistance, bool withLoose)
    {
        (AddedRoomFace Face, float Distance)? added = room.Added?.Pick(ray, maxDistance, withLoose);
        float limit = Math.Min(maxDistance, added?.Distance + FlatGap ?? float.PositiveInfinity);
        RoomPicker.IntersectionInfo? plain = room.RoomPicker.RayIntersectsGeometry(ray, limit, room.Added);

        if (added is { } top && (plain is not { } other || !IsBefore(room, other, top.Face, top.Distance)))
            return new DrawnFaceHit(top.Face.Plain, top.Face, top.Distance);

        return plain is { } hit ? new DrawnFaceHit(hit.Face, null, hit.Distance) : null;
    }

    // The added faces are drawn after those of the sectors.
    private static bool IsBefore(Room room, in RoomPicker.IntersectionInfo plain, in AddedRoomFace added, float distance)
    {
        if (plain.Distance < distance - FlatGap)
            return true;

        if (!room.Drawn.TryGet(plain.Face, out RoomFace face))
            return false;

        TextureArea texture = room.Drawn.TextureOfTriangle(face, plain.FirstVertex);

        return DrawnLayers.Of(texture, texture.GetRect(isTriangle: true)) > room.Added!.LayerOf(added);
    }
}

/// <summary>A face that a ray hits.</summary>
/// <param name="Face">The face of the sector, for an added face the one that it belongs to.</param>
/// <param name="Added">The added face, or <see langword="null"/> when the face of the sector itself is hit.</param>
/// <param name="Distance">The distance from the start of the ray.</param>
public readonly record struct DrawnFaceHit(FaceId Face, AddedRoomFace? Added, float Distance);
