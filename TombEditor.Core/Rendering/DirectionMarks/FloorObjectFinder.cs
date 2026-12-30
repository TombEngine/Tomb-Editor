using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>An object that is a floor of its own, such as a bridge, or that stands on the floor like a block. All heights and places are in the space of the level.</summary>
/// <param name="Instance">The object.</param>
/// <param name="Low">The lower end of the area that it covers, in X and Z.</param>
/// <param name="High">The upper end of the area that it covers, in X and Z.</param>
/// <param name="Bottom">The height of its lowest point.</param>
/// <param name="Top">The height of its highest point.</param>
internal readonly record struct FloorObject(MoveableInstance Instance, Vector2 Low, Vector2 High, float Bottom, float Top)
{
    /// <summary>Tells whether it covers a point.</summary>
    /// <param name="point">The point in X and Z of the level.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public bool IsOver(Vector2 point)
        => point.X >= Low.X && point.Y >= Low.Y && point.X < High.X && point.Y < High.Y;
}

/// <summary>Finds the objects near a room that a ball can lie on or run against, whichever room they are in.</summary>
internal static class FloorObjectFinder
{
    // The farthest that a ball looks is a little more than a sector.
    private const int SectorsAround = 2;

    // The bounds of a pose are this much larger than its meshes.
    private const float Margin = 1.0f;

    /// <summary>Finds the objects.</summary>
    /// <param name="geometry">The poses of the models.</param>
    /// <param name="space">The rooms, with the flip maps that are on.</param>
    /// <param name="room">The room.</param>
    /// <returns>The objects.</returns>
    public static IReadOnlyList<FloorObject> FindNear(WadSceneGeometry geometry, LevelSpace space, Room room)
    {
        LevelSettings settings = room.Level.Settings;
        IReadOnlySet<uint> slots = settings.Engine.Objects.OpeningMoveables.FloorObjects;
        RectangleInt2 area = room.WorldArea.Inflate(SectorsAround);

        return
        [
            .. space.Rooms
                .Where(other => other.WorldArea.Intersects(area))
                .SelectMany(static other => other.Objects)
                .OfType<MoveableInstance>()
                .Where(moveable => slots.Contains(moveable.WadObjectId.TypeId))
                .Select(moveable => Create(geometry, settings, moveable))
        ];
    }

    // An object counts in its whole sector, which is what most games ask, and as far as its model goes.
    private static FloorObject Create(WadSceneGeometry geometry, LevelSettings settings, MoveableInstance moveable)
    {
        Vector3 place = moveable.WorldPosition;
        Vector2 low = new Vector2(MathF.Floor(place.X / Level.SectorSizeUnit), MathF.Floor(place.Z / Level.SectorSizeUnit)) * Level.SectorSizeUnit;
        Vector2 high = low + new Vector2(Level.SectorSizeUnit);
        float bottom = place.Y;
        float top = place.Y;

        // A model without a mesh has no bounds.
        if (settings.WadTryGetMoveable(moveable.WadObjectId) is { } model && geometry.GetPoseBounds(model, settings) is var box && box.Minimum.X <= box.Maximum.X)
        {
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? box.Minimum.X + Margin : box.Maximum.X - Margin, (i & 2) == 0 ? box.Minimum.Y + Margin : box.Maximum.Y - Margin, (i & 4) == 0 ? box.Minimum.Z + Margin : box.Maximum.Z - Margin);
                Vector3 point = Vector3.Transform(corner, moveable.ObjectMatrix);

                low = Vector2.Min(low, new Vector2(point.X, point.Z));
                high = Vector2.Max(high, new Vector2(point.X, point.Z));
                bottom = MathF.Min(bottom, point.Y);
                top = MathF.Max(top, point.Y);
            }
        }

        return new FloorObject(moveable, low, high, bottom, top);
    }
}
