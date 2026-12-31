using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TestSupport;

/// <summary>Builds a made-up level of any size that the level checks have work with: rooms in a square, joined by doorways, with doors, switches, triggers, items, enemies, water and uneven floors.</summary>
internal static class PlayableLevel
{
    private static readonly string[] s_pickups = ["SMALLMEDI_ITEM", "BIGMEDI_ITEM", "SHOTGUN_AMMO1_ITEM", "UZI_AMMO_ITEM", "FLARE_INV_ITEM"];

    /// <summary>Builds the level.</summary>
    /// <param name="side">The number of rooms on each side of the square.</param>
    /// <param name="roomSize">The number of sectors on each side of a room, with its walls (at least 10).</param>
    /// <param name="penned">Whether one pickup of each fifth room lies on a block that Lara does not climb.</param>
    /// <returns>The level.</returns>
    public static Level Build(int side, int roomSize = 12, bool penned = false)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var rooms = new RoomBuilder[side, side];
        int step = roomSize - 2;
        int last = roomSize - 2;

        for (int i = 0; i < side; i++)
        {
            for (int j = 0; j < side; j++)
                rooms[i, j] = builder.AddRoom($"Room {i}-{j}", roomSize, roomSize, new VectorInt3(step * i, 0, step * j), ceiling: 2560);
        }

        for (int i = 0; i < side; i++)
        {
            for (int j = 0; j < side; j++)
            {
                RoomBuilder room = rooms[i, j];
                int number = i * side + j;

                if (i + 1 < side)
                    room.Portal(new RectangleInt2(roomSize - 1, 2, roomSize - 1, 2), PortalDirection.WallPositiveX, rooms[i + 1, j].Room);

                if (j + 1 < side)
                    room.Portal(new RectangleInt2(4, roomSize - 1, 5, roomSize - 1), PortalDirection.WallPositiveZ, rooms[i, j + 1].Room);

                // Steps, a slope, a pit and a high block.
                room.Floor(new RectangleInt2(6, 4, 7, 5), 256 * (1 + number % 4)).Floor(new RectangleInt2(2, 6, 3, 7), -256 * (number % 6)).FloorSlope(new RectangleInt2(5, 7, 7, 7), Direction.PositiveX, 256);
                room.Floor(new RectangleInt2(last, last, last, last), 2048);

                if (number % 7 == 3)
                    room.Room.Properties.Type = RoomType.Water;

                if (i + 1 < side)
                {
                    MoveableInstance door = Place(room, "DOOR_TYPE1", last, 2, 270.0f);
                    MoveableInstance handle = Place(room, "SWITCH_TYPE1", 1, 4);
                    Trigger(room, 1, 4, TriggerType.Switch, handle);
                    Trigger(room, 1, 4, TriggerType.Trigger, door);
                }

                for (int k = 0; k < 3; k++)
                    Place(room, s_pickups[(number + k) % s_pickups.Length], 3 + 2 * k, 1);

                if (penned && number % 5 == 1)
                    Place(room, s_pickups[number % s_pickups.Length], last, last);

                MoveableInstance enemy = Place(room, "SKELETON", 5, 3);
                Trigger(room, 3, 3, TriggerType.Trigger, enemy);
            }
        }

        Place(rooms[0, 0], "LARA", 2, 2);

        return builder.Build();
    }

    /// <summary>Puts an object on the floor of a sector, and a wad that has it into the level.</summary>
    /// <param name="room">The room.</param>
    /// <param name="name">The name of its slot.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="rotation">The angle that it is turned by.</param>
    /// <param name="isInWads">Whether a wad of the level has it.</param>
    /// <returns>The object.</returns>
    public static MoveableInstance Place(RoomBuilder room, string name, int x, int z, float rotation = 0.0f, bool isInWads = true)
    {
        var id = new WadMoveableId(TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _)!.Value);

        if (isInWads)
            InMemoryWad.AddMoveable(room.Room.Level.Settings, id);

        return room.Add(new MoveableInstance
        {
            WadObjectId = id,
            Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, room.Room.Sectors[x, z].Floor.Max, (z + 0.5f) * Level.SectorSizeUnit),
            RotationY = rotation
        });
    }

    private static void Trigger(RoomBuilder room, int x, int z, TriggerType type, MoveableInstance target)
        => room.Add(new TriggerInstance(new RectangleInt2(x, z, x, z)) { TriggerType = type, TargetType = TriggerTargetType.Object, Target = target, Timer = new TriggerParameterUshort(0), CodeBits = 0x1F });
}
