#nullable enable

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// Finds the face that a room shows where a ray goes, one of its sectors or an added one. At one place an added face is hit before the one of the sector, and of two added ones in one room the one that
/// the view draws later: on one face the set that was added later, where a set that is replaced keeps its place.
/// </summary>
public static class DrawnFacePicker
{
    /// <summary>The most that the distances of two faces at one place differ by rounding.</summary>
    public const float FlatGap = 0.1f;

    /// <summary>Tells whether a face is hit before another one.</summary>
    /// <param name="distance">The distance of the face.</param>
    /// <param name="other">The distance of the other face.</param>
    /// <param name="isOver">Whether the face lies over the other one where both are at one place. Otherwise the other one lies over it.</param>
    /// <returns>Whether the ray hits the face first.</returns>
    public static bool IsHitBefore(float distance, float other, bool isOver)
        => isOver ? distance <= other + FlatGap : distance < other - FlatGap;

    /// <summary>Finds the face that is seen first. A face of a sector that added faces cover is not there.</summary>
    /// <param name="room">The room.</param>
    /// <param name="ray">The ray in the room, with a direction of the length 1.</param>
    /// <param name="maxDistance">The distance that the face has to be nearer than.</param>
    /// <param name="withLoose">Whether the added faces that cover none of a sector are hit too, such as plants.</param>
    /// <returns>The face, or <see langword="null"/> when the ray hits none.</returns>
    public static DrawnFaceHit? Pick(Room room, Ray ray, float maxDistance, bool withLoose)
    {
        (AddedRoomFace Face, float Distance)? added = room.Added?.Pick(ray, maxDistance, withLoose);

        RoomPicker.IntersectionInfo? plain = room.RoomPicker.RayIntersectsGeometry(ray, added?.Distance ?? maxDistance, room.Added);

        if (added is { } hit && (plain is not { } behind || IsHitBefore(hit.Distance, behind.Distance, isOver: true)))
            return new DrawnFaceHit(hit.Face.Plain, hit.Face, hit.Distance);

        return plain is { } face ? new DrawnFaceHit(face.Face, null, face.Distance) : null;
    }
}

/// <summary>A face that a ray hits.</summary>
/// <param name="Face">The face of the sector, for an added face the one that it belongs to.</param>
/// <param name="Added">The added face, or <see langword="null"/> when the face of the sector itself is hit.</param>
/// <param name="Distance">The distance from the start of the ray.</param>
public readonly record struct DrawnFaceHit(FaceId Face, AddedRoomFace? Added, float Distance);
