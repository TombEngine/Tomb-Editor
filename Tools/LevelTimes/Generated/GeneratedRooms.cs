using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace LevelTimes.Generated;

/// <summary>Adds the rooms of a generated level: floors of seven by seven rooms that fill the map, joined by portals, with steps, slopes, walls, lights and objects.</summary>
internal static class GeneratedRooms
{
    private const int RoomsPerSide = 7;
    private const int Click = Level.FullClickHeight;
    private const int LayerHeight = 16 * Click;

    // The number of sectors of a side of the map.
    private const int MapSize = 100;

    /// <summary>Adds the rooms, their portals and their objects.</summary>
    public static List<RoomBuilder> Add(LevelBuilder builder, LevelSize size)
    {
        var random = new Random(41);
        int[] widths = Sides(random);
        int[] depths = Sides(random);
        var grid = new RoomBuilder[size.Layers, RoomsPerSide, RoomsPerSide];
        var rooms = new List<RoomBuilder>();

        for (int layer = 0; layer < size.Layers; layer++)
        {
            for (int column = 0; column < RoomsPerSide; column++)
            {
                for (int row = 0; row < RoomsPerSide; row++)
                {
                    // Neighbors share their border walls.
                    var position = new VectorInt3(widths.Take(column).Sum(width => width - 2), layer * LayerHeight, depths.Take(row).Sum(depth => depth - 2));
                    RoomBuilder room = builder.AddRoom($"Room {layer} {column} {row}", widths[column], depths[row], position, ceiling: LayerHeight);

                    Shape(room, size.SectorsPerShape, random);
                    grid[layer, column, row] = room;
                    rooms.Add(room);
                }
            }
        }

        var flipped = new List<RoomBuilder>();

        for (int i = 0; i < size.FlipRooms; i++)
        {
            RoomBuilder flip = builder.AddFlipRoom(rooms[i * (rooms.Count / size.FlipRooms) + 2].Room, (short)i);
            Shape(flip, size.SectorsPerShape, random);
            flipped.Add(flip);
        }

        Join(grid, random);

        foreach (RoomBuilder room in rooms.Concat(flipped))
            Light(room, random);

        Place(builder.Level, rooms, size, random);
        return rooms;
    }

    // The sides of the rooms along one side of the map, borders included, which together fill the map.
    private static int[] Sides(Random random)
    {
        int[] sides = Enumerable.Range(0, RoomsPerSide).Select(_ => random.Next(10, 21)).ToArray();

        while (sides.Sum(side => side - 2) != MapSize - 2)
        {
            int index = random.Next(RoomsPerSide);
            sides[index] = Math.Clamp(sides[index] + Math.Sign(MapSize - 2 - sides.Sum(side => side - 2)), 10, 20);
        }

        return sides;
    }

    // The middle of a room stays flat, for the portals to the rooms above and below.
    private static RectangleInt2 Middle(Room room)
        => new(room.NumXSectors / 2 - 1, room.NumZSectors / 2 - 1, room.NumXSectors / 2 + 1, room.NumZSectors / 2 + 1);

    private static void Shape(RoomBuilder builder, int sectorsPerShape, Random random)
    {
        Room room = builder.Room;
        Direction[] directions = [Direction.PositiveX, Direction.NegativeX, Direction.PositiveZ, Direction.NegativeZ];
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
        int count = room.NumXSectors * room.NumZSectors / sectorsPerShape;

        for (int i = 0; i < count; i++)
        {
            int x = random.Next(1, room.NumXSectors - 3);
            int z = random.Next(1, room.NumZSectors - 3);
            var area = new RectangleInt2(x, z, x + random.Next(2), z + random.Next(2));

            if (area.Intersects(Middle(room)))
                continue;

            switch (random.Next(8))
            {
                case 0:
                    builder.FloorSlope(area, directions[random.Next(4)], Click * random.Next(1, 3));
                    break;

                case 1:
                    builder.FloorSteps(area, directions[random.Next(4)], Click, Click);
                    break;

                case 2:
                    builder.Walls(area);
                    break;

                case 3:
                    int height = random.Next(1, 4) * Click;
                    builder.FloorCorners(x, z, height, height, height, height, splits[random.Next(4)]);
                    break;

                case 4:
                    builder.Ceiling(area, LayerHeight - random.Next(1, 5) * Click);
                    break;

                case 5:
                    builder.CeilingSlope(area, directions[random.Next(4)], Click, LayerHeight - 3 * Click);
                    break;

                default:
                    builder.Floor(area, random.Next(1, 6) * Click);
                    break;
            }
        }
    }

    private static void Join(RoomBuilder[,,] grid, Random random)
    {
        for (int layer = 0; layer < grid.GetLength(0); layer++)
        {
            for (int column = 0; column < RoomsPerSide; column++)
            {
                for (int row = 0; row < RoomsPerSide; row++)
                {
                    RoomBuilder room = grid[layer, column, row];
                    int lastX = room.Room.NumXSectors - 1;
                    int lastZ = room.Room.NumZSectors - 1;

                    if (column + 1 < RoomsPerSide && random.Next(5) > 0)
                        room.Portal(new RectangleInt2(lastX, 1, lastX, lastZ - 1), PortalDirection.WallPositiveX, grid[layer, column + 1, row].Room);

                    if (row + 1 < RoomsPerSide && random.Next(5) > 0)
                        room.Portal(new RectangleInt2(1, lastZ, lastX - 1, lastZ), PortalDirection.WallPositiveZ, grid[layer, column, row + 1].Room);

                    if (layer == 0 || random.Next(3) == 0)
                        continue;

                    RoomBuilder below = grid[layer - 1, column, row];
                    room.Portal(Middle(room.Room), PortalDirection.Floor, below.Room);

                    if (layer == 1 && random.Next(3) == 0)
                    {
                        foreach (Room version in below.Room.Versions)
                            version.Properties.Type = RoomType.Water;
                    }
                }
            }
        }
    }

    private static void Light(RoomBuilder builder, Random random)
    {
        LightType[] types = [LightType.Point, LightType.Point, LightType.Spot, LightType.Shadow];

        builder.Room.Properties.AmbientLight = new Vector3(random.Next(10, 40), random.Next(10, 40), random.Next(10, 40)) / 100.0f;

        for (int i = 0; i < 4; i++)
        {
            builder.Add(new LightInstance(types[i])
            {
                Position = Spot(builder.Room, random) + new Vector3(0.0f, 5.0f * Click, 0.0f),
                Color = new Vector3(random.Next(40, 200), random.Next(40, 200), random.Next(40, 200)) / 100.0f,
                InnerRange = 1.0f,
                OuterRange = random.Next(3, 9),
                RotationX = -60.0f,
                RotationY = random.Next(360)
            });
        }
    }

    private static void Place(Level level, List<RoomBuilder> rooms, LevelSize size, Random random)
    {
        rooms[0].Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Spot(rooms[0].Room, random) });

        for (int i = 0; i < size.Objects; i++)
        {
            RoomBuilder room = rooms[random.Next(rooms.Count)];
            Vector3 position = Spot(room.Room, random);

            // A third are moveables, and every fourth of these has a trigger.
            if (i % 3 == 0)
            {
                MoveableInstance item = room.Add(new MoveableInstance { WadObjectId = GeneratedWads.Moveable(1 + random.Next(size.Moveables - 1)), Position = position, RotationY = random.Next(360) });

                if (i % 12 == 0)
                {
                    int x = random.Next(1, room.Room.NumXSectors - 1);
                    int z = random.Next(1, room.Room.NumZSectors - 1);

                    room.Add(new TriggerInstance(new RectangleInt2(x, z, x, z))
                    {
                        TriggerType = TriggerType.Trigger,
                        TargetType = TriggerTargetType.Object,
                        Target = item,
                        Timer = new TriggerParameterUshort(0)
                    });
                }
            }
            else
            {
                room.Add(new StaticInstance { WadObjectId = new WadStaticId((uint)random.Next(size.Statics)), Position = position, RotationY = random.Next(360) });
            }
        }

        for (int i = 0; i < size.Sounds / 5; i++)
        {
            RoomBuilder room = rooms[random.Next(rooms.Count)];
            room.Add(new SoundSourceInstance { Position = Spot(room.Room, random), SoundId = random.Next(size.Sounds), PlayMode = SoundSourcePlayMode.Always });
        }
    }

    // The middle of a sector of the floor of a room.
    private static Vector3 Spot(Room room, Random random)
    {
        int x = random.Next(1, room.NumXSectors - 1);
        int z = random.Next(1, room.NumZSectors - 1);

        return new Vector3((x + 0.5f) * Level.SectorSizeUnit, room.Sectors[x, z].Floor.Max, (z + 0.5f) * Level.SectorSizeUnit);
    }
}
