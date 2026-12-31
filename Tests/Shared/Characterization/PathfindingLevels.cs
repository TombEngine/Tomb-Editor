using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TestSupport;

/// <summary>
/// Small levels built in code for the golden tests of the enemy pathfinding data (boxes, overlaps and zones): steps and slopes of each height and
/// direction, diagonal splits, walls, jumps over pits, water and shallow water, monkey swings, wall and floor portals, flip rooms, ghost blocks and the
/// flags that keep enemies out. Each level can be built for any game version, so one level runs through the generator of every engine.
/// </summary>
/// <remarks>
/// Rooms that are not joined by a portal stand at least two sectors apart, so the boxes of one never touch the boxes of another. Heights are world units
/// relative to the room (256 is one click); room positions are sectors on X and Z and world units on Y.
/// </remarks>
public static class PathfindingLevels
{
    private const int Click = Level.FullClickHeight;

    private static readonly Dictionary<string, Action<LevelBuilder>> s_levels = new(StringComparer.Ordinal)
    {
        ["Flat"] = Flat,
        ["Steps"] = builder => Lanes(builder, slopes: false),
        ["Slopes"] = builder => Lanes(builder, slopes: true),
        ["DiagonalSplits"] = DiagonalSplits,
        ["Walls"] = Walls,
        ["Jumps"] = Jumps,
        ["Water"] = Water,
        ["ShallowWater"] = ShallowWater,
        ["MonkeySwings"] = MonkeySwings,
        ["WallPortals"] = WallPortals,
        ["FloorPortals"] = FloorPortals,
        ["FlipRooms"] = FlipRooms,
        ["JoinedFlipRooms"] = JoinedFlipRooms,
        ["GhostBlocks"] = GhostBlocks,
        ["GhostBlocksOnRaisedFloors"] = GhostBlocksOnRaisedFloors,
        ["GhostBridges"] = GhostBridges,
        ["DiagonalGhostBlocks"] = DiagonalGhostBlocks,
        ["NoPathfinding"] = NoPathfinding
    };

    /// <summary>Gets the names of the levels, in a fixed order.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. s_levels.Keys];

    /// <summary>Builds one of the levels for a game version.</summary>
    /// <param name="name">The name of the level, one of <see cref="Names"/>.</param>
    /// <param name="version">The game version of the level.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no level of that name.</exception>
    public static Level Build(string name, TRVersion.Game version)
    {
        if (!s_levels.TryGetValue(name, out Action<LevelBuilder>? shape))
            throw new ArgumentOutOfRangeException(nameof(name), name, "There is no pathfinding level of that name.");

        var builder = new LevelBuilder(version);
        shape(builder);
        return builder.Build();
    }

    // One room with a flat floor: one box.
    private static void Flat(LevelBuilder builder)
        => builder.AddRoom("Flat", 6, 5);

    // For each of the four directions a room of five lanes, split by walls, each four sectors long: lane k rises by k clicks per sector, as flat steps
    // or as one even slope. A slope of three clicks or more over a sector is too steep for most enemies.
    private static void Lanes(LevelBuilder builder, bool slopes)
    {
        Direction[] directions = [Direction.PositiveX, Direction.NegativeX, Direction.PositiveZ, Direction.NegativeZ];

        for (int d = 0; d < directions.Length; d++)
        {
            Direction direction = directions[d];
            bool alongX = direction is Direction.PositiveX or Direction.NegativeX;
            RoomBuilder room = builder.AddRoom(direction.ToString(), alongX ? 6 : 11, alongX ? 11 : 6, new VectorInt3(d * 14, 0, 0), ceiling: 24 * Click);

            for (int k = 1; k <= 5; k++)
            {
                int lane = 2 * k - 1;
                RectangleInt2 area = alongX ? new RectangleInt2(1, lane, 4, lane) : new RectangleInt2(lane, 1, lane, 4);

                if (slopes)
                    room.FloorSlope(area, direction, k * Click);
                else
                    room.FloorSteps(area, direction, k * Click);

                if (k < 5)
                    room.Walls(alongX ? new RectangleInt2(1, lane + 1, 4, lane + 1) : new RectangleInt2(lane + 1, 1, lane + 1, 4));
            }
        }
    }

    // A grid of sample sectors with flat floor between them: one raised corner of one to four clicks at each corner, two raised corners on each
    // diagonal, three raised corners, diagonal floor splits of each corner with the split toggled and not, and diagonal walls of each corner.
    private static void DiagonalSplits(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom("Splits", 13, 13);
        var samples = new List<Action<int, int>>();

        foreach (DiagonalSplit corner in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            for (int clicks = 1; clicks <= 4; clicks++)
            {
                int raise = clicks * Click;
                samples.Add((x, z) => Raise(room, x, z, corner, raise, DiagonalSplit.None, toggled: false));
            }
        }

        samples.Add((x, z) => room.FloorCorners(x, z, 2 * Click, 0, 2 * Click, 0));
        samples.Add((x, z) => room.FloorCorners(x, z, 3 * Click, 0, 3 * Click, 0));
        samples.Add((x, z) => room.FloorCorners(x, z, 0, 2 * Click, 0, 2 * Click));
        samples.Add((x, z) => room.FloorCorners(x, z, 0, 3 * Click, 0, 3 * Click));
        samples.Add((x, z) => room.FloorCorners(x, z, 0, 3 * Click, 3 * Click, 3 * Click));
        samples.Add((x, z) => room.FloorCorners(x, z, 3 * Click, 0, 3 * Click, 3 * Click));
        samples.Add((x, z) => room.FloorCorners(x, z, 3 * Click, 3 * Click, 0, 3 * Click));
        samples.Add((x, z) => room.FloorCorners(x, z, 3 * Click, 3 * Click, 3 * Click, 0));

        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            samples.Add((x, z) => Raise(room, x, z, split, 4 * Click, split, toggled: false));
            samples.Add((x, z) => Raise(room, x, z, split, 4 * Click, split, toggled: true));
            samples.Add((x, z) => room.DiagonalWall(x, z, split));
        }

        for (int i = 0; i < samples.Count; i++)
            samples[i](1 + 2 * (i % 6), 1 + 2 * (i / 6));
    }

    // Interior walls: a wall segment that splits the floor and a pillar.
    private static void Walls(LevelBuilder builder)
    {
        builder.AddRoom("Walled", 10, 8)
            .Walls(new RectangleInt2(4, 1, 4, 4))
            .Walls(new RectangleInt2(7, 5, 7, 5));
    }

    // For each axis a room of lanes split by walls, each with a pit in the middle: one, two and three sectors wide and four clicks deep, one sector
    // one click deep, two sectors two clicks deep, and two sectors wide with the far side one click higher.
    private static void Jumps(LevelBuilder builder)
    {
        (int Width, int Depth, int FarRise)[] pits = [(1, 4, 0), (2, 4, 0), (3, 4, 0), (1, 1, 0), (2, 2, 0), (2, 4, 1)];

        for (int axis = 0; axis < 2; axis++)
        {
            bool alongX = axis == 0;
            int across = 2 * pits.Length + 1;
            RoomBuilder room = builder.AddRoom(alongX ? "AlongX" : "AlongZ", alongX ? 14 : across, alongX ? across : 14, new VectorInt3(axis * 20, 0, 0));

            for (int i = 0; i < pits.Length; i++)
            {
                int lane = 2 * i + 1;
                (int width, int depth, int farRise) = pits[i];

                room.Floor(Lane(alongX, lane, 5 + width, 12), farRise * Click)
                    .Floor(Lane(alongX, lane, 5, 4 + width), -depth * Click);

                if (i < pits.Length - 1)
                    room.Walls(Lane(alongX, lane + 1, 1, 12));
            }
        }
    }

    // Water across wall portals: a dry room beside a water room with the same floor height, and a dry room beside a water room one sector deeper.
    private static void Water(LevelBuilder builder)
    {
        RoomBuilder shore = builder.AddRoom("Shore", 8, 5);
        RoomBuilder lagoon = builder.AddRoom("Lagoon", 8, 5, new VectorInt3(6, 0, 0));
        RoomBuilder beach = builder.AddRoom("Beach", 8, 5, new VectorInt3(0, 0, 10));
        RoomBuilder pool = builder.AddRoom("Pool", 8, 5, new VectorInt3(6, 0, 10));

        lagoon.Room.Properties.Type = RoomType.Water;
        pool.Room.Properties.Type = RoomType.Water;
        pool.Floor(new RectangleInt2(1, 1, 6, 3), -4 * Click);

        shore.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, lagoon.Room);
        beach.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, pool.Room);
    }

    // A dry bank over four pools joined by floor portals: water one, two, three and eight clicks deep below the bank floor.
    private static void ShallowWater(LevelBuilder builder)
    {
        int[] depths = [1, 2, 3, 8];
        RoomBuilder bank = builder.AddRoom("Bank", 4 * depths.Length + 2, 3);

        for (int i = 0; i < depths.Length; i++)
        {
            int depth = depths[i] * Click;
            RoomBuilder pool = builder.AddRoom("Pool" + depths[i], 4, 3, new VectorInt3(1 + 4 * i, -depth, 0), ceiling: depth);

            pool.Room.Properties.Type = RoomType.Water;
            bank.Portal(new RectangleInt2(2 + 4 * i, 1, 3 + 4 * i, 1), PortalDirection.Floor, pool.Room);
        }
    }

    // Monkey swings: bars over a pit two sectors deep, bars over a canal of water below a floor portal (the flags of the water room count), and bars
    // over a floor portal where only the upper room has the flag.
    private static void MonkeySwings(LevelBuilder builder)
    {
        builder.AddRoom("Gym", 12, 7)
            .Flags(new RectangleInt2(4, 1, 7, 5), SectorFlags.Monkey)
            .Floor(new RectangleInt2(5, 1, 6, 5), -8 * Click);

        RoomBuilder canal = builder.AddRoom("Canal", 12, 5, new VectorInt3(0, 0, 10));
        RoomBuilder water = builder.AddRoom("CanalWater", 4, 5, new VectorInt3(4, -4 * Click, 10), ceiling: 4 * Click);

        water.Room.Properties.Type = RoomType.Water;
        canal.Flags(new RectangleInt2(3, 1, 8, 3), SectorFlags.Monkey);
        water.Flags(new RectangleInt2(1, 1, 2, 3), SectorFlags.Monkey);
        canal.Portal(new RectangleInt2(5, 1, 6, 3), PortalDirection.Floor, water.Room);

        RoomBuilder gallery = builder.AddRoom("Gallery", 8, 5, new VectorInt3(0, 0, 18));
        RoomBuilder hall = builder.AddRoom("Hall", 4, 5, new VectorInt3(2, -4 * Click, 18), ceiling: 4 * Click);

        gallery.Flags(new RectangleInt2(2, 1, 5, 3), SectorFlags.Monkey);
        gallery.Portal(new RectangleInt2(3, 1, 4, 3), PortalDirection.Floor, hall.Room);
    }

    // Wall portals: a box that runs on through a portal into the next room, a step of one click at a portal on Z, a solid portal, and three rooms that
    // meet at a corner.
    private static void WallPortals(LevelBuilder builder)
    {
        RoomBuilder west = builder.AddRoom("West", 8, 5);
        RoomBuilder east = builder.AddRoom("East", 8, 5, new VectorInt3(6, 0, 0));
        west.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, east.Room);

        RoomBuilder south = builder.AddRoom("South", 5, 8, new VectorInt3(20, 0, 0));
        RoomBuilder north = builder.AddRoom("North", 5, 8, new VectorInt3(20, 0, 6));
        north.Floor(new RectangleInt2(1, 1, 3, 6), Click);
        south.Portal(new RectangleInt2(1, 7, 3, 7), PortalDirection.WallPositiveZ, north.Room);

        RoomBuilder solidWest = builder.AddRoom("SolidWest", 8, 5, new VectorInt3(0, 0, 18));
        RoomBuilder solidEast = builder.AddRoom("SolidEast", 8, 5, new VectorInt3(6, 0, 18));
        solidWest.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, solidEast.Room, PortalOpacity.SolidFaces);

        RoomBuilder corner = builder.AddRoom("Corner", 6, 6, new VectorInt3(20, 0, 18));
        RoomBuilder cornerEast = builder.AddRoom("CornerEast", 6, 6, new VectorInt3(24, 0, 18));
        RoomBuilder cornerNorth = builder.AddRoom("CornerNorth", 6, 6, new VectorInt3(20, 0, 22));
        corner.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, cornerEast.Room);
        corner.Portal(new RectangleInt2(1, 5, 4, 5), PortalDirection.WallPositiveZ, cornerNorth.Room);
    }

    // Floor portals: an open floor portal into a dry room one sector lower, a solid floor portal into a dry room, and a solid floor portal into water.
    private static void FloorPortals(LevelBuilder builder)
    {
        PortalOpacity[] opacities = [PortalOpacity.None, PortalOpacity.SolidFaces, PortalOpacity.SolidFaces];

        for (int i = 0; i < opacities.Length; i++)
        {
            RoomBuilder upper = builder.AddRoom("Upper" + i, 8, 6, new VectorInt3(0, 0, 10 * i));
            RoomBuilder lower = builder.AddRoom("Lower" + i, 6, 6, new VectorInt3(1, -4 * Click, 10 * i), ceiling: 4 * Click);

            if (i == 2)
                lower.Room.Properties.Type = RoomType.Water;

            upper.Portal(new RectangleInt2(2, 1, 5, 4), PortalDirection.Floor, lower.Room, opacities[i]);
        }
    }

    // Flip rooms: a room whose flip room has a raised floor, and a room whose flip room is flooded and split by a wall; each beside a room without one.
    private static void FlipRooms(LevelBuilder builder)
    {
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6);
        RoomBuilder hallSide = builder.AddRoom("HallSide", 8, 6, new VectorInt3(6, 0, 0));
        builder.AddFlipRoom(hall.Room, 1).Floor(new RectangleInt2(2, 1, 4, 4), 2 * Click);
        hall.Portal(new RectangleInt2(7, 1, 7, 4), PortalDirection.WallPositiveX, hallSide.Room);

        RoomBuilder vault = builder.AddRoom("Vault", 8, 6, new VectorInt3(0, 0, 10));
        RoomBuilder vaultSide = builder.AddRoom("VaultSide", 8, 6, new VectorInt3(6, 0, 10));
        RoomBuilder flooded = builder.AddFlipRoom(vault.Room, 2).Walls(new RectangleInt2(3, 1, 3, 4));
        flooded.Room.Properties.Type = RoomType.Water;
        vault.Portal(new RectangleInt2(7, 1, 7, 4), PortalDirection.WallPositiveX, vaultSide.Room);
    }

    // Flip rooms on both sides of a portal, all of one flip map: two halls side by side, of which one has a raised floor behind the portal after the flip, and a
    // hall over a pit, which the flip fills to one click below the hall. The way through the portal exists in one of the two states only.
    private static void JoinedFlipRooms(LevelBuilder builder)
    {
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6);
        RoomBuilder side = builder.AddRoom("Side", 8, 6, new VectorInt3(6, 0, 0));

        hall.Portal(new RectangleInt2(7, 1, 7, 4), PortalDirection.WallPositiveX, side.Room);
        builder.AddFlipRoom(hall.Room, 1).Floor(new RectangleInt2(1, 1, 2, 4), Click);
        builder.AddFlipRoom(side.Room, 1).Floor(new RectangleInt2(1, 1, 3, 4), 6 * Click);

        RoomBuilder bridge = builder.AddRoom("Bridge", 9, 6, new VectorInt3(0, 0, 10));
        RoomBuilder pit = builder.AddRoom("Pit", 5, 6, new VectorInt3(2, -8 * Click, 10), ceiling: 8 * Click);

        bridge.Portal(new RectangleInt2(3, 1, 5, 4), PortalDirection.Floor, pit.Room);
        builder.AddFlipRoom(bridge.Room, 1);
        builder.AddFlipRoom(pit.Room, 1).Floor(new RectangleInt2(1, 1, 3, 4), 7 * Click);
    }

    // Ghost blocks on a flat floor: raised as a whole, one corner raised, two corners raised, lowered, a ghost block with only a ceiling over a raised
    // floor, and a lowered ceiling.
    private static void GhostBlocks(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom("Ghosts", 12, 6);

        room.Floor(new RectangleInt2(2, 4, 2, 4), 2 * Click);
        room.GhostBlock(2, 2, Surface(2 * Click, 2 * Click, 2 * Click, 2 * Click), default);
        room.GhostBlock(4, 2, Surface(3 * Click, 0, 0, 0), default);
        room.GhostBlock(6, 2, Surface(3 * Click, 3 * Click, 0, 0), default);
        room.GhostBlock(8, 2, Surface(-Click, -Click, -Click, -Click), default);
        room.GhostBlock(2, 4, default, Surface(-Click, -Click, -Click, -Click));
        room.GhostBlock(4, 4, default, Surface(-2 * Click, -2 * Click, -2 * Click, -2 * Click));
    }

    // Ghost blocks on floors that are not at the height of their room: on a floor four clicks up raised as a whole, one corner raised, with only a ceiling,
    // without offsets and lowered; on a slope; and on a diagonal step and a diagonal wall. Beside them a dry bank over a pool four clicks deep with a floor
    // of two clicks, where a ghost block raises the floor by one click, lowers it by one, and lowers only the ceiling.
    private static void GhostBlocksOnRaisedFloors(LevelBuilder builder)
    {
        RoomBuilder room = builder.AddRoom("Raised", 14, 8);

        room.Floor(new RectangleInt2(1, 1, 12, 6), 4 * Click);
        room.FloorSlope(new RectangleInt2(2, 4, 4, 4), Direction.PositiveX, Click, 4 * Click);
        room.FloorCorners(6, 4, 6 * Click, 6 * Click, 4 * Click, 6 * Click, DiagonalSplit.XnZp);
        room.FloorCorners(8, 4, 6 * Click, 6 * Click, 4 * Click, 6 * Click).DiagonalWall(8, 4, DiagonalSplit.XnZp);

        room.GhostBlock(2, 2, Surface(Click, Click, Click, Click), default);
        room.GhostBlock(4, 2, Surface(3 * Click, 0, 0, 0), default);
        room.GhostBlock(6, 2, default, Surface(-Click, -Click, -Click, -Click));
        room.GhostBlock(8, 2, default, default);
        room.GhostBlock(10, 2, Surface(-2 * Click, -2 * Click, -2 * Click, -2 * Click), default);
        room.GhostBlock(3, 4, Surface(Click, Click, Click, Click), default);
        room.GhostBlock(6, 4, Surface(Click, Click, Click, Click), default);
        room.GhostBlock(8, 4, Surface(Click, Click, Click, Click), default);

        RoomBuilder bank = builder.AddRoom("Bank", 10, 4, new VectorInt3(0, 0, 11));
        RoomBuilder pool = builder.AddRoom("Pool", 10, 4, new VectorInt3(0, -4 * Click, 11), ceiling: 4 * Click);

        pool.Room.Properties.Type = RoomType.Water;
        pool.Floor(new RectangleInt2(1, 1, 8, 2), 2 * Click);
        pool.GhostBlock(2, 1, Surface(Click, Click, Click, Click), default);
        pool.GhostBlock(4, 1, Surface(-Click, -Click, -Click, -Click), default);
        pool.GhostBlock(6, 1, default, Surface(-Click, -Click, -Click, -Click));
        bank.Portal(new RectangleInt2(1, 1, 8, 2), PortalDirection.Floor, pool.Room);
    }

    // Two rooms cut in half by a pit under an open floor portal, too deep to step out of and too wide to jump over. Ghost blocks close the portal
    // along one lane: in the first room they raise the floor over the pit by one click, in the second they lower the ceiling of the pit, so the floor over it stays level.
    private static void GhostBridges(LevelBuilder builder)
    {
        for (int i = 0; i < 2; i++)
        {
            RoomBuilder bank = builder.AddRoom(i == 0 ? "FloorBridge" : "CeilingBridge", 10, 6, new VectorInt3(0, 0, 10 * i));
            RoomBuilder pit = builder.AddRoom("Pit" + i, 6, 6, new VectorInt3(2, -8 * Click, 10 * i), ceiling: 8 * Click);

            bank.Portal(new RectangleInt2(3, 1, 6, 4), PortalDirection.Floor, pit.Room);

            for (int x = 0; x < 4; x++)
            {
                if (i == 0)
                    bank.GhostBlock(3 + x, 2, Surface(Click, Click, Click, Click), default);
                else
                    pit.GhostBlock(1 + x, 2, default, Surface(-Click, -Click, -Click, -Click));
            }
        }
    }

    // Ghost blocks with a diagonal of their own, a column for each corner that the main half can have. On a flat floor a step, one whose halves both tilt, a wall and a step of the
    // ceiling; a step and a wall on a slope; a step across a fold and a step that is drawn along the other line; and a step on a drawn one along the same line. Beside them a pit under an
    // open floor portal, where a step leaves one half of a sector open and a wall leaves the other.
    private static void DiagonalGhostBlocks(LevelBuilder builder)
    {
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
        RoomBuilder flat = builder.AddRoom("FlatGhosts", 10, 10);
        RoomBuilder shaped = builder.AddRoom("ShapedGhosts", 10, 12, new VectorInt3(13, 0, 0));
        RoomBuilder bank = builder.AddRoom("Bank", 10, 6, new VectorInt3(0, 0, 14));
        RoomBuilder pit = builder.AddRoom("Pit", 10, 6, new VectorInt3(0, -8 * Click, 14), ceiling: 8 * Click);

        bank.Portal(new RectangleInt2(1, 1, 8, 4), PortalDirection.Floor, pit.Room);

        for (int i = 0; i < splits.Length; i++)
        {
            DiagonalSplit split = splits[i];
            DiagonalSplit across = splits[(i + 1) % splits.Length];
            int x = 2 + (2 * i);
            SectorSurface tilted = Halves(split, 3, 1);
            tilted.SetHeight(split.GetDiagonalCorners().AtLowXEnd, 4 * Click);
            tilted.SetStepDiagonal(2 * Click, Click);

            flat.GhostBlock(x, 2, Halves(split, 2, 0), default);
            flat.GhostBlock(x, 4, tilted, default);
            flat.GhostWall(x, 6, split);
            flat.GhostBlock(x, 8, default, Halves(split, -2, 0));

            shaped.FloorSlope(new RectangleInt2(x, 2, x, 2), Direction.PositiveX, Click).GhostBlock(x, 2, Halves(split, 1, 0), default);
            shaped.FloorSlope(new RectangleInt2(x, 4, x, 4), Direction.PositiveX, Click).GhostWall(x, 4, split, floorRise: Click);

            SectorSurface fold = default;
            fold.SetHeight(across.GetMainCorner(), 2 * Click);
            shaped.FloorCorners(x, 6, fold.XnZp, fold.XpZp, fold.XpZn, fold.XnZn).GhostBlock(x, 6, Halves(split, 1, 0), default);

            SectorSurface step = Halves(across, 2, 0);
            shaped.FloorCorners(x, 8, step.XnZp, step.XpZp, step.XpZn, step.XnZn, across).GhostBlock(x, 8, Halves(split, 1, 0), default);

            step = Halves(split, 2, 0);
            shaped.FloorCorners(x, 10, step.XnZp, step.XpZp, step.XpZn, step.XnZn, split).GhostBlock(x, 10, Halves(split, 0, 1), default);

            bank.GhostBlock(x, 1, Halves(split, 1, 0), default);
            bank.GhostWall(x, 3, split);
        }
    }

    // The offsets of a diagonal step, in clicks: even on each half.
    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { DiagonalSplit = split };
        surface.SetHeight(main * Click);
        surface.SetHeight(split.GetApex(), step * Click);

        return surface;
    }

    // The flags that keep enemies out: a room left out of pathfinding beside one that is not, and in another room the box flag on one sector and on a
    // row, the not-walkable flag, and the box flag with a monkey swing.
    private static void NoPathfinding(LevelBuilder builder)
    {
        RoomBuilder open = builder.AddRoom("Open", 8, 5);
        RoomBuilder excluded = builder.AddRoom("Excluded", 8, 5, new VectorInt3(6, 0, 0));
        excluded.Room.Properties.FlagExcludeFromPathFinding = true;
        open.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, excluded.Room);

        builder.AddRoom("Flagged", 12, 7, new VectorInt3(0, 0, 10))
            .Flags(new RectangleInt2(3, 3, 3, 3), SectorFlags.Box)
            .Flags(new RectangleInt2(6, 1, 6, 5), SectorFlags.Box)
            .Flags(new RectangleInt2(9, 2, 9, 4), SectorFlags.NotWalkableFloor)
            .Flags(new RectangleInt2(2, 5, 2, 5), SectorFlags.Box | SectorFlags.Monkey);
    }

    private static void Raise(RoomBuilder room, int x, int z, DiagonalSplit corner, int raise, DiagonalSplit split, bool toggled)
    {
        room.FloorCorners(x, z,
            corner == DiagonalSplit.XnZp ? raise : 0,
            corner == DiagonalSplit.XpZp ? raise : 0,
            corner == DiagonalSplit.XpZn ? raise : 0,
            corner == DiagonalSplit.XnZn ? raise : 0,
            split, toggled);
    }

    private static RectangleInt2 Lane(bool alongX, int lane, int from, int to)
        => alongX ? new RectangleInt2(from, lane, to, lane) : new RectangleInt2(lane, from, lane, to);

    private static SectorSurface Surface(int xnZp, int xpZp, int xpZn, int xnZn)
        => new() { XnZp = xnZp, XpZp = xpZp, XpZn = xpZn, XnZn = xnZn };
}
