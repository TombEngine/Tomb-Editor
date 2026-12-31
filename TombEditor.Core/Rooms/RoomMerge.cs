using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Rooms;

/// <summary>
/// The merge of rooms that lie side by side into one of them, with their flip rooms when one of them has one. The constructor only looks at the rooms, so that a caller can ask about an overlap or
/// about the size first; <see cref="Run"/> changes them.
/// </summary>
public sealed class RoomMerge
{
    private readonly Dictionary<VectorInt2, Room> _sectors = [];
    private readonly Dictionary<VectorInt2, Room> _flipSectors = [];
    private readonly VectorInt2 _firstSector = new(int.MaxValue, int.MaxValue);

    // The rooms that go.
    private readonly List<Room> _merged;

    // Whether the merge has flip rooms.
    private readonly bool _isFlipped;

    /// <summary>Initializes a new instance of the <see cref="RoomMerge"/> class.</summary>
    /// <param name="rooms">The rooms, of which a flip room stands for its base room. A sector that is in several rooms is the one of the first of them.</param>
    public RoomMerge(IReadOnlyCollection<Room> rooms)
    {
        _isFlipped = rooms.Any(static room => room.Alternated);
        Rooms = [.. rooms.Select(static room => room.AlternateBaseRoom ?? room).Distinct()];
        Kept = _isFlipped ? Rooms.First(static room => room.Alternated) : Rooms[0];
        _merged = [.. Rooms.Where(room => room != Kept)];

        foreach (Room room in Rooms)
        {
            Overlaps |= AddSectors(room, _sectors);

            if (_isFlipped)
                Overlaps |= AddSectors(room.AlternateOpposite ?? room, _flipSectors);
        }

        var lastSector = new VectorInt2(int.MinValue, int.MinValue);

        foreach (VectorInt2 position in _sectors.Keys.Concat(_flipSectors.Keys))
        {
            _firstSector = VectorInt2.Min(_firstSector, position);
            lastSector = VectorInt2.Max(lastSector, position);
        }

        // The last sector itself and a border wall on each side.
        Size = lastSector - _firstSector + new VectorInt2(3, 3);
    }

    /// <summary>Gets the rooms in the order of their priority, without the flip rooms.</summary>
    public IReadOnlyList<Room> Rooms { get; }

    /// <summary>Gets the room that takes the others in: the first room that has a flip room, otherwise the first room.</summary>
    public Room Kept { get; }

    /// <summary>Gets a value indicating whether a sector within the border walls is in several rooms.</summary>
    public bool Overlaps { get; }

    /// <summary>Gets the size of the merged room in sectors, with its border walls.</summary>
    public VectorInt2 Size { get; }

    /// <summary>
    /// Merges the rooms: the kept room gets the sectors, the objects and the portals of the others. The other rooms stay in the level, for the caller to delete, and nothing is rebuilt.
    /// </summary>
    /// <param name="level">The level of the rooms.</param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block that a cut or moved copy takes the place of, first the old one. One that is cut into several parts comes once for each.</param>
    /// <returns>The rooms whose geometry changed: the kept room and the neighbors of all of them.</returns>
    public IReadOnlyCollection<Room> Run(Level level, Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        HashSet<Room> changed = [.. Rooms.SelectMany(static room => room.Portals).Select(static portal => portal.AdjoiningRoom)];
        var area = RectangleInt2.FromLTRB(_firstSector - Kept.SectorPos - VectorInt2.One, Size - VectorInt2.One);

        if (_isFlipped)
        {
            RoomArea.Resize(Kept.AlternateOpposite, level, area,
                Rooms.Min(static room => (room.AlternateOpposite ?? room).GetLowestCorner()),
                Rooms.Max(static room => (room.AlternateOpposite ?? room).GetHighestCorner()), replaced: replaced);
        }

        RoomArea.Resize(Kept, level, area, Rooms.Min(static room => room.GetLowestCorner()), Rooms.Max(static room => room.GetHighestCorner()), replaced: replaced);

        MergeInto(level, Kept, _merged, _sectors, takeAll: !_isFlipped, replaced);

        if (_isFlipped)
            MergeInto(level, Kept.AlternateOpposite, [.. _merged.Select(static room => room.AlternateOpposite ?? room)], _flipSectors, takeAll: true, replaced);

        NeighborPortals.Fixup(level, [Kept], [Kept, .. _merged], ref changed, replaced);

        return changed;
    }

    /// <summary>
    /// Points the triggers that hold a merged room or its flip room at the kept room or at its flip room, because the content of the merged room lives on there. Without this they would be deleted with
    /// the merged room.
    /// </summary>
    /// <param name="level">The level of the rooms.</param>
    /// <returns>The rooms whose triggers changed.</returns>
    public IReadOnlyCollection<Room> PointTriggersAtKeptRoom(Level level)
    {
        var replacements = new Dictionary<Room, Room>();

        foreach (Room room in _merged)
        {
            replacements[room] = Kept;

            if (room.AlternateOpposite is { } flipRoom)
                replacements[flipRoom] = Kept.AlternateOpposite ?? Kept;
        }

        return [.. level.ReplaceRoomReferences(replacements)];
    }

    // Adds the sectors within the border walls that no room before has. Walls count too, so a wall inside a room wins over a floor of a later room.
    private static bool AddSectors(Room room, Dictionary<VectorInt2, Room> sectors)
    {
        bool overlaps = false;

        for (int x = 1; x < room.NumXSectors - 1; ++x)
        {
            for (int z = 1; z < room.NumZSectors - 1; ++z)
                overlaps |= !sectors.TryAdd(room.SectorPos + new VectorInt2(x, z), room);
        }

        return overlaps;
    }

    // Everything of a room without a flip room is needed twice, for the kept room and for its flip room, so the first of the two passes leaves copies for the second one.
    private void MergeInto(Level level, Room target, IReadOnlyList<Room> merged, Dictionary<VectorInt2, Room> sectors, bool takeAll,
        Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced)
    {
        // The new sectors would clear only those sectors of a portal between the rooms that both of them have.
        foreach (Room room in merged.Prepend(target))
        {
            foreach (PortalInstance portal in room.Portals.Where(LeadsToMergedRoom).ToList())
                room.RemoveObjectAndSingularPortalAndKeepAlive(level, portal);
        }

        foreach ((VectorInt2 position, Room source) in sectors)
        {
            if (source != target)
                CopySector(target, source, position);
        }

        foreach ((VectorInt2 position, Room source) in sectors)
        {
            if (source == target)
                continue;

            CopyBorder(target, source, position + new VectorInt2(-1, 0), Direction.PositiveX, SectorEdge.XpZn, SectorEdge.XpZp);
            CopyBorder(target, source, position + new VectorInt2(1, 0), Direction.NegativeX, SectorEdge.XnZn, SectorEdge.XnZp);
            CopyBorder(target, source, position + new VectorInt2(0, -1), Direction.PositiveZ, SectorEdge.XnZp, SectorEdge.XpZp);
            CopyBorder(target, source, position + new VectorInt2(0, 1), Direction.NegativeZ, SectorEdge.XnZn, SectorEdge.XpZn);
        }

        foreach (Room room in merged)
        {
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
            {
                PositionBasedObjectInstance placed = Take(level, room, instance, takeAll);

                placed.Position += room.WorldPos - target.WorldPos;
                target.AddObjectAndSingularPortal(level, placed);
            }
        }

        // The objects over sectors of the target itself are cut as well.
        foreach (Room room in merged.Prepend(target))
        {
            foreach (SectorBasedObjectInstance instance in room.SectorObjects.ToList())
            {
                SectorBasedObjectInstance placed = Take(level, room, instance, takeAll);

                Func<VectorInt2, bool> covers = placed is PortalInstance { Direction: not (PortalDirection.Floor or PortalDirection.Ceiling) } portal
                    ? position => IsWallOfRoom(portal.Direction, position, room, sectors)
                    : position => IsSectorOfRoom(position, room, merged, sectors);

                foreach (SectorBasedObjectInstance part in placed.SplitIntoRectangles(covers, room.SectorPos - Kept.SectorPos))
                {
                    target.AddObjectAndSingularPortal(level, part);
                    level.ExtensionParts = level.ExtensionParts.Follow(instance, part);
                    replaced?.Invoke(instance, part);
                }
            }
        }
    }

    private bool LeadsToMergedRoom(PortalInstance portal)
        => Rooms.Contains(portal.AdjoiningRoom) || Rooms.Contains(portal.AdjoiningRoom.AlternateOpposite);

    // Takes an object out of its room. A copy takes its place there when the room is needed again for the flip room, so what means the object finds it in the kept room.
    private static T Take<T>(Level level, Room room, T instance, bool takeAll)
        where T : ObjectInstance
    {
        room.RemoveObjectAndSingularPortalAndKeepAlive(level, instance);

        if (!takeAll && !room.Alternated && instance.CopyToAlternateRooms)
            room.AddObjectAndSingularPortal(level, instance.Clone());

        return instance;
    }

    private static void CopySector(Room target, Room source, VectorInt2 position)
    {
        Sector old = target.GetSector(position - target.SectorPos);
        Sector copy = source.GetSector(position - source.SectorPos).Clone();

        // The textures of the sides belong to the neighbors' walls, which CopyBorder handles.
        foreach (SectorFace face in GetFaces(old).Union(GetFaces(copy)).ToList())
        {
            if (face.GetDirection() is Direction.NegativeX or Direction.PositiveX or Direction.NegativeZ or Direction.PositiveZ)
                copy.Looks.CopyFace(face, old.Looks);
        }

        // The floor and the ceiling move whole, so a detached step half keeps its place.
        int offset = source.Position.Y - target.Position.Y;

        copy.Floor.Offset(offset);
        copy.Ceiling.Offset(offset);

        foreach (SectorVerticalPart vertical in old.GetVerticals().Union(copy.GetVerticals()))
        {
            if (vertical is SectorVerticalPart.QA or SectorVerticalPart.WS)
                continue;

            for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                copy.SetHeight(vertical, edge, copy.GetHeight(vertical, edge) + offset);
        }

        target.SetSector(position - target.SectorPos, copy);
    }

    // The faces that show something of their own: a texture or added faces.
    private static IEnumerable<SectorFace> GetFaces(Sector sector)
        => sector.GetFaceTextures().Keys.Concat(sector.Looks.AddedFaces.Select(static group => group.Target.Face));

    // The faces and the splits of the side of a sector are stored in the sector beside it, which is a border wall in the merged room or a sector of another room.
    private static void CopyBorder(Room target, Room source, VectorInt2 position, Direction side, SectorEdge first, SectorEdge second)
    {
        Sector wall = target.GetSector(position - target.SectorPos);
        Sector sourceWall = source.GetSector(position - source.SectorPos);

        for (SectorFace face = 0; face < SectorFace.Count; ++face)
        {
            if (face.GetDirection() == side)
                wall.Looks.CopyFace(face, sourceWall.Looks);
        }

        if (!wall.IsAnyWall)
            return;

        int offset = source.Position.Y - target.Position.Y;

        foreach (SectorVerticalPart vertical in sourceWall.GetVerticals())
        {
            wall.SetHeight(vertical, first, sourceWall.GetHeight(vertical, first) + offset);
            wall.SetHeight(vertical, second, sourceWall.GetHeight(vertical, second) + offset);
        }
    }

    // Whether an object of a room keeps a sector: it is the room's own one, or a border wall that is only of this room.
    private static bool IsSectorOfRoom(VectorInt2 position, Room room, IReadOnlyList<Room> merged, Dictionary<VectorInt2, Room> sectors)
    {
        if (sectors.TryGetValue(position + room.SectorPos, out Room? owner))
            return owner == room;

        return !merged.Any(other => other != room && other.WorldArea.Contains(position));
    }

    // Whether a portal in a wall keeps a sector: it is a border wall of the merged room, and the sector before it is of the room of the portal.
    private bool IsWallOfRoom(PortalDirection direction, VectorInt2 position, Room room, Dictionary<VectorInt2, Room> sectors)
    {
        VectorInt2 inLevel = position + room.SectorPos;
        VectorInt2 inMerged = inLevel - Kept.SectorPos;

        if (inMerged.X != 0 && inMerged.Y != 0 && inMerged.X != Kept.SectorSize.X - 1 && inMerged.Y != Kept.SectorSize.Y - 1)
            return false;

        if (sectors.ContainsKey(inLevel))
            return false;

        VectorInt2 before = PortalInstance.GetOppositePortalArea(direction, new RectangleInt2(position, position)).Start;

        return sectors.GetValueOrDefault(before + room.SectorPos) == room;
    }
}
