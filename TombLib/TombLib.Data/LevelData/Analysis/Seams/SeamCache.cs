#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>
/// Keeps the findings of <see cref="SeamCheck"/> per room until its geometry changes: a room is checked again when the geometry of the room or of a room beyond one
/// of its portals was rebuilt or retextured (<see cref="RoomGeometry.Version"/>), when one of them moved, or when one of them was hidden or shown.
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

    /// <summary>
    /// Gets the faces of a room that lie next to a T-junction: the faces whose edge a junction splits, and the faces of the room that meet such an edge, whether the edge
    /// is in this room or in a room beyond a portal. The set is kept as long as the findings it was made from.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The faces, by sector and face id.</returns>
    public IReadOnlySet<SectorFaceIdentity> FacesOf(Room room)
    {
        Entry entry = EntryOf(room);

        // The editor asks once per face while it colors a room, so a set that is still current is returned without allocating.
        if (entry.Faces is { } faces && AreFacesCurrent(entry))
            return faces;

        IReadOnlyList<SeamFinding>[] beyond = [.. entry.Neighbours.Select(neighbour => EntryOf(neighbour).Findings)];
        var made = new HashSet<SectorFaceIdentity>();

        foreach (SeamFinding finding in entry.Findings)
        {
            made.Add(new SectorFaceIdentity(finding.Sector.X, finding.Sector.Y, finding.Face));
            AddMeeting(made, room, finding);
        }

        foreach (SeamFinding finding in beyond.SelectMany(static findings => findings))
            AddMeeting(made, room, finding);

        entry.Faces = made;
        entry.FacesBeyond = beyond;
        return made;
    }

    // Whether the tinted faces of an entry were made from the findings that its neighbours have now.
    private bool AreFacesCurrent(Entry entry)
    {
        if (entry.FacesBeyond is not { } used)
            return false;

        for (int index = 0; index < used.Length; index++)
        {
            if (!ReferenceEquals(used[index], EntryOf(entry.Neighbours[index]).Findings))
                return false;
        }

        return true;
    }

    private Entry EntryOf(Room room)
    {
        if (_entries.TryGetValue(room, out Entry? entry) && entry.IsCurrent())
            return entry;

        Room[] neighbours = [.. SeamCheck.Neighbours(room)];
        entry = new Entry([.. neighbours.Prepend(room).Select(Stamp.Of)], neighbours, SeamCheck.Check(room));
        _entries.AddOrUpdate(room, entry);

        return entry;
    }

    private static void AddMeeting(HashSet<SectorFaceIdentity> faces, Room room, SeamFinding finding)
    {
        foreach (SeamFace face in finding.Meeting)
        {
            if (face.Room == room)
                faces.Add(new SectorFaceIdentity(face.Sector.X, face.Sector.Y, face.Face));
        }
    }

    // The findings of a room with what they were read from, and the tinted faces made from them and from the findings of the neighbours.
    private sealed class Entry(Stamp[] stamps, Room[] neighbours, IReadOnlyList<SeamFinding> findings)
    {
        public Room[] Neighbours { get; } = neighbours;

        public IReadOnlyList<SeamFinding> Findings { get; } = findings;

        public HashSet<SectorFaceIdentity>? Faces { get; set; }

        public IReadOnlyList<SeamFinding>[]? FacesBeyond { get; set; }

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
            => new(room, room.RoomGeometry.Version, room.Position, room.Properties.Hidden);

        public bool IsCurrent()
            => Room.RoomGeometry.Version == Version && Room.Position == Position && Room.Properties.Hidden == Hidden;
    }
}
