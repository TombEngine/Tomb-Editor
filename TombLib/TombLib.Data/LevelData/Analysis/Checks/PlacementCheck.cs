#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Playability;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks where things are: rooms outside the map, enemies, items and cameras inside a wall, and items of a kind that lie at one place.
/// </summary>
/// <remarks>
/// <para>
/// Something is inside a wall when it is on a sector that is a wall as a whole, and further than a quarter of a sector from the next open sector. Up to there an item lies in a niche of a model, or Lara still reaches
/// it. Doors, traps, emitters, switches and static meshes stand in walls on purpose, so they are not looked at.
/// </para>
/// <para>
/// A camera is information: the game draws no face from behind, so a camera a little behind a wall can show the room, and builders use that for a wider picture. Several items at one place are information too: they can be a stack.
/// </para>
/// </remarks>
public sealed class PlacementCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "placement";

    private const float Reach = Level.SectorSizeUnit / 4.0f;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Placement: rooms outside the map (at a negative x or z), where the pathfinding and the collision of the engines fail, and enemies and items deep inside a wall. Cameras inside a wall and several items of the same kind at one place are "
            + "information.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.ExistingRooms.SelectMany(static room => Check(room));

    private static IEnumerable<LevelFinding> Check(Room room)
    {
        // The two versions of a flip room are always at the same place.
        if ((room.Position.X < 0 || room.Position.Z < 0) && room.AlternateBaseRoom is null)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, null,
                $"The room is outside the map, at x {room.Position.X}, z {room.Position.Z} (in sectors). The enemies and the collision of the game can go wrong there.",
                "Move the whole level so that no room is at a negative x or z.");
        }

        foreach (IGrouping<string, PositionBasedObjectInstance> kind in room.Objects.Where(instance => IsInWall(room, instance)).GroupBy(KindOf).Where(static kind => kind.Key.Length > 0))
        {
            PositionBasedObjectInstance[] objects = [.. kind];
            bool isCamera = objects[0] is not MoveableInstance;

            yield return new LevelFinding(CheckId, isCamera ? LevelFindingSeverity.Information : LevelFindingSeverity.Warning, room, objects[0].SectorPosition,
                $"The {kind.Key} is inside a wall. {PlacedObjects.Describe(objects)}",
                isCamera ? "Look at the picture from there, and move the camera into the room when a wall covers it." : "Move it into the room.");
        }

        foreach (IGrouping<(uint, Vector3), MoveableInstance> pile in room.Objects.OfType<MoveableInstance>().Where(IsItem).GroupBy(static item => (item.WadObjectId.TypeId, item.Position)))
        {
            MoveableInstance[] items = [.. pile];

            if (items.Length < 2 || room.Objects.OfType<MoveableInstance>().Any(other => other.SectorPosition == items[0].SectorPosition && HoldsItems(other)))
                continue;

            yield return new LevelFinding(CheckId, LevelFindingSeverity.Information, room, items[0].SectorPosition,
                $"{items.Length} items {items[0].ItemType} lie at the very same place, so they look like one.",
                "Delete the others, unless Lara is meant to find several there.");
        }
    }

    private static string KindOf(PositionBasedObjectInstance instance) => instance switch
    {
        CameraInstance => "camera",
        FlybyCameraInstance => "flyby camera",
        MoveableInstance moveable when IsItem(moveable) || CategoryOf(moveable) == PlaceableCategory.Enemy => "moveable " + moveable.ItemType,
        _ => string.Empty
    };

    private static bool IsItem(MoveableInstance moveable)
        => CategoryOf(moveable) is PlaceableCategory.Pickup or PlaceableCategory.KeyItem or PlaceableCategory.PuzzleItem;

    // An enemy drops the items at its place when it dies, and Lara finds all items of a sarcophagus at once.
    private static bool HoldsItems(MoveableInstance moveable)
        => CategoryOf(moveable) == PlaceableCategory.Enemy || AwaitedObjects.IsContainer(PlayRoles.SlotName(moveable.Room.Level.Settings.GameVersion, moveable.WadObjectId.TypeId));

    private static PlaceableCategory CategoryOf(MoveableInstance moveable)
        => PlaceableCategories.OfMoveable(moveable.Room.Level.Settings.GameVersion, moveable.WadObjectId.TypeId);

    private static bool IsInWall(Room room, PositionBasedObjectInstance instance)
    {
        VectorInt2 position = instance.SectorPosition;

        if (room.CoordinateInvalid(position))
            return true;

        if (!IsSolid(room, position))
            return false;

        float x = instance.Position.X - position.X * Level.SectorSizeUnit;
        float z = instance.Position.Z - position.Y * Level.SectorSizeUnit;

        return !(x < Reach && IsOpen(-1, 0)) && !(x > Level.SectorSizeUnit - Reach && IsOpen(1, 0)) && !(z < Reach && IsOpen(0, -1)) && !(z > Level.SectorSizeUnit - Reach && IsOpen(0, 1));

        bool IsOpen(int offsetX, int offsetZ)
        {
            var beside = new VectorInt2(position.X + offsetX, position.Y + offsetZ);
            return !room.CoordinateInvalid(beside) && !IsSolid(room, beside);
        }
    }

    // A border sector with a portal is the inside of the other room.
    private static bool IsSolid(Room room, VectorInt2 sector)
        => room.Sectors[sector.X, sector.Y] is { IsFullWall: true, WallPortal: null };
}
