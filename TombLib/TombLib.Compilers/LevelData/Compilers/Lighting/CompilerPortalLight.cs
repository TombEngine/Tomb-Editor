#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Geometry;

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
    private readonly Func<Room, IReadOnlyList<Vector3>> _colorsOf;
    private readonly Func<Room, IReadOnlyList<Vector3>> _addedColorsOf;
    private readonly bool _isMatched;

    private readonly Dictionary<Room, RoomCorners> _corners = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Room, MatchedRoom> _matched = new(ReferenceEqualityComparer.Instance);

    // The place of each room in the level file, or null when the rooms can have other places now.
    private Dictionary<Room, int>? _places;

    public CompilerPortalLight(Level level, PortalLightRules<TVertex, TColor> rules, Func<Room, IReadOnlyList<Vector3>> colorsOf, Func<Room, IReadOnlyList<Vector3>> addedColorsOf)
        : base(level.Settings)
    {
        _level = level;
        _rules = rules;
        _colorsOf = colorsOf;
        _addedColorsOf = addedColorsOf;
        _isMatched = !level.Settings.FastMode;
    }

    public override IReadOnlyList<Vector3> GetColors(Room room)
    {
        IReadOnlyList<Vector3> colors = _colorsOf(room);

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

    public override IReadOnlyList<Vector3> GetAddedColors(Room room)
    {
        AddedRoomFaces? added = room.Added;

        if (added is null)
            return [];

        IReadOnlyList<Vector3> colors = _addedColorsOf(room);

        if (!_isMatched)
            return colors;

        MatchedColor[] matched = GetMatched(room).Colors;

        if (matched.Length == 0)
            return colors;

        return GetAddedColors(room, added, colors, matched.ToDictionary(static color => color.Vertex, static color => color.Light));
    }

    private Vector3[] GetAddedColors(Room room, AddedRoomFaces added, IReadOnlyList<Vector3> colors, Dictionary<int, Vector3> matched)
    {
        Vector3[] result = [.. colors];
        IReadOnlyList<Vector3> plainColors = _colorsOf(room);

        // Corners inside of their faces that are one vertex in the level file have one light: that of the last face that gives it another one. On an edge, each place has a vertex of its own.
        var vertices = new Dictionary<TVertex, int>(_rules.Geometry.Comparer);
        var lights = new Dictionary<(int Vertex, Vector3 OwnColor), Vector3>();
        var known = new HashSet<(int Vertex, Vector3 OwnColor, Vector3 Light)>();
        var inside = new List<(int Corner, int Vertex)>();

        foreach (AddedRoomFace face in added.Faces)
        {
            if (!face.Group.IsLitByRoom)
                continue;

            for (int number = face.FirstCorner; number < face.FirstCorner + face.CornerCount; number++)
            {
                AddedRoomCorner corner = added.Corners[number];
                TVertex compiled = _rules.Geometry.CreateVertex(room, corner.Position, colors[number], 0);
                Vector3? light = GetFollowerLight(room, corner, compiled, plainColors, matched);

                if (corner.IsOnBorder)
                {
                    result[number] = light ?? result[number];
                    continue;
                }

                ref int vertex = ref CollectionsMarshal.GetValueRefOrAddDefault(vertices, compiled, out bool isKnown);

                if (!isKnown)
                    vertex = vertices.Count;

                inside.Add((number, vertex));

                if (light is { } changed && known.Add((vertex, corner.OwnColor, changed)))
                    lights[(vertex, corner.OwnColor)] = changed;
            }
        }

        foreach ((int number, int vertex) in inside)
        {
            if (lights.TryGetValue((vertex, added.Corners[number].OwnColor), out Vector3 light))
                result[number] = light;
        }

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

    // The rule of PortalShadeMatcher for the corners of added faces. A corner whose face has no matched vertex keeps its light.
    private Vector3? GetFollowerLight(Room room, in AddedRoomCorner corner, TVertex compiled, IReadOnlyList<Vector3> plainColors, Dictionary<int, Vector3> matched)
    {
        bool isMatched = false;
        var light = new FollowerLight();
        RoomFaces faces = room.Drawn;

        for (int i = 0; i < 3; i++)
        {
            if (corner.Place.Weights[i] <= 0.0f)
                continue;

            int vertex = corner.Place.FirstVertex + i;
            Vector3 before = LightOf(_rules.Geometry.CreateVertex(room, faces.Positions[vertex], plainColors[vertex], 0));

            if (matched.TryGetValue(vertex, out Vector3 after))
                isMatched = true;
            else
                after = before;

            light.Add(before, after, corner.Place.Weights[i]);
        }

        if (!isMatched)
            return null;

        // As the file can hold it.
        return _rules.Colors.ToLight(_rules.Colors.FromLight(light.Get(LightOf(compiled), corner.OwnColor, corner.IsOnBorder)));
    }

    private Vector3 LightOf(TVertex vertex)
        => _rules.Colors.ToLight(_rules.ColorOf(vertex));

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

        int[] vertices = places.Count == 0 ? [] : [.. Enumerable.Range(0, room.Drawn.Positions.Count).Where(vertex => places.Contains(PlaceOf(room, vertex)))];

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
        RoomFaces faces = room.Drawn;

        foreach (WrittenRoomFace face in RoomGeometryFaces.Written(room, _level.Settings.Engine.Textures.MaxFaceSpan, reporter: null))
        {
            for (int number = 0; number < faces.CornerCount(face.Face); number++)
                Add(faces.Corner(face.Face, number), number);
        }

        if (room.Added is { } added)
        {
            foreach (int vertex in FindVerticesOfAdded(room, added))
                Add(vertex, 0);
        }

        var corners = new RoomCorners(faces, faces.Version, room.WorldPos, all, byPlace);
        _corners[room] = corners;
        return corners;

        void Add(int vertex, int corner)
        {
            ref List<int>? there = ref CollectionsMarshal.GetValueRefOrAddDefault(byPlace, PlaceOf(room, vertex), out _);
            (there ??= []).Add(all.Count);
            all.Add(new RoomCorner(vertex, corner));
        }
    }

    // The vertices of the faces of the sectors that the compiler gives to the matcher for the added faces, in its order (AddedVertexMerger): first the corners that added faces have at the same
    // place, also where the face itself is not written, and behind all others the ends of the covered faces that no face has.
    private IEnumerable<int> FindVerticesOfAdded(Room room, AddedRoomFaces added)
    {
        var known = new HashSet<int>();
        var plain = new List<int>();
        var ends = new List<int>();

        foreach (WrittenAddedFace face in RoomGeometryFaces.WrittenAdded(room, _level.Settings.Engine.Textures.MaxFaceSpan, _rules.Geometry))
        {
            if (!face.Face.Group.IsLitByRoom)
                continue;

            for (int number = 0; number < face.CornerCount; number++)
            {
                AddedRoomCorner corner = face.CornerOf(number);

                if (corner.IsPlain)
                {
                    plain.Add(corner.Place.NearestVertex);
                    continue;
                }

                if (!added.Covers(corner.Place.Face.Id) || room.Drawn.TextureOf(corner.Place.Face).TextureIsInvisible)
                    continue;

                for (int i = 0; i < 3; i++)
                {
                    if (known.Add(corner.Place.FirstVertex + i))
                        ends.Add(corner.Place.FirstVertex + i);
                }
            }
        }

        return plain.Concat(ends);
    }

    // The place in the level where the compiler writes a vertex of the faces of a room. The matcher joins the vertices of two rooms that have the same one.
    private Vector3 PlaceOf(Room room, int vertex)
        => _rules.PositionOf(_rules.Geometry.CreateVertex(room, room.Drawn.SectorPositionOf(vertex), default, 0)) + new Vector3(room.WorldPos.X, 0.0f, room.WorldPos.Z);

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
        IReadOnlyList<Vector3> light = _colorsOf(room);
        RoomFaces faces = room.Drawn;

        foreach (int vertex in meeting.Vertices)
        {
            TVertex compiled = _rules.Geometry.CreateVertex(room, faces.Positions[vertex], light[vertex], 0);

            if (numberOfVertex.TryGetValue(compiled, out int number) && rooms[own].OnPortal[number] && matcher.TryGetColor(rooms[own], number, out TColor color))
                colors.Add(new MatchedColor(vertex, _rules.Colors.ToLight(color)));
        }

        return [.. colors];
    }

    private List<TVertex> VerticesOf(MeetingRoom meeting)
    {
        var vertices = new List<TVertex>(meeting.CornersThere.Length);
        var merger = new RoomVertexMerger<TVertex>(meeting.Room, vertices, _rules.Geometry, _colorsOf(meeting.Room));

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

    /// <summary>A corner of a face that the compiler writes: the vertex in the faces of the room, and the corner of the face that it is.</summary>
    private readonly record struct RoomCorner(int Vertex, int Corner);

    /// <summary>The corners of the faces of a room in the order of the level file, and which of them lie at a place.</summary>
    private sealed record RoomCorners(RoomFaces Faces, int FacesVersion, VectorInt3 Position, List<RoomCorner> All, Dictionary<Vector3, List<int>> ByPlace)
    {
        public (PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)[]? Portals { get; set; }

        /// <summary>Tells whether the room still has the faces that the corners were read from, at the same place.</summary>
        public bool IsOf(Room room)
            => ReferenceEquals(room.Drawn, Faces) && Faces.Version == FacesVersion && room.WorldPos == Position;
    }

    /// <summary>A room that takes part where a room meets others, with all its corners and those there.</summary>
    private readonly record struct MeetingRoom(Room Room, RoomCorners Corners, RoomCorner[] CornersThere);

    /// <summary>Where a room meets others: the rooms in the order of the level file, itself among them, and the vertices of its own faces there.</summary>
    private sealed record PortalMeeting(MeetingRoom[] Rooms, int[] Vertices);

    /// <summary>The light that the compiler gives a vertex of the faces of a room.</summary>
    private readonly record struct MatchedColor(int Vertex, Vector3 Light);

    private sealed class MatchedRoom(PortalMeeting meeting, MatchedColor[] colors)
    {
        public PortalMeeting Meeting { get; } = meeting;

        public MatchedColor[] Colors { get; } = colors;

        public MatchState State { get; set; }
    }
}
