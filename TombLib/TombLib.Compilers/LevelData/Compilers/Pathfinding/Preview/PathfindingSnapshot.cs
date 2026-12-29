#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// A copy of everything that the pathfinding generator reads from a level, so the boxes can be built on another thread while the level goes on changing. It is taken on the thread that changes the
/// level, which costs a small part of the build.
/// </summary>
/// <remarks>What the generator reads is what <see cref="PathfindingInputStamp"/> counts: an input that is added to the generator belongs in the copy and in the stamp.</remarks>
public sealed class PathfindingSnapshot
{
    // A portal is drawn over many sectors of a room; only its opacity and the room behind it are read, so its area and direction do not matter in the copy.
    private static readonly RectangleInt2 s_noArea = new(0, 0, 0, 0);

    private readonly TRVersion.Game _version;
    private readonly Room?[] _rooms;
    private readonly Dictionary<Room, Room> _copies = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<Room> _toCopy = new();
    private readonly Room?[] _roomCopies;
    private readonly Lazy<ulong> _stamp;

    private PathfindingSnapshot(Level level)
    {
        _version = level.Settings.GameVersion;
        _rooms = [.. PathfindingPreview.RoomsInEngineOrder(level)];

        foreach (Room? room in _rooms)
        {
            if (room is not null)
                CopyOf(room);
        }

        // A portal of a damaged level can name a room that is not in the list, which is copied too when it is met.
        while (_toCopy.TryDequeue(out Room? room))
            Fill(_copies[room], room);

        // The flip rooms come last, because a portal to a flip room would be turned into one to its base room.
        foreach ((Room room, Room copy) in _copies)
        {
            copy.AlternateRoom = room.AlternateRoom is null ? null : _copies[room.AlternateRoom];
            copy.AlternateBaseRoom = room.AlternateBaseRoom is null ? null : _copies[room.AlternateBaseRoom];
        }

        _roomCopies = [.. _rooms.Select(room => room is null ? null : _copies[room])];
        _stamp = new Lazy<ulong>(() => PathfindingInputStamp.Of(_version, _roomCopies));
    }

    /// <summary>Copies what the generator reads from a level. Nothing may change the level meanwhile.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The copy.</returns>
    public static PathfindingSnapshot Take(Level level)
        => new(level);

    /// <summary>Tells whether nothing has changed that the generator reads, so a build would give the same boxes. It can run on any thread.</summary>
    /// <param name="last">The preview that was built before.</param>
    /// <returns><see langword="true"/> if the boxes of the preview are those of the copy.</returns>
    public bool HasBoxesOf(PathfindingPreview last)
        => last.Stamp == _stamp.Value && last.Rooms.SequenceEqual(_rooms, ReferenceEqualityComparer.Instance);

    /// <summary>Builds the pathfinding data as the compiler of the engine of the level would build it. It can run on any thread, but once only at a time.</summary>
    /// <param name="last">The preview that was built before, which is given back when nothing changed that the generator reads, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Ends the build early.</param>
    /// <returns>The data, which names the rooms of the level.</returns>
    /// <exception cref="OperationCanceledException">The build was ended early.</exception>
    public PathfindingPreview Build(PathfindingPreview? last = null, CancellationToken cancellationToken = default)
    {
        if (last is not null && HasBoxesOf(last))
            return last;

        return PathfindingPreview.Build(_version, _stamp.Value, _roomCopies, _copies.ToDictionary(static pair => pair.Value, static pair => pair.Key), cancellationToken);
    }

    private Room CopyOf(Room room)
    {
        if (_copies.TryGetValue(room, out Room? copy))
            return copy;

        copy = new Room(new Sector[room.NumXSectors, room.NumZSectors]);
        _copies.Add(room, copy);
        _toCopy.Enqueue(room);
        return copy;
    }

    private void Fill(Room copy, Room room)
    {
        var portals = new Dictionary<PortalInstance, PortalInstance>(ReferenceEqualityComparer.Instance);

        copy.Position = room.Position;
        copy.Properties.Type = room.Properties.Type;
        copy.Properties.FlagExcludeFromPathFinding = room.Properties.FlagExcludeFromPathFinding;
        copy.AlternateGroup = room.AlternateGroup;

        if (room.AlternateOpposite is { } otherState)
            CopyOf(otherState);

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                Sector sector = room.Sectors[x, z];

                copy.Sectors[x, z] = new Sector(0, 0)
                {
                    Type = sector.Type,
                    Flags = sector.Flags,
                    ForceFloorSolid = sector.ForceFloorSolid,
                    Floor = sector.Floor,
                    Ceiling = sector.Ceiling,
                    WallPortal = CopyPortal(sector.WallPortal),
                    FloorPortal = CopyPortal(sector.FloorPortal),
                    CeilingPortal = CopyPortal(sector.CeilingPortal)
                };

                // A ghost block reads its sector through its room.
                if (sector.GhostBlock is { } ghostBlock)
                    copy.AddObjectAndSingularPortal(room.Level, ghostBlock.Clone());
            }
        }

        PortalInstance? CopyPortal(PortalInstance? portal)
        {
            if (portal is null)
                return null;

            if (!portals.TryGetValue(portal, out PortalInstance? copied))
                portals.Add(portal, copied = new PortalInstance(s_noArea, portal.Direction, CopyOf(portal.AdjoiningRoom)) { Opacity = portal.Opacity });

            return copied;
        }
    }
}
