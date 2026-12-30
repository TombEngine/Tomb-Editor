#nullable enable

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// Finds the face that a room shows where a ray goes, one of its sectors or an added one. At one place an added face is hit before the one of the sector, and of two added ones the one that was added later.
/// </summary>
public static class DrawnFacePicker
{
    /// <summary>The most that the distances of two faces at one place differ by rounding.</summary>
    internal const float FlatGap = 0.1f;

    /// <summary>Finds the face that is seen first. A face of a sector that added faces cover is not there.</summary>
    /// <param name="room">The room.</param>
    /// <param name="ray">The ray in the room, with a direction of the length 1.</param>
    /// <param name="maxDistance">The distance that the face has to be nearer than.</param>
    /// <param name="withLoose">Whether the added faces that cover none of a sector are hit too, such as plants.</param>
    /// <returns>The face, or <see langword="null"/> when the ray hits none.</returns>
    public static DrawnFaceHit? Pick(Room room, Ray ray, float maxDistance, bool withLoose)
    {
        (AddedRoomFace Face, float Distance)? added = room.Added?.Pick(ray, maxDistance, withLoose);

        if (room.RoomPicker.RayIntersectsGeometry(ray, added?.Distance - FlatGap ?? maxDistance, room.Added) is { } plain)
            return new DrawnFaceHit(plain.Face, null, plain.Distance);

        return added is { } hit ? new DrawnFaceHit(hit.Face.Plain, hit.Face, hit.Distance) : null;
    }
}

/// <summary>A face that a ray hits.</summary>
/// <param name="Face">The face of the sector, for an added face the one that it belongs to.</param>
/// <param name="Added">The added face, or <see langword="null"/> when the face of the sector itself is hit.</param>
/// <param name="Distance">The distance from the start of the ray.</param>
public readonly record struct DrawnFaceHit(FaceId Face, AddedRoomFace? Added, float Distance);
