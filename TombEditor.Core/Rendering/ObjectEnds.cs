using System;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Rendering;

/// <summary>
/// Finds the ends of a line between objects: on the way from the middle of the one to the middle of the other, at the borders of what the user sees of them.
/// </summary>
internal static class ObjectEnds
{
    // What lies on sectors is a little above the floor, so the floor does not hide it.
    private const float HeightOverFloor = 32.0f;

    /// <summary>Finds the ends of a line.</summary>
    /// <param name="fromObject">The object at which it begins, or <see langword="null"/> for a place.</param>
    /// <param name="toObject">The object at which it ends, or <see langword="null"/> for a place.</param>
    /// <param name="from">The place in the world where it begins.</param>
    /// <param name="to">The place in the world where it ends.</param>
    /// <returns><see langword="false"/> when an object is in no room, or when both ends are at the same place.</returns>
    public static bool TryFind(ObjectInstance? fromObject, ObjectInstance? toObject, ref Vector3 from, ref Vector3 to)
    {
        if (!TryGetShape(fromObject, from, out Shape first) || !TryGetShape(toObject, to, out Shape last))
            return false;

        Vector3 way = last.Middle - first.Middle;

        if (way == Vector3.Zero)
            return false;

        float start = first.GetWayOut(way);
        float end = 1.0f - last.GetWayOut(-way);

        // Two objects that are in each other have no way between them.
        bool isApart = start < end;

        from = isApart ? first.Middle + (way * start) : first.Middle;
        to = isApart ? first.Middle + (way * end) : last.Middle;

        return true;
    }

    private static bool TryGetShape(ObjectInstance? instance, Vector3 place, out Shape shape)
    {
        shape = new Shape(Matrix4x4.CreateTranslation(place), Vector3.Zero);

        switch (instance)
        {
            case null:
                return true;

            case { Room: null }:
                return false;

            case SectorBasedObjectInstance sectors:
                shape = GetArea(sectors.Room, sectors.Area);
                return true;

            // The place of an object with a model is at its feet, and the one of a door at its hinge.
            case PositionBasedObjectInstance placed:
                shape = ObjectBox.TryGet(placed, placed.Room.Level.Settings, out Matrix4x4 transform, out Vector3 halfSize)
                    ? new Shape(transform, halfSize)
                    : new Shape(Matrix4x4.CreateTranslation(placed.WorldPosition), Vector3.Zero);

                return true;

            default:
                return false;
        }
    }

    private static Shape GetArea(Room room, RectangleInt2 area)
    {
        float x = (area.X0 + area.X1 + 1) * 0.5f;
        float z = (area.Y0 + area.Y1 + 1) * 0.5f;
        SectorSurface floor = room.Sectors[(int)x, (int)z].Floor;
        Vector3 middle = room.WorldPos + new Vector3(x * Level.SectorSizeUnit, ((floor.Min + floor.Max) * 0.5f) + HeightOverFloor, z * Level.SectorSizeUnit);

        // A line leaves the sectors at their sides, however steep it is.
        return new Shape(Matrix4x4.CreateTranslation(middle), new Vector3((area.Width + 1) * 0.5f * Level.SectorSizeUnit, float.PositiveInfinity, (area.Height + 1) * 0.5f * Level.SectorSizeUnit));
    }

    // A box, or a point without a size.
    private readonly record struct Shape(Matrix4x4 Transform, Vector3 HalfSize)
    {
        public Vector3 Middle => Transform.Translation;

        // Gets the part of a way from the middle that is inside, or 0 when the way ends there.
        public float GetWayOut(Vector3 way)
        {
            if (HalfSize == Vector3.Zero)
                return 0.0f;

            var x = new Vector3(Transform.M11, Transform.M12, Transform.M13);
            var y = new Vector3(Transform.M21, Transform.M22, Transform.M23);
            var z = new Vector3(Transform.M31, Transform.M32, Transform.M33);

            // Along each axis of the box, the part of the way up to the side of the box.
            float part = MathF.Min(GetPart(x, HalfSize.X), MathF.Min(GetPart(y, HalfSize.Y), GetPart(z, HalfSize.Z)));

            return part < 1.0f ? part : 0.0f;

            float GetPart(Vector3 axis, float half)
                => MathF.Abs(half * axis.LengthSquared() / Vector3.Dot(way, axis)) is var found && !float.IsNaN(found) ? found : float.PositiveInfinity;
        }
    }
}
