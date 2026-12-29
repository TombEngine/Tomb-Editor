using System.Numerics;
using TestSupport;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombEditor.Tests.Pathfinding;

/// <summary>
/// Where the search for an enemy starts: over an opening on the floor below, on the solid half of a sector or on a bridge in the room above, as the game takes the box of the sector in the room of the enemy.
/// </summary>
[TestClass]
public sealed class EnemyStartTests
{
    private const int Click = Level.FullClickHeight;
    // Enemies of TR4: one that climbs, one that steps up one click, and a bat and a shark.
    private const uint Baddy = 41;
    private const uint Soldier = 95;
    private const uint Bat = 90;
    private const uint Shark = 93;
    private const uint BridgeOfTr4 = 336;

    // The sector of the hall where the edge of the pool runs along the diagonal.
    private static readonly VectorInt2 s_shore = new(3, 3);

    [TestInitialize]
    public void LoadCatalog()
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(RoomConnectionType.TriangularPortalXnZn)]
    [DataRow(RoomConnectionType.TriangularPortalXpZn)]
    [DataRow(RoomConnectionType.TriangularPortalXnZp)]
    [DataRow(RoomConnectionType.TriangularPortalXpZp)]
    public void TheHalfUnderTheEnemyDecidesInEveryEngineAtEveryDepthAndHeight(RoomConnectionType opening)
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            foreach ((int depth, int height) in from depth in Enumerable.Range(1, 4) from height in new[] { -30, 0, 7, 20 } select (depth, height))
            {
                (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(version, depth, height, opening);
                string name = $"{version} depth {depth} height {height} {opening}";

                Assert.AreEqual(opening, new SectorPlace(hall.Room, s_shore).Opening, name);

                foreach ((float x, float z) in new[] { (0.3f, 0.2f), (0.2f, 0.3f), (0.8f, 0.7f), (0.7f, 0.8f), (0.2f, 0.7f), (0.3f, 0.8f), (0.8f, 0.3f), (0.7f, 0.2f) })
                {
                    // The sectors of TR1 and TR2 have no halves: the room below begins under all of it.
                    bool falls = !EngineSpec.OfOrUnknown(version).Sectors.HasTriangles || IsInHalf(opening, x, z);
                    SectorPlace start = EnemyStart.Of(hall.Room, At(s_shore, x, z), flipped: false);

                    Assert.AreEqual(falls ? new SectorPlace(pool.Room, new VectorInt2(1, 1)) : new SectorPlace(hall.Room, s_shore), start, $"{name} at {x} {z}");
                }
            }
        }
    }

    // The scene lies high up, because the classic generator takes any pool at height zero for a shallow one. The box of the shore is as low as the pool, so from two clicks on it is cut off from the hall for
    // an enemy that takes one click.
    [TestMethod]
    [DataRow(Baddy, 1, "Hall 48", "Pool 16")]
    [DataRow(Baddy, 2, "Hall 48", "Pool 16")]
    [DataRow(Baddy, 3, "Hall 48", "Pool 16")]
    [DataRow(Baddy, 4, "Hall 48", "Pool 16")]
    [DataRow(Soldier, 1, "Hall 48", "Pool 16")]
    [DataRow(Soldier, 2, "", "Pool 16")]
    [DataRow(Soldier, 4, "", "Pool 16")]
    [DataRow(Bat, 1, "Hall 48, Pool 16", "Hall 48, Pool 16")]
    [DataRow(Bat, 4, "Hall 48, Pool 16", "Hall 48, Pool 16")]
    [DataRow(Shark, 1, "Pool 16", "Pool 16")]
    [DataRow(Shark, 4, "Pool 16", "Pool 16")]
    public void TheMarkedFloorBelongsToTheHalfUnderTheEnemy(uint enemy, int depth, string onSolidHalf, string overOpenHalf)
    {
        (RoomBuilder hall, _, Level level) = CreateShore(TRVersion.Game.TR4, depth, 20, RoomConnectionType.TriangularPortalXpZp);
        PathfindingPreview preview = PathfindingPreview.Build(level);

        Assert.AreEqual(onSolidHalf, Marked(preview, enemy, EnemyStart.Of(hall.Room, At(s_shore, 0.2f, 0.2f), flipped: false)));
        Assert.AreEqual(overOpenHalf, Marked(preview, enemy, EnemyStart.Of(hall.Room, At(s_shore, 0.8f, 0.8f), flipped: false)));
    }

    // A new object is put in the middle of its sector, where the engines take one of the triangles too.
    [TestMethod]
    [DataRow(TRVersion.Game.TR3, true, false, true, false)]
    [DataRow(TRVersion.Game.TR4, true, false, true, false)]
    [DataRow(TRVersion.Game.TR5, true, false, true, false)]
    [DataRow(TRVersion.Game.TR1X, true, false, true, false)]
    [DataRow(TRVersion.Game.TombEngine, true, true, false, false)]
    [DataRow(TRVersion.Game.TR1, true, true, true, true)]
    [DataRow(TRVersion.Game.TR2, true, true, true, true)]
    public void AnEnemyInTheMiddleOfASectorBelongsToOneHalf(TRVersion.Game version, bool xnZn, bool xpZn, bool xnZp, bool xpZp)
    {
        foreach ((RoomConnectionType opening, bool falls) in new[]
        {
            (RoomConnectionType.TriangularPortalXnZn, xnZn), (RoomConnectionType.TriangularPortalXpZn, xpZn), (RoomConnectionType.TriangularPortalXnZp, xnZp), (RoomConnectionType.TriangularPortalXpZp, xpZp)
        })
        {
            (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(version, 1, 20, opening);
            Assert.AreSame((falls ? pool : hall).Room, EnemyStart.Of(hall.Room, At(s_shore, 0.5f, 0.5f), flipped: false).Room, opening.ToString());
        }
    }

    [TestMethod]
    public void AnEnemyFallsAsFarAsItsHalfIsOpen()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder bottom = builder.AddRoom("Bottom", 6, 6, ceiling: 4 * Click);
        RoomBuilder middle = builder.AddRoom("Middle", 6, 6, new VectorInt3(0, 4 * Click, 0), ceiling: 4 * Click);
        RoomBuilder top = builder.AddRoom("Top", 6, 6, new VectorInt3(0, 8 * Click, 0));
        RoomBuilder behind = builder.AddRoom("Behind", 6, 6, new VectorInt3(4, 8 * Click, 0));

        middle.Portal(new RectangleInt2(1, 1, 4, 4), PortalDirection.Floor, bottom.Room);
        top.Portal(new RectangleInt2(1, 1, 4, 4), PortalDirection.Floor, middle.Room);
        behind.Portal(new RectangleInt2(0, 1, 0, 4), PortalDirection.WallNegativeX, top.Room);
        middle.FloorCorners(4, 4, 0, Click, 0, 0);
        builder.Build();

        Assert.AreSame(bottom.Room, StartIn(top, 4, 0.2f));
        Assert.AreSame(middle.Room, StartIn(top, 4, 0.8f));

        // From the doorway of the next room it is the same place.
        Assert.AreSame(bottom.Room, StartIn(behind, 0, 0.2f));
        Assert.AreSame(middle.Room, StartIn(behind, 0, 0.8f));

        static Room StartIn(RoomBuilder room, int x, float part) => EnemyStart.Of(room.Room, At(new VectorInt2(x, 4), part, part), flipped: false).Room;
    }

    // The bridge can be an object of either room. One under the surface, over the enemy or on another sector does not hold it.
    [TestMethod]
    [DataRow(true, 0, 0, 4, true)]
    [DataRow(true, 2, 3, 4, true)]
    [DataRow(true, 1, 0, 4, true)]
    [DataRow(false, 4, 0, 4, true)]
    [DataRow(false, 3, 0, 4, false)]
    [DataRow(true, 6, 0, 4, false)]
    [DataRow(true, 0, 0, 5, false)]
    public void ABridgeOverAPoolHoldsTheEnemyInItsRoom(bool isInHall, int bridgeClicks, int enemyClicks, int bridgeX, bool staysInHall)
    {
        (RoomBuilder hall, RoomBuilder pool, Level level) = CreateShore(TRVersion.Game.TR4, 4, 20, RoomConnectionType.FullPortal);
        MoveableInstance bridge = EnemyReachRig.Moveable(BridgeOfTr4, isInHall ? bridgeX : bridgeX - 2, isInHall ? 4 : 2);

        bridge.Position += new Vector3(0.0f, bridgeClicks * Click, 0.0f);
        (isInHall ? hall : pool).Add(bridge);

        SectorPlace start = EnemyStart.Of(hall.Room, At(new VectorInt2(4, 4), 0.5f, 0.5f) + new Vector3(0.0f, enemyClicks * Click, 0.0f), flipped: false);
        Assert.AreSame((staysInHall ? hall : pool).Room, start.Room);

        Assert.AreEqual(staysInHall ? "Hall 48" : "Pool 16", Marked(PathfindingPreview.Build(level), Baddy, start));
    }

    // A hall of 8 by 8 sectors over a pool of 4 by 4, with the edge along the diagonal in one corner of the pool.
    private static (RoomBuilder Hall, RoomBuilder Pool, Level Level) CreateShore(TRVersion.Game version, int depth, int height, RoomConnectionType opening)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, height * Click, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, (height - depth) * Click, 2), ceiling: depth * Click);

        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);

        // The corner across from the open one is higher.
        if (opening != RoomConnectionType.FullPortal)
        {
            hall.FloorCorners(s_shore.X, s_shore.Y, xnZp: HeightAt(RoomConnectionType.TriangularPortalXpZn), xpZp: HeightAt(RoomConnectionType.TriangularPortalXnZn),
                xpZn: HeightAt(RoomConnectionType.TriangularPortalXnZp), xnZn: HeightAt(RoomConnectionType.TriangularPortalXpZp));
        }

        return (hall, pool, builder.Build());

        int HeightAt(RoomConnectionType openHalf) => openHalf == opening ? Click : 0;
    }

    private static bool IsInHalf(RoomConnectionType half, float x, float z) => half switch
    {
        RoomConnectionType.TriangularPortalXnZn => x + z < 1.0f,
        RoomConnectionType.TriangularPortalXpZp => x + z > 1.0f,
        RoomConnectionType.TriangularPortalXnZp => z > x,
        _ => x > z
    };

    private static Vector3 At(VectorInt2 sector, float x, float z)
        => new((sector.X + x) * Level.SectorSizeUnit, 0.0f, (sector.Y + z) * Level.SectorSizeUnit);

    // The rooms with their number of marked sectors, for an enemy of TR4.
    private static string Marked(PathfindingPreview preview, uint enemy, SectorPlace start)
    {
        EnemyLimits limits = EngineSpec.OfOrUnknown(TRVersion.Game.TR4).Enemies.Movements[enemy].Limits!;
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, false, new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y));

        return string.Join(", ", EnemyReachFloorBuilder.Build(preview, area, flipped: false).Rooms.Select(static room => $"{room.Room.Name} {room.Tiles.Count}"));
    }
}
