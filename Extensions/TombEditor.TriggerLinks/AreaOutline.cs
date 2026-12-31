using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// The border of the sectors of a trigger, a little above the floor so it is not half in it.
/// </summary>
internal static class AreaOutline
{
    private const float SectorSize = 1024.0f;
    private const float Lift = 12.0f;

    /// <summary>
    /// Works out the border.
    /// </summary>
    /// <param name="room">The sectors of the room.</param>
    /// <param name="area">The sectors of the trigger.</param>
    /// <returns>The lines, in units from the place of the room. Where the floor goes on straight, one line covers several sectors, and at a step there is an upright one.</returns>
    public static IReadOnlyList<(Vector3 From, Vector3 To)> Create(RoomSectors room, SectorArea area)
    {
        int left = Math.Clamp(area.X, 0, room.Width);
        int right = Math.Clamp(area.X + area.Width, 0, room.Width);
        int near = Math.Clamp(area.Z, 0, room.Length);
        int far = Math.Clamp(area.Z + area.Length, 0, room.Length);

        // The room can be smaller by now.
        if (left >= right || near >= far)
            return [];

        var lines = new List<(Vector3, Vector3)>();

        AddSide(lines, Enumerable.Range(left, right - left).SelectMany(x => GetEnds(room[x, near], static heights => (heights.SouthWest, heights.SouthEast), (x, near), (x + 1, near))));
        AddSide(lines, Enumerable.Range(near, far - near).SelectMany(z => GetEnds(room[right - 1, z], static heights => (heights.SouthEast, heights.NorthEast), (right, z), (right, z + 1))));
        AddSide(lines, Enumerable.Range(left, right - left).SelectMany(x => GetEnds(room[x, far - 1], static heights => (heights.NorthWest, heights.NorthEast), (x, far), (x + 1, far))));
        AddSide(lines, Enumerable.Range(near, far - near).SelectMany(z => GetEnds(room[left, z], static heights => (heights.SouthWest, heights.NorthWest), (left, z), (left, z + 1))));

        return lines;
    }

    private static Vector3[] GetEnds(LevelSector sector, Func<CornerHeights, (int First, int Second)> choose, (int X, int Z) first, (int X, int Z) second)
    {
        (int firstHeight, int secondHeight) = choose(sector.Floor.Heights);

        return [new Vector3(first.X * SectorSize, firstHeight + Lift, first.Z * SectorSize), new Vector3(second.X * SectorSize, secondHeight + Lift, second.Z * SectorSize)];
    }

    private static void AddSide(List<(Vector3 From, Vector3 To)> lines, IEnumerable<Vector3> points)
    {
        Vector3? start = null;
        Vector3 end = default;

        foreach (Vector3 point in points)
        {
            if (start is not { } from)
            {
                start = end = point;
                continue;
            }

            if (from != end && end != point && Vector3.Cross(end - from, point - end) != Vector3.Zero)
            {
                lines.Add((from, end));
                start = end;
            }

            end = point;
        }

        if (start is { } last && last != end)
            lines.Add((last, end));
    }
}
