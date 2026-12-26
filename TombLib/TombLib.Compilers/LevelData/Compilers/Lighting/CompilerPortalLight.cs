#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light at portals by the rules of one compiler. For each room it takes only the vertices where rooms meet: it makes them as the compiler does, and gives them to the matcher of
/// the compiler in the order of the level file. A change of the light therefore costs the few vertices at the portals, not whole rooms.
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal sealed class CompilerPortalLight<TVertex, TColor> : PortalLight where TVertex : notnull where TColor : struct
{
    private readonly Level _level;
    private readonly PortalLightRules<TVertex, TColor> _rules;
    private readonly bool _isMatched;

    private readonly Dictionary<Room, RoomCorners> _corners = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Room, MatchedRoom> _matched = new(ReferenceEqualityComparer.Instance);

    // The place of each room in the level file, or null when the rooms can have other places now.
    private Dictionary<Room, int>? _places;

    public CompilerPortalLight(Level level, PortalLightRules<TVertex, TColor> rules) : base(level.Settings)
    {
        _level = level;
        _rules = rules;
        _isMatched = !level.Settings.FastMode;
    }

    public override IReadOnlyList<Vector3> GetColors(Room room)
    {
        List<Vector3> colors = room.RoomGeometry.VertexColors;

        if (!_isMatched)
            return colors;

        MatchedColor[] matched = GetMatched(room).Colors;

        if (matched.Length == 0)
            return colors;

        Vector3[] result = [.. colors];

        foreach ((int vertex, Vector3 light) in matched)
            result[vertex] = light;

        return result;
    }

    public override bool Refresh(Room room)
    {
        if (!_isMatched || !_matched.TryGetValue(room, out MatchedRoom? known) || known.State == MatchState.Current)
            return false;

        return !GetMatched(room).Colors.AsSpan().SequenceEqual(known.Colors);
    }

    public override void Invalidate(Room room)
    {
        _corners.Remove(room);
        _places = null;
        SetState(room, MatchState.OldRooms);

        // A room that had no vertex where others meet can have one now, and only the rooms beside it know those others. The height of a wall portal depends on both of its rooms.
        foreach (Room other in RoomsBeside(room))
        {
            SetState(other, MatchState.OldRooms);

            if (_corners.TryGetValue(other, out RoomCorners? corners))
                corners.Portals = null;
        }
    }

    public override void InvalidateLight(Room room)
        => SetState(room, MatchState.OldLight);

    private void SetState(Room room, MatchState state)
    {
        foreach (MatchedRoom matched in _matched.Values)
        {
            if (matched.State < state && Array.Exists(matched.Meeting.Rooms, meeting => ReferenceEquals(meeting.Room, room)))
                matched.State = state;
        }
    }

    private MatchedRoom GetMatched(Room room)
    {
        MatchedRoom? known = _matched.GetValueOrDefault(room);

        // A room can be drawn before somebody says that its geometry was built anew.
        if (known is null || known.State == MatchState.OldRooms || !Array.TrueForAll(known.Meeting.Rooms, static meeting => meeting.Corners.IsOf(meeting.Room)))
            return Match(room, FindMeeting(room));

        return known.State == MatchState.Current ? known : Match(room, known.Meeting);
    }

    private MatchedRoom Match(Room room, PortalMeeting meeting)
    {
        var matched = new MatchedRoom(meeting, FindColors(room, meeting));

        _matched[room] = matched;
        return matched;
    }

    // Finds the vertices of a room that meet vertices of the rooms beyond its portals, and every room that has a vertex at such a place and is reached through rooms that have one there.
    private PortalMeeting FindMeeting(Room room)
    {
        HashSet<Room> rooms = [room, .. RoomsBeside(room)];
        RoomCorners own = GetCorners(room);
        HashSet<Vector3> places = [.. own.ByPlace.Keys.Where(place => rooms.Any(other => !ReferenceEquals(other, room) && GetCorners(other).ByPlace.ContainsKey(place)))];

        if (places.Count > 0)
        {
            var unread = new Queue<Room>(rooms);

            while (unread.TryDequeue(out Room? other))
            {
                foreach (Room next in RoomsBeside(other))
                {
                    if (!rooms.Contains(next) && places.Any(GetCorners(next).ByPlace.ContainsKey) && rooms.Add(next))
                        unread.Enqueue(next);
                }
            }

            // The matcher reads the flip map of a flip room through its base room.
            foreach (Room other in rooms.ToArray())
            {
                if (CounterpartOf(other) is { } counterpart)
                    rooms.Add(counterpart);
            }
        }

        List<Vector3> positions = room.RoomGeometry.VertexPositions;
        int[] vertices = places.Count == 0 ? [] : [.. Enumerable.Range(0, positions.Count).Where(vertex => places.Contains(PlaceOf(room, positions[vertex])))];

        return new PortalMeeting([.. rooms.OrderBy(PositionInFile).Select(other => new MeetingRoom(other, GetCorners(other), CornersAt(other, places)))], vertices);
    }

    // The rooms that the matcher can join with a room: those beyond its portals and, for a flip room, those that stand for them. The other room of a flip pair gives the first colors.
    private static IEnumerable<Room> RoomsBeside(Room room)
    {
        if (CounterpartOf(room) is { } counterpart)
            yield return counterpart;

        foreach (PortalInstance portal in room.Portals)
        {
            yield return portal.AdjoiningRoom;

            if (CounterpartOf(portal.AdjoiningRoom) is { } otherCounterpart)
                yield return otherCounterpart;
        }
    }

    private static Room? CounterpartOf(Room room)
        => room.Alternated ? room.AlternateRoom ?? room.AlternateBaseRoom : null;

    // The faces of a room come in the order of the level file, and that order decides the colors.
    private RoomCorner[] CornersAt(Room room, HashSet<Vector3> places)
    {
        RoomCorners corners = GetCorners(room);
        List<int> found = [];

        foreach (Vector3 place in places)
        {
            if (corners.ByPlace.TryGetValue(place, out List<int>? there))
                found.AddRange(there);
        }

        found.Sort();
        return [.. found.Select(index => corners.All[index])];
    }

    private RoomCorners GetCorners(Room room)
    {
        if (_corners.TryGetValue(room, out RoomCorners? known) && known.IsOf(room))
            return known;

        var all = new List<RoomCorner>();
        var byPlace = new Dictionary<Vector3, List<int>>();
        List<Vector3> positions = room.RoomGeometry.VertexPositions;

        foreach (RoomGeometryFace face in RoomGeometryFaces.Written(room, _level.Settings.Engine.Textures.MaxFaceSpan, reporter: null))
        {
            Add(face.Corner0, 0);
            Add(face.Corner1, 1);
            Add(face.Corner2, 2);

            if (face.Shape == FaceShape.Quad)
                Add(face.Corner3, 3);
        }

        var corners = new RoomCorners(room.RoomGeometry, room.RoomGeometry.Version, room.WorldPos, all, byPlace);
        _corners[room] = corners;
        return corners;

        void Add(int vertex, int corner)
        {
            ref List<int>? there = ref CollectionsMarshal.GetValueRefOrAddDefault(byPlace, PlaceOf(room, positions[vertex]), out _);
            (there ??= []).Add(all.Count);
            all.Add(new RoomCorner(vertex, corner));
        }
    }

    // The place in the level where the compiler writes a point of the geometry of a room. The matcher joins the vertices of two rooms that have the same one.
    private Vector3 PlaceOf(Room room, Vector3 position)
        => _rules.PositionOf(_rules.Geometry.CreateVertex(room, position, default, 0)) + new Vector3(room.WorldPos.X, 0.0f, room.WorldPos.Z);

    private int PositionInFile(Room room)
    {
        if (_places is null)
        {
            _places = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);

            foreach (Room? other in _rules.RoomsInFileOrder(_level))
            {
                if (other is not null)
                    _places.Add(other, _places.Count);
            }
        }

        return _places.GetValueOrDefault(room, int.MaxValue);
    }

    private MatchedColor[] FindColors(Room room, PortalMeeting meeting)
    {
        if (meeting.Vertices.Length == 0)
            return [];

        var numbers = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);

        foreach (MeetingRoom other in meeting.Rooms)
            numbers.Add(other.Room, numbers.Count);

        List<TVertex>[] vertices = [.. meeting.Rooms.Select(VerticesOf)];
        ShadeMatchRoom<TColor>[] rooms = [.. meeting.Rooms.Select((other, number) => ShadeMatchRoomOf(other.Room, vertices[number], numbers))];
        var matcher = new PortalShadeMatcher<TColor>(_rules.Colors);

        matcher.Match(rooms);

        int own = numbers[room];
        var numberOfVertex = new Dictionary<TVertex, int>(_rules.Geometry.Comparer);

        for (int i = 0; i < vertices[own].Count; i++)
            numberOfVertex.Add(vertices[own][i], i);

        var colors = new List<MatchedColor>(meeting.Vertices.Length);
        RoomGeometry geometry = room.RoomGeometry;

        foreach (int vertex in meeting.Vertices)
        {
            TVertex compiled = _rules.Geometry.CreateVertex(room, geometry.VertexPositions[vertex], geometry.VertexColors[vertex], 0);

            if (numberOfVertex.TryGetValue(compiled, out int number) && rooms[own].OnPortal[number] && matcher.TryGetColor(rooms[own], number, out TColor color))
                colors.Add(new MatchedColor(vertex, _rules.Colors.ToLight(color)));
        }

        return [.. colors];
    }

    private List<TVertex> VerticesOf(MeetingRoom meeting)
    {
        var vertices = new List<TVertex>(meeting.CornersThere.Length);
        var merger = new RoomVertexMerger<TVertex>(meeting.Room, vertices, _rules.Geometry);

        foreach ((int vertex, int corner) in meeting.CornersThere)
            merger.GetOrAdd(vertex, corner);

        return vertices;
    }

    private ShadeMatchRoom<TColor> ShadeMatchRoomOf(Room room, List<TVertex> vertices, Dictionary<Room, int> numbers) => new()
    {
        InterpolationMode = room.Properties.LightInterpolationMode,
        IsWater = room.Properties.Type == RoomType.Water,
        AlternateKind = CompiledRoomHeader.AlternateKindOf(room),
        AlternateGroup = _rules.AlternateGroupOf(room),
        AlternateRoom = room.Alternated && room.AlternateRoom is { } flipRoom ? numbers[flipRoom] : -1,
        X = room.WorldPos.X,
        Z = room.WorldPos.Z,

        // A room without a vertex at one of the places is not among the rooms, and a portal to it joins nothing there.
        Portals = [.. GetPortals(room).Where(portal => numbers.ContainsKey(portal.Instance.AdjoiningRoom))
            .Select(portal => new ShadeMatchPortal(numbers[portal.Instance.AdjoiningRoom], portal.Corners, portal.Instance.Opacity))],
        Positions = [.. vertices.Select(_rules.PositionOf)],
        Colors = [.. vertices.Select(_rules.ColorOf)]
    };

    private (PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)[] GetPortals(Room room)
        => GetCorners(room).Portals ??= [.. _rules.PortalsOf(room)];

    // In the order of how much has to be worked out again.
    private enum MatchState { Current, OldLight, OldRooms }

    /// <summary>A corner of a face that the compiler writes: the vertex of the room geometry, and the corner of the face that it is.</summary>
    private readonly record struct RoomCorner(int Vertex, int Corner);

    /// <summary>The corners of the faces of a room in the order of the level file, and which of them lie at a place.</summary>
    private sealed record RoomCorners(RoomGeometry Geometry, int GeometryVersion, VectorInt3 Position, List<RoomCorner> All, Dictionary<Vector3, List<int>> ByPlace)
    {
        public (PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)[]? Portals { get; set; }

        /// <summary>Tells whether the room still has the geometry that the corners were read from, at the same place.</summary>
        public bool IsOf(Room room)
            => ReferenceEquals(room.RoomGeometry, Geometry) && Geometry.Version == GeometryVersion && room.WorldPos == Position;
    }

    /// <summary>A room that takes part where a room meets others, with all its corners and those there.</summary>
    private readonly record struct MeetingRoom(Room Room, RoomCorners Corners, RoomCorner[] CornersThere);

    /// <summary>Where a room meets others: the rooms in the order of the level file, itself among them, and the vertices of its own geometry there.</summary>
    private sealed record PortalMeeting(MeetingRoom[] Rooms, int[] Vertices);

    /// <summary>The light that the compiler gives a vertex of the room geometry.</summary>
    private readonly record struct MatchedColor(int Vertex, Vector3 Light);

    private sealed class MatchedRoom(PortalMeeting meeting, MatchedColor[] colors)
    {
        public PortalMeeting Meeting { get; } = meeting;

        public MatchedColor[] Colors { get; } = colors;

        public MatchState State { get; set; }
    }
}
