#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>
/// Keeps the findings of <see cref="SeamCheck"/> per room until its geometry changes: a room is checked again when the geometry of the room or of a room beyond one
/// of its portals was rebuilt or retextured (<see cref="RoomFaces.Version"/>), when one of them moved, or when one of them was hidden or shown.
/// </summary>
/// <remarks>The cache holds its rooms weakly, so the rooms of a closed level go with it. It is not thread safe.</remarks>
public sealed class SeamCache
{
    private readonly ConditionalWeakTable<Room, Entry> _entries = new();

    /// <summary>Gets the findings of a room, checking it again only when its geometry or that of a neighbour changed.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The findings, as <see cref="SeamCheck.Check(Room)"/> answers them.</returns>
    public IReadOnlyList<SeamFinding> Get(Room room)
        => EntryOf(room).Findings;

    /// <summary>Gets the faces of a room whose edge a T-junction splits: the ones that need the fix. The set is kept as long as the findings it was made from.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The faces, by sector and face id.</returns>
    public IReadOnlySet<SectorFaceIdentity> FacesOf(Room room)
    {
        Entry entry = EntryOf(room);

        return entry.Faces ??= [.. entry.Findings.Select(static finding => new SectorFaceIdentity(finding.Sector.X, finding.Sector.Y, finding.Face))];
    }

    private Entry EntryOf(Room room)
    {
        if (_entries.TryGetValue(room, out Entry? entry) && entry.IsCurrent())
            return entry;

        Room[] neighbours = [.. SeamCheck.Neighbours(room)];
        entry = new Entry([.. neighbours.Prepend(room).Select(Stamp.Of)], SeamCheck.Check(room));
        _entries.AddOrUpdate(room, entry);

        return entry;
    }

    // The findings of a room with what they were read from, and the faces of the findings.
    private sealed class Entry(Stamp[] stamps, IReadOnlyList<SeamFinding> findings)
    {
        public IReadOnlyList<SeamFinding> Findings { get; } = findings;

        public HashSet<SectorFaceIdentity>? Faces { get; set; }

        public bool IsCurrent()
        {
            foreach (Stamp stamp in stamps)
            {
                if (!stamp.IsCurrent())
                    return false;
            }

            return true;
        }
    }

    // What the findings of a room were read from, for one of the rooms involved: the room or a neighbour beyond its portals.
    private readonly record struct Stamp(Room Room, int Version, VectorInt3 Position, bool Hidden)
    {
        public static Stamp Of(Room room)
            => new(room, room.Drawn.Version, room.Position, room.Properties.Hidden);

        public bool IsCurrent()
            => Room.Drawn.Version == Version && Room.Position == Position && Room.Properties.Hidden == Hidden;
    }
}
