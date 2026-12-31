#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>Places the items that the user picked, for the brush, the pencil, the line and the fill. It records no undo step; the caller does.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="picks">The items.</param>
/// <param name="document">Announces the objects.</param>
/// <param name="lighting">The lighting of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="random">Where the objects come and how they are turned and scaled.</param>
internal sealed class ObjectBrushPlacement(
    LevelSession session,
    IPickService picks,
    ILevelDocument document,
    ILevelLighting lighting,
    INotificationService notifications,
    Random random)
{
    /// <summary>Tells the user when a room does not take all of the picked items. A flip room takes no moveables.</summary>
    /// <param name="room">The room.</param>
    public void TellWhatIsLeftOut(Room room)
    {
        if (room.IsAlternate && picks.ChosenItems.Any(static item => item is WadMoveable))
            notifications.NotifyOrClear(FlipRoomObjects.Refusal, PopupType.Info);
    }

    /// <summary>Fills the area under the brush up to its density, with random items at random places.</summary>
    /// <param name="step">Where and how the brush works.</param>
    /// <returns>The new objects.</returns>
    public List<PositionBasedObjectInstance> PlaceInArea(BrushStep step)
    {
        List<Room> rooms = step.GetRooms();
        Dictionary<Room, List<Vector2>> taken = GetTakenPlaces(rooms);
        int count = BrushArea.GetObjectCount(step.Brush.Radius, step.Brush.Density, step.Brush.Shape);
        float distance = GetDistanceSquared(step.Brush);
        var placed = new List<PositionBasedObjectInstance>();

        foreach (Room room in rooms)
        {
            BrushArea area = step.GetArea(room);
            int missing = count - area.Count(taken[room]);

            if (missing <= 0)
                continue;

            Vector2[] places = [.. area.Scatter(step.Brush.Density, random)];

            random.Shuffle(places);

            foreach (Vector2 place in places)
            {
                if (missing == 0)
                    break;

                if (TryPlace(step, room, place, PickItem(), taken, distance) is not { } instance)
                    continue;

                placed.Add(instance);
                missing--;
            }
        }

        document.AnnounceObjectChange(placed, ObjectChangeType.Add);

        return placed;
    }

    /// <summary>Fills the sectors of a step up to the density of the brush, with random items at random places.</summary>
    /// <param name="step">The sectors to fill, and how the brush works. The place counts for nothing.</param>
    /// <returns>The new objects.</returns>
    /// <exception cref="ArgumentException">The step holds no sectors.</exception>
    public List<PositionBasedObjectInstance> Fill(BrushStep step)
    {
        RectangleInt2 bounds = (step.Sectors ?? throw new ArgumentException("A fill needs sectors.", nameof(step))).Bounds;
        Vector2 min = new Vector2(bounds.X0, bounds.Y0) * Level.SectorSizeUnit;
        Vector2 max = new Vector2(bounds.X1 + 1, bounds.Y1 + 1) * Level.SectorSizeUnit;

        List<Room> rooms = step.GetRooms();
        Dictionary<Room, List<Vector2>> taken = GetTakenPlaces(rooms);
        float distance = GetDistanceSquared(step.Brush);
        var placed = new List<PositionBasedObjectInstance>();
        Vector2[] places = [.. BrushArea.Scatter(min, max, BrushArea.GetCellSize(step.Brush.Density), random).Where(IsInBounds)];

        random.Shuffle(places);

        foreach (Room room in rooms)
        {
            foreach (Vector2 place in places)
            {
                if (TryPlace(step, room, BrushFloor.Move(place, step.Room, room), PickItem(), taken, distance) is { } instance)
                    placed.Add(instance);
            }
        }

        document.AnnounceObjectChange(placed, ObjectChangeType.Add);

        return placed;

        bool IsInBounds(Vector2 place)
            => place.X >= min.X && place.X < max.X && place.Y >= min.Y && place.Y < max.Y;
    }

    /// <summary>Places one item exactly under the brush, in the first room that takes it.</summary>
    /// <param name="step">Where and how the brush works.</param>
    /// <param name="item">The item.</param>
    /// <param name="keepsDistance">Whether nothing is placed beside an object of the picked items that is nearer than the length of the item.</param>
    /// <returns>The new object, or <see langword="null"/> when no room took one.</returns>
    public PositionBasedObjectInstance? PlaceOne(BrushStep step, IWadObject item, bool keepsDistance)
    {
        float distance = GetSpacing(item, step.Brush, scale: 1.0f);
        PositionBasedObjectInstance? placed = null;

        foreach (Room room in step.GetRooms())
        {
            Vector2 place = BrushFloor.Move(step.Place, step.Room, room);

            if (keepsDistance && BrushArea.IsNear(place, GetTakenPlaces(room), distance * distance))
                continue;

            placed = TryPlace(step, room, place, item, taken: null, distanceSquared: 0.0f);

            if (placed is not null)
                break;
        }

        document.AnnounceObjectChange(placed is null ? [] : [placed], ObjectChangeType.Add);

        return placed;
    }

    /// <summary>Gets the distance between the objects of the line, so that they stand in a row without gaps: the length of the first item, or the radius of the brush when that is longer.</summary>
    /// <param name="brush">The values of the brush.</param>
    /// <returns>The distance, in world units.</returns>
    public float GetLineSpacing(ObjectBrushSettings brush)
        => GetSpacing(picks.ChosenItems.Count == 0 ? null : picks.ChosenItems[0], brush, brush.RandomizeScale ? (brush.ScaleMin + brush.ScaleMax) / 2.0f : 1.0f);

    private static float GetSpacing(IWadObject? item, ObjectBrushSettings brush, float scale)
    {
        if (BrushItems.GetBox(item) is not { } box)
            return brush.Radius;

        // The objects that stand across the direction of the brush follow each other with their width.
        float length = brush.Orthogonal ? (box.Maximum.X - box.Minimum.X) * scale : (box.Maximum.Z - box.Minimum.Z) * scale;

        return length > 0.0f ? Math.Max(length, brush.Radius) : brush.Radius;
    }

    // The objects of the brush and the fill keep half a cell between them.
    private static float GetDistanceSquared(ObjectBrushSettings brush)
    {
        float distance = BrushArea.GetCellSize(brush.Density) * 0.5f;

        return distance * distance;
    }

    private IWadObject PickItem()
        => picks.ChosenItems[random.Next(picks.ChosenItems.Count)];

    private Dictionary<Room, List<Vector2>> GetTakenPlaces(List<Room> rooms)
    {
        var taken = new Dictionary<Room, List<Vector2>>();

        foreach (Room room in rooms)
            taken[room] = GetTakenPlaces(room);

        return taken;
    }

    // Only the objects of the picked items are in the way of new ones.
    private List<Vector2> GetTakenPlaces(Room room)
    {
        var places = new List<Vector2>();

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (BrushItems.IsOneOf(instance, picks.ChosenItems))
                places.Add(new Vector2(instance.Position.X, instance.Position.Z));
        }

        return places;
    }

    // Places an item where it can stand and is not too near to others, and keeps its place for the next ones.
    private PositionBasedObjectInstance? TryPlace(BrushStep step, Room room, Vector2 place, IWadObject item, Dictionary<Room, List<Vector2>>? taken, float distanceSquared)
    {
        VectorInt2 sector = BrushFloor.SectorOf(place);

        if (!BrushFloor.IsFloor(room, sector) || step.GetSectors(room) is { } sectors && !sectors.Contains(sector))
            return null;

        (Room landing, Vector2 landingPlace) = BrushFloor.FindLanding(room, place);

        // Without the next rooms nothing goes over a portal in the floor, from where it would fall into the room below.
        if (!step.Brush.PlaceInAdjacentRooms && (landing != room || BrushFloor.IsPartlyPortal(room, place)))
            return null;

        // A flip room takes no moveables; the other items are still placed.
        if (landing.IsAlternate && item is WadMoveable)
            return null;

        List<Vector2>? near = null;

        if (taken is not null && !taken.TryGetValue(landing, out near))
            taken[landing] = near = [];

        if (near is not null && BrushArea.IsNear(landingPlace, near, distanceSquared))
            return null;

        float rotation = GetRotation(step);
        bool scales = step.Brush.RandomizeScale;
        float scale = scales && item is WadStatic or ImportedGeometry ? step.Brush.ScaleMin + (float)random.NextDouble() * (step.Brush.ScaleMax - step.Brush.ScaleMin) : 1.0f;

        float? height = step.Brush.FitToGround && BrushItems.GetBox(item) is { } box
            ? BrushFloor.GetHeight(landing, landingPlace, rotation, scale, box)
            : BrushFloor.GetHeight(landing, landingPlace);

        if (height is not { } y)
            return null;

        PositionBasedObjectInstance instance = BrushItems.Make(item);

        instance.Position = new Vector3(landingPlace.X, y, landingPlace.Y);

        if (instance is IRotateableY rotateable)
            rotateable.RotationY = rotation;

        if (scales && instance is IScaleable scaleable)
            scaleable.Scale = scale;

        landing.AddObject(session.Level, instance);
        lighting.UpdateRooms(LitRooms.Of(instance));
        near?.Add(landingPlace);

        return instance;
    }

    private float GetRotation(BrushStep step)
    {
        ObjectBrushSettings brush = step.Brush;
        float rotation = brush.Rotation;

        if (brush.FollowMouseDirection)
        {
            // The random part turns the objects only a little out of the way of the pointer.
            rotation = step.Direction ?? brush.Rotation;

            if (brush.RandomizeRotation)
                rotation += ((float)random.NextDouble() - 0.5f) * 45.0f;

            rotation = (rotation % 360.0f + 360.0f) % 360.0f;
        }
        else if (brush.RandomizeRotation)
        {
            rotation = (float)(random.NextDouble() * 360.0f);
        }

        return brush.Orthogonal ? (rotation + 90.0f) % 360.0f : rotation;
    }
}
