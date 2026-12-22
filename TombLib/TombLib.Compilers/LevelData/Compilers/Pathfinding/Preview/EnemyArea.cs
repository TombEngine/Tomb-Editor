#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>A zone of one kind of enemy across the level: the boxes and sectors that such an enemy can reach from each other.</summary>
/// <param name="Zone">The zone number, from 1.</param>
/// <param name="Boxes">The number of boxes of the zone.</param>
/// <param name="Sectors">The number of sectors whose box is in the zone.</param>
/// <param name="Rooms">The rooms that have such sectors, in the order the engine numbers them.</param>
public sealed record EnemyArea(int Zone, int Boxes, int Sectors, IReadOnlyList<Room> Rooms)
{
    /// <summary>Finds the zones of a kind of enemy across the level, in the order of their numbers.</summary>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="zone">The kind of enemy, one of <see cref="PathfindingPreview.Zones"/>.</param>
    /// <param name="flipped">Whether the flip maps are on: the rooms and boxes of that state count.</param>
    /// <returns>The zones that hold at least one box of that state.</returns>
    public static IReadOnlyList<EnemyArea> Of(PathfindingPreview preview, EnemyZone zone, bool flipped)
    {
        var boxes = new Dictionary<int, int>();
        var sectors = new Dictionary<int, int>();
        var rooms = new Dictionary<int, List<Room>>();

        for (int box = 0; box < preview.Data.Boxes.Count; box++)
        {
            if (!preview.Exists(box, flipped))
                continue;

            int number = preview.ZoneOf(zone, flipped, box);
            boxes[number] = boxes.GetValueOrDefault(number) + 1;
        }

        foreach (Room? room in preview.Rooms)
        {
            if (room is null || PathfindingPreview.RoomIn(room, flipped) != room)
                continue;

            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    int box = preview.BoxAt(room, x, z);

                    if (box == PathfindingData.NoBox || !preview.Exists(box, flipped))
                        continue;

                    int number = preview.ZoneOf(zone, flipped, box);
                    sectors[number] = sectors.GetValueOrDefault(number) + 1;

                    List<Room> roomsOfZone = rooms.TryGetValue(number, out List<Room>? list) ? list : rooms[number] = [];

                    if (roomsOfZone.Count == 0 || roomsOfZone[^1] != room)
                        roomsOfZone.Add(room);
                }
            }
        }

        return [.. boxes.Keys.Order().Select(number => new EnemyArea(
            number,
            boxes[number],
            sectors.GetValueOrDefault(number),
            rooms.TryGetValue(number, out List<Room>? list) ? list : []))];
    }
}
