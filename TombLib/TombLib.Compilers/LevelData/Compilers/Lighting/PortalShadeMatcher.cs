#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// Gives the vertices that rooms share at a portal one color, so the light does not jump where the rooms meet. Each vertex of a room in the box
/// of a portal (grown by one unit on its upper side, which reaches the geometry of the rooms whose portal lies one unit into the wall or above the
/// ceiling) is marked as on the portal; where it coincides with a vertex of the room beyond, the two meet. Vertices that meet, directly or by way of
/// other rooms, form a group, and the colors of a group are blended by the rules of the compiler. Rooms that only touch at a place without a portal
/// between them are in different groups there and keep their own light.
/// Rooms set to not interpolate are left alone, solid portals only match in rooms set to interpolate, and a water room and a dry room match only when
/// one of them is set to interpolate. Flipped rooms are matched after the base rooms: a flipped room takes the color its base room gave a vertex shared
/// with a room that is not flipped, instead of blending again.
/// </summary>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal sealed class PortalShadeMatcher<TColor> where TColor : struct
{
    // The number of the state in which no room is flipped; the other states have the number of their flip map, which can be -1 in a broken level.
    private const int BaseState = int.MinValue;

    private readonly ShadeColorRules<TColor> _rules;
    private readonly Dictionary<ShadeMatchRoom<TColor>, int> _firstVertices = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<int, FlipState> _states = new();

    public PortalShadeMatcher(ShadeColorRules<TColor> rules)
        => _rules = rules;

    /// <summary>Matches the colors of every room, first between the rooms that are not flipped, then for the flipped rooms.</summary>
    /// <param name="rooms">The compiled rooms, in the order whose indices the portals and flip pairs name.</param>
    /// <param name="cancellationToken">Stops the matching between two rooms.</param>
    public void Match(IReadOnlyList<ShadeMatchRoom<TColor>> rooms, CancellationToken cancellationToken = default)
    {
        int vertexCount = 0;

        foreach (ShadeMatchRoom<TColor> room in rooms)
        {
            _firstVertices.Add(room, vertexCount);
            vertexCount += room.Positions.Length;
        }

        var baseState = new FlipState(new JoinedVertices(vertexCount));

        MatchState(rooms, BaseState, baseState, baseState, cancellationToken);

        foreach (int flipMap in rooms.Where(IsFlipped).Select(room => room.AlternateGroup).Distinct())
            MatchState(rooms, flipMap, new FlipState(new JoinedVertices(baseState.Vertices)), baseState, cancellationToken);
    }

    /// <summary>Gets the color the matching gave a vertex of a room, if it gave one.</summary>
    public bool TryGetColor(ShadeMatchRoom<TColor> room, int vertex, out TColor color)
    {
        FlipState state = _states[IsFlipped(room) ? room.AlternateGroup : BaseState];
        return state.Colors.TryGetValue(ColorKeyOf(state, room, vertex, room.IsWater), out color);
    }

    /// <summary>Gets the color that a vertex of an added face has after the matching, which changed the light of the face of its sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="follower">The vertex.</param>
    /// <param name="color">The color.</param>
    /// <returns><see langword="true"/> when the matching gave one of the ends a color, so that the vertex has to follow it.</returns>
    public bool TryGetColor(ShadeMatchRoom<TColor> room, in PortalLightFollower follower, out TColor color)
    {
        bool isMatched = false;
        Vector3 light = Vector3.Zero;
        Vector3 change = Vector3.Zero;

        for (int i = 0; i < 3; i++)
        {
            int end = follower.EndAt(i);

            if (end == PortalLightFollower.NoEnd)
                continue;

            Vector3 before = _rules.ToLight(room.Colors[end]);
            Vector3 after = before;

            if (room.OnPortal[end] && TryGetColor(room, end, out TColor matched))
            {
                after = _rules.ToLight(matched);
                isMatched = true;
            }

            light += after * follower.Shares[i];
            change += (after - before) * follower.Shares[i];
        }

        if (!isMatched)
        {
            color = default;
            return false;
        }

        light *= follower.OwnColor;

        if (!follower.IsOnEdge)
        {
            // The face can lose or get light that never fell on the corner, such as that of the sun on a side that looks away from it. The corner goes no further than the face.
            Vector3 own = _rules.ToLight(room.Colors[follower.Vertex]);
            light = Vector3.Clamp(own + (follower.OwnColor * change), Vector3.Min(own, light), Vector3.Max(own, light));
        }

        color = _rules.FromLight(light);
        return true;
    }

    private static bool IsFlipped(ShadeMatchRoom<TColor> room)
        => room.AlternateKind == AlternateKind.AlternateRoom;

    // A group that reaches through a water surface has a color for its water rooms and one for its dry rooms.
    private (int Group, bool IsWater) ColorKeyOf(FlipState state, ShadeMatchRoom<TColor> room, int vertex, bool isWater)
        => (state.Vertices.GroupOf(_firstVertices[room] + vertex), isWater);

    // Matches the rooms that are in the game in one state only: all that are not flipped, or the flipped rooms of one flip map.
    private void MatchState(IReadOnlyList<ShadeMatchRoom<TColor>> rooms, int flipMap, FlipState state, FlipState baseState, CancellationToken cancellationToken)
    {
        _states.Add(flipMap, state);

        var meetings = new List<Meeting>();

        foreach (ShadeMatchRoom<TColor> room in rooms.Where(room => (IsFlipped(room) ? room.AlternateGroup : BaseState) == flipMap))
        {
            cancellationToken.ThrowIfCancellationRequested();
            FindMeetings(rooms, room, meetings);
        }

        foreach (Meeting meeting in meetings)
            state.Vertices.Join(_firstVertices[meeting.Room] + meeting.Vertex, _firstVertices[meeting.OtherRoom] + meeting.OtherVertex);

        foreach (Meeting meeting in meetings)
            BlendColors(meeting, state, baseState);
    }

    private static void FindMeetings(IReadOnlyList<ShadeMatchRoom<TColor>> rooms, ShadeMatchRoom<TColor> room, List<Meeting> meetings)
    {
        if (room.InterpolationMode == RoomLightInterpolationMode.NoInterpolate)
            return;

        foreach (ShadeMatchPortal portal in room.Portals)
        {
            if (portal.Opacity == PortalOpacity.SolidFaces && room.InterpolationMode != RoomLightInterpolationMode.Interpolate)
                continue;

            ShadeMatchRoom<TColor> otherRoom = rooms[portal.AdjoiningRoom];

            // Winroomedit swapped every flipped room with its counterpart; here each portal decides. Without flipping, normal rooms and base rooms
            // match each other. Flipped, a flipped room matches flipped rooms of its own alternate group, normal rooms and base rooms; a base room
            // beyond the portal stands for its flipped room when that is of the same group.
            if (IsFlipped(room))
            {
                if (otherRoom.AlternateKind == AlternateKind.BaseRoom && rooms[otherRoom.AlternateRoom].AlternateGroup == room.AlternateGroup)
                    otherRoom = rooms[otherRoom.AlternateRoom];

                if (IsFlipped(otherRoom) && room.AlternateGroup != otherRoom.AlternateGroup)
                    continue;
            }
            else if (IsFlipped(otherRoom))
            {
                continue;
            }

            if (otherRoom.InterpolationMode == RoomLightInterpolationMode.NoInterpolate)
                continue;

            // TRLE did not match a water room with a dry room; the interpolation mode of either room can ask for it.
            bool isWaterAndDryPair = room.IsWater ^ otherRoom.IsWater;

            if (isWaterAndDryPair &&
                room.InterpolationMode != RoomLightInterpolationMode.Interpolate &&
                otherRoom.InterpolationMode != RoomLightInterpolationMode.Interpolate)
            {
                continue;
            }

            FindMeetings(room, otherRoom, portal, meetings);
        }
    }

    private static void FindMeetings(ShadeMatchRoom<TColor> room, ShadeMatchRoom<TColor> otherRoom, ShadeMatchPortal portal, List<Meeting> meetings)
    {
        IReadOnlyList<VectorInt3> corners = portal.Corners;

        int x1 = corners[0].X;
        int y1 = corners[0].Y;
        int z1 = corners[0].Z;

        int x2 = x1 + 1;
        int y2 = y1 + 1;
        int z2 = z1 + 1;

        for (int i = 1; i < 4; i++)
        {
            if (corners[i].X < x1)
                x1 = corners[i].X;
            else if (corners[i].X > x2)
                x2 = corners[i].X + 1;

            if (corners[i].Y < y1)
                y1 = corners[i].Y;
            else if (corners[i].Y > y2)
                y2 = corners[i].Y + 1;

            if (corners[i].Z < z1)
                z1 = corners[i].Z;
            else if (corners[i].Z > z2)
                z2 = corners[i].Z + 1;
        }

        for (int i = 0; i < room.Positions.Length; i++)
        {
            Vector3 position = room.Positions[i];

            bool inBox = position.X >= x1 && position.X <= x2 && position.Y >= y1 && position.Y <= y2 && position.Z >= z1 && position.Z <= z2;

            if (!inBox)
                continue;

            room.OnPortal[i] = true;

            if (room.UnmatchedVertices.Contains(i))
                continue;

            for (int j = 0; j < otherRoom.Positions.Length; j++)
            {
                Vector3 otherPosition = otherRoom.Positions[j];

                bool coincides = room.X + position.X == otherRoom.X + otherPosition.X &&
                                 position.Y == otherPosition.Y &&
                                 room.Z + position.Z == otherRoom.Z + otherPosition.Z;

                if (coincides && !otherRoom.UnmatchedVertices.Contains(j))
                    meetings.Add(new Meeting(room, i, otherRoom, j));
            }
        }
    }

    private void BlendColors(Meeting meeting, FlipState state, FlipState baseState)
    {
        (ShadeMatchRoom<TColor> room, int vertex, ShadeMatchRoom<TColor> otherRoom, int otherVertex) = meeting;
        TColor otherColor = otherRoom.Colors[otherVertex];

        (int Group, bool IsWater) key = ColorKeyOf(state, room, vertex, room.IsWater);

        // A flipped room does not blend with a room that is not flipped: it takes the color its base room has there, so the vertex does not
        // end half way between two transitions.
        if (IsFlipped(room) && !IsFlipped(otherRoom))
        {
            state.Colors[key] = baseState.Colors.TryGetValue(ColorKeyOf(baseState, otherRoom, otherVertex, room.IsWater), out TColor baseColor) ? baseColor : otherColor;
            return;
        }

        if (!state.Colors.TryGetValue(key, out TColor reference))
            reference = room.Colors[vertex];

        // This is no mean of the rooms. Each meeting halves the color so far and adds half of the color of the other room, once from each side of the portal and in
        // the order of the rooms. Of two rooms, the one that comes first in the level ends with three quarters and the other one with a quarter. With more rooms, the
        // one that is blended last has at least half. It stays like this on purpose: a true mean would change the light at the portals of every level that is
        // compiled again.
        state.Colors[key] = _rules.Blend(otherColor, reference);
    }

    /// <summary>A vertex of a room that coincides with a vertex of the room beyond one of its portals.</summary>
    private readonly record struct Meeting(ShadeMatchRoom<TColor> Room, int Vertex, ShadeMatchRoom<TColor> OtherRoom, int OtherVertex);

    /// <summary>The groups of vertices that meet while one flip map is on, or none, and the colors that the groups got.</summary>
    private sealed class FlipState(JoinedVertices vertices)
    {
        public JoinedVertices Vertices { get; } = vertices;

        public Dictionary<(int Group, bool IsWater), TColor> Colors { get; } = new();
    }
}
