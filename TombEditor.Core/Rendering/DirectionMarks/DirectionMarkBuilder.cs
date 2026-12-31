using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Openings;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>A place in a room that was asked whether it is in open space.</summary>
/// <param name="Position">The position in the room.</param>
/// <param name="IsOpen">The answer.</param>
internal readonly record struct AskedPlace(Vector3 Position, bool IsOpen);

/// <summary>
/// Makes the marks of doors, trapdoors and balls: a bar along the hinge of a leaf that turns, an arrow beside a leaf that moves straight, and an arrow on the floor where a ball rolls to. What has no
/// certain direction gets no mark.
/// </summary>
/// <param name="geometry">The poses of the models and the way that they open.</param>
/// <param name="room">The room of the objects.</param>
internal sealed class DirectionMarkBuilder(WadSceneGeometry geometry, Room room)
{
    // The space between an object and its arrow.
    private const float Gap = 32.0f;

    // A ball whose lowest point is higher above the floor than this does not lie on it.
    private const float NearFloor = Level.FullClickHeight;

    // An object that is higher than another one by less than this is level with it.
    private const float Even = 4.0f;

    // The least distance of a ceiling from the floor that a ball never feels, with the thickness of a bridge.
    private const float LowCeiling = 6.0f * Level.FullClickHeight;

    // A leaf that moves along its thickness by more than this part has no side that shows the movement.
    private const float MostAlongThickness = 0.5f;

    // Where a ball that the floor leads looks for the floor, in parts of its reach. The places between them are in the same sectors.
    private static readonly IReadOnlyList<Vector2> s_feltSides = [Vector2.Zero, Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY];

    private readonly LevelSettings _settings = room.Level.Settings;
    private readonly OpeningMoveables _openings = room.Level.Settings.Engine.Objects.OpeningMoveables;
    private readonly RoomSpace _space = new(room);
    private readonly List<AskedPlace> _askedPlaces = [];
    private IReadOnlyList<FloorObject>? _floorObjects;

    /// <summary>Gets the triangles of the marks that were made.</summary>
    public MarkTriangles Triangles { get; } = new();

    /// <summary>Gets the places whose open space decided where the marks are. As long as the answers stay the same, a change of a floor, a ceiling, a wall or a portal moves none of these marks.</summary>
    public IReadOnlyList<AskedPlace> AskedPlaces => _askedPlaces;

    /// <summary>Gets the objects that a ball of the room could lie on or run against, once a ball was there.</summary>
    public IReadOnlyList<FloorObject> FloorObjects => _floorObjects ?? [];

    /// <summary>Makes the marks of an object.</summary>
    /// <param name="instance">The object, which is in the room.</param>
    public void Add(MoveableInstance instance)
    {
        uint slot = instance.WadObjectId.TypeId;

        if (_settings.WadTryGetMoveable(instance.WadObjectId) is not { } moveable)
            return;

        if (_openings.Rolling.TryGetValue(slot, out Boulder? boulder))
            AddTurnedBall(instance, geometry.GetPoseBounds(moveable, _settings), boulder.Fit(moveable));
        else if (_openings.FloorBalls?.Slots.Contains(slot) == true)
            AddFloorBall(instance, geometry.GetPoseBounds(moveable, _settings), _openings.FloorBalls);
        else if (instance.Ocb == OpeningMoveables.RaisedOcb && _openings.RaisedByOcb.Contains(slot))
            AddRaisedDoor(instance, geometry.GetPoseBounds(moveable, _settings));
        else
            AddLeaves(instance, geometry.GetOpening(moveable, _settings));
    }

    private void AddRaisedDoor(MoveableInstance instance, BoundingBox box)
    {
        if (!IsEmpty(box))
            AddShift(instance, box, GetUp(instance));
    }

    private void AddLeaves(MoveableInstance instance, IReadOnlyList<OpeningLeaf> leaves)
    {
        foreach (OpeningLeaf leaf in leaves)
        {
            if (leaf.Hinge is { } hinge)
                AddBar(instance.ObjectMatrix, hinge);
            else if (leaf.Direction is { } direction)
                AddShift(instance, leaf.Closed, direction);
        }
    }

    // The bar lies on both broad sides of the leaf, so it is seen from both.
    private void AddBar(Matrix4x4 transform, HingeEdge hinge)
    {
        var along = Vector3.Normalize(hinge.End - hinge.Start);
        var shape = MarkShape.CreateBar(Vector3.Distance(hinge.Start, hinge.End));
        Vector3 start = hinge.Start + (hinge.Inward * (MarkShape.BarWidth * 0.5f));
        Vector3 side = hinge.Outward * (hinge.HalfThickness + MarkTriangles.Lift);

        AddFlat(shape, transform, start + side, along, hinge.Inward);
        AddFlat(shape, transform, start - side, along, hinge.Inward);
    }

    private void AddShift(MoveableInstance instance, BoundingBox box, Vector3 direction)
    {
        Vector3 thin = GetThinAxis(box.Size);

        if (MathF.Abs(Vector3.Dot(thin, direction)) <= MostAlongThickness)
        {
            // The arrow is in the plane of the broad sides.
            AddShift(instance, box, direction, Vector3.Normalize(Vector3.Cross(direction, thin)));
            return;
        }

        // No side of the leaf shows the movement, so two arrows cross each other.
        var first = Vector3.Normalize(Vector3.Cross(direction, thin == Vector3.UnitY ? Vector3.UnitX : Vector3.UnitY));

        AddShiftThrough(instance, box, direction, first);
        AddShiftThrough(instance, box, direction, Vector3.Cross(direction, first));
    }

    // The arrow stands in front of the leaf. Where a wall or a ceiling would hide it, it lies on both broad sides of the leaf and ends at the edge.
    private void AddShift(MoveableInstance instance, BoundingBox box, Vector3 direction, Vector3 across)
    {
        float reach = GetReach(box, direction);
        float start = reach + Gap;

        if (IsOpen(instance, box.Center + (direction * (start + MarkShape.ArrowLength))))
        {
            AddFlat(MarkShape.CreateArrow(MarkShape.ArrowLength), instance.ObjectMatrix, box.Center + (direction * start), direction, across);
            return;
        }

        float length = Math.Clamp((reach - Gap) * 2.0f, MarkShape.LeastArrowLength, MarkShape.ArrowLength);
        var outward = Vector3.Cross(across, direction);
        Vector3 side = outward * (GetReach(box, outward) + MarkTriangles.Lift);
        Vector3 end = box.Center + (direction * (reach - Gap - length));

        AddFlat(MarkShape.CreateArrow(length), instance.ObjectMatrix, end + side, direction, across);
        AddFlat(MarkShape.CreateArrow(length), instance.ObjectMatrix, end - side, direction, across);
    }

    // An arrow that starts in front of the leaf, or ends behind it where there is no room ahead.
    private void AddShiftThrough(MoveableInstance instance, BoundingBox box, Vector3 direction, Vector3 across)
    {
        float start = GetReach(box, direction) + Gap;

        if (!IsOpen(instance, box.Center + (direction * (start + MarkShape.ArrowLength))))
            start = -start - MarkShape.ArrowLength;

        AddFlat(MarkShape.CreateArrow(MarkShape.ArrowLength), instance.ObjectMatrix, box.Center + (direction * start), direction, across);
    }

    // A boulder that rolls the way it is turned, unless the game stops it at once. One that lies on a bridge or a block has the ground there.
    private void AddTurnedBall(MoveableInstance instance, BoundingBox box, Boulder boulder)
    {
        if (IsEmpty(box))
            return;

        float turn = MathC.DegToRad(instance.RotationY);
        var direction = new Vector2(MathF.Sin(turn), MathF.Cos(turn));
        float bottom = instance.Position.Y + box.Minimum.Y;

        if (_space.GetFloor(instance.Position) is not { } floor)
            return;

        FloorObject[] below = [.. GetFloorObjects(new Vector2(instance.Position.X, instance.Position.Z), instance.Position.Y + NearFloor)];
        float ground = below.Length > 0 ? MathF.Max(floor, MathF.Min(instance.Position.Y, below.Max(static found => found.Top) - room.WorldPos.Y)) : floor;
        FloorObject[] ahead = [.. GetFloorObjects(BoulderStart.GetPointAhead(instance.Position, direction, boulder), ground + MathF.Max(boulder.Height ?? 0.0f, NearFloor))];

        // Its height is measured from an object ahead, which is no higher than the ground.
        if (ahead.Length > 0 && boulder.Headroom is BoulderHeadroom.AboveTheFloorAhead)
            boulder = boulder with { Headroom = BoulderHeadroom.AboveItsFloor };

        if (ahead.Any(found => found.Top - room.WorldPos.Y > ground + Even) || !BoulderStart.Rolls(_space.Space, room, instance.Position, ground, direction, boulder))
            return;

        AddOnFloor(instance, direction, box.Maximum.Z + Gap, bottom, isOnFloor: below.Length == 0 && bottom - floor <= NearFloor);
    }

    // A ball that rolls the way the floor leads it. One that hangs in the air falls first. A bridge or another object that it falls on or feels beside it leads it another way.
    private void AddFloorBall(MoveableInstance instance, BoundingBox box, FloorBalls balls)
    {
        if (IsEmpty(box) || FeelsFloorObjects(instance.Position, balls) || BallStart.Find(_space.Space, room, instance.Position, balls) is not { } direction)
            return;

        float reach = MathF.Max(MathF.Max(box.Maximum.X, box.Maximum.Z), -MathF.Min(box.Minimum.X, box.Minimum.Z));
        AddOnFloor(instance, direction, reach + Gap, instance.Position.Y + box.Minimum.Y, isOnFloor: true);
    }

    // A model without faces has no size to put an arrow beside.
    private static bool IsEmpty(BoundingBox box)
        => box.Minimum.X > box.Maximum.X;

    private void AddOnFloor(MoveableInstance instance, Vector2 direction, float start, float bottom, bool isOnFloor)
    {
        var middle = new Vector2(instance.Position.X, instance.Position.Z);

        if (isOnFloor)
        {
            var path = new FloorPath(_space.Space, room);
            var across = new Vector2(-direction.Y, direction.X) * MarkShape.ArrowReach;
            float end = start + MarkShape.ArrowLength;

            // The floor has to carry the arrow in its whole width.
            foreach (float side in (ReadOnlySpan<float>)[0.0f, -1.0f, 1.0f, -0.5f, 0.5f])
                end = MathF.Min(end, path.Go(middle + (across * side), direction, end));

            float length = MathF.Min(end - start, MarkShape.ArrowLength);

            if (length >= MarkShape.LeastArrowLength)
            {
                var origin = new Vector2(room.WorldPos.X, room.WorldPos.Z);
                Triangles.AddOnFloor(MarkShape.CreateArrow(length), origin + middle + (direction * start), direction, path.Pieces);
                return;
            }
        }

        var along = new Vector3(direction.X, 0.0f, direction.Y);
        var from = new Vector3(middle.X, bottom + MarkTriangles.Lift, middle.Y);
        Triangles.AddFlat(MarkShape.CreateArrow(MarkShape.ArrowLength), room.WorldPos + from + (along * start), along, Vector3.Cross(along, Vector3.UnitY));
    }

    private bool FeelsFloorObjects(Vector3 position, FloorBalls balls)
    {
        var middle = new Vector2(position.X, position.Z);
        float highest = position.Y + NearFloor;

        if (balls.FeelCeilings && _space.GetFloor(position) is { } floor)
            highest = MathF.Max(highest, floor + LowCeiling);

        return s_feltSides.Any(side => GetFloorObjects(middle + (side * balls.FarProbe), highest).Any());
    }

    // The bridges and blocks over a point of the room, from its floor up to a height.
    private IEnumerable<FloorObject> GetFloorObjects(Vector2 point, float highest)
    {
        _floorObjects ??= FloorObjectFinder.FindNear(geometry, _space.Space, room);

        if (_floorObjects.Count == 0 || _space.GetFloor(new Vector3(point.X, 0.0f, point.Y)) is not { } floor)
            return [];

        Vector2 place = point + new Vector2(room.WorldPos.X, room.WorldPos.Z);
        return _floorObjects.Where(found => found.IsOver(place) && found.Top - room.WorldPos.Y >= floor - Even && found.Bottom - room.WorldPos.Y <= highest);
    }

    private bool IsOpen(MoveableInstance instance, Vector3 point)
    {
        Vector3 position = Vector3.Transform(point, instance.ObjectMatrix) - room.WorldPos;
        bool isOpen = _space.IsOpen(position);
        _askedPlaces.Add(new AskedPlace(position, isOpen));

        return isOpen;
    }

    private void AddFlat(MarkShape shape, Matrix4x4 transform, Vector3 start, Vector3 along, Vector3 across)
        => Triangles.AddFlat(shape, Vector3.Transform(start, transform), Vector3.TransformNormal(along, transform), Vector3.TransformNormal(across, transform));

    // The direction that is up in the level, in the space of an object. A door can be tilted, and the game raises it straight up all the same.
    private static Vector3 GetUp(MoveableInstance instance)
        => Matrix4x4.Invert(instance.ObjectMatrix, out Matrix4x4 toObject) ? Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, toObject)) : Vector3.UnitY;

    private static float GetReach(BoundingBox box, Vector3 direction)
        => Vector3.Dot(box.Size * 0.5f, Vector3.Abs(direction));

    private static Vector3 GetThinAxis(Vector3 size)
        => size.X <= size.Y && size.X <= size.Z ? Vector3.UnitX : size.Z <= size.Y ? Vector3.UnitZ : Vector3.UnitY;
}
