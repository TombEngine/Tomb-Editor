using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Small levels for the spatial analysis tests, built with <see cref="LevelBuilder"/>: a corridor to shape, a bank over a pool, and rooms joined by a
/// wall portal. Floors start at 0 and ceilings at twelve clicks (3072 units), relative to their rooms.
/// </summary>
internal static class SpatialLevels
{
    /// <summary>The row of the interior of a corridor.</summary>
    public const int Row = 1;

    /// <summary>
    /// Builds a corridor of one row of sectors along X: twelve sectors with the border walls, so its open sectors are 1 to 10 on X and 1 on Z.
    /// </summary>
    /// <param name="shape">Shapes the corridor before the level is built.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The rules over the level, with the profile of the game, and the corridor.</returns>
    public static (MovementRules Rules, Room Corridor) Corridor(Action<RoomBuilder> shape, TRVersion.Game game = TRVersion.Game.TR4)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder corridor = builder.AddRoom("Corridor", 12, 3);

        shape(corridor);
        return (RulesOf(builder.Build(), game), corridor.Room);
    }

    /// <summary>
    /// Builds a dry bank (a corridor at height 0) with a pool below it: the bank floor at X 4 to 3 + <paramref name="poolWidth"/> is a portal into a
    /// water room whose surface is the bank floor and whose floor is 2048 units lower.
    /// </summary>
    /// <param name="poolWidth">The number of sectors of the pool on X.</param>
    /// <returns>The rules, the bank and the pool.</returns>
    public static (MovementRules Rules, Room Bank, Room Pool) BankAndPool(int poolWidth = 3)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder bank = builder.AddRoom("Bank", 12, 3);
        RoomBuilder pool = builder.AddRoom("Pool", poolWidth + 2, 3, new VectorInt3(3, -2048, 0), ceiling: 2048);

        pool.Room.Properties.Type = RoomType.Water;
        bank.Portal(new RectangleInt2(4, Row, 3 + poolWidth, Row), PortalDirection.Floor, pool.Room);

        return (RulesOf(builder.Build(), TRVersion.Game.TR4), bank.Room, pool.Room);
    }

    /// <summary>
    /// Builds two rooms side by side on X, joined by a wall portal over their shared rows: the west room is 8 by 5 sectors at the origin, the east room
    /// 8 by 5 sectors overlapping it by two columns, so world sector 7 is the first open column of the east room.
    /// </summary>
    /// <param name="shapeEast">Shapes the east room before the level is built.</param>
    /// <returns>The rules and the two rooms.</returns>
    public static (MovementRules Rules, Room West, Room East) TwoRooms(Action<RoomBuilder>? shapeEast = null)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder west = builder.AddRoom("West", 8, 5);
        RoomBuilder east = builder.AddRoom("East", 8, 5, new VectorInt3(6, 0, 0));

        shapeEast?.Invoke(east);
        west.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, east.Room);

        return (RulesOf(builder.Build(), TRVersion.Game.TR4), west.Room, east.Room);
    }

    /// <summary>Gets the world point in the middle of a sector of a room, at a height above its floor.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X, in the room.</param>
    /// <param name="z">The sector on Z, in the room.</param>
    /// <param name="height">The height above the floor of the room (not of the sector), in world units.</param>
    /// <returns>The world point.</returns>
    public static Vector3 Middle(Room room, int x, int z, float height)
        => new((room.Position.X + x + 0.5f) * Level.SectorSizeUnit, room.Position.Y + height, (room.Position.Z + z + 0.5f) * Level.SectorSizeUnit);

    private static MovementRules RulesOf(Level level, TRVersion.Game game)
        => new(new LevelSpace(level), MovementProfile.Default.ForGame(game));
}
