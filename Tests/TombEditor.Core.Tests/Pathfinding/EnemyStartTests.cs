using System.Numerics;
using TestSupport;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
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

    private static readonly EnemyLimits s_walker = new() { Habitat = EnemyHabitat.Land, Zone = EnemyZone.Basic, StepUp = Click, Drop = Click };
    private static readonly EnemyLimits s_swimmer = s_walker with { Habitat = EnemyHabitat.Water };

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
                    foreach (EnemyLimits limits in new[] { s_walker, s_swimmer })
                    {
                        // The sectors of TR1 and TR2 have no halves: the room below begins under all of it. In a pool of one click TR1 to TR3 find a walker in the room above.
                        bool falls = (!EngineSpec.OfOrUnknown(version).Sectors.HasTriangles || IsInHalf(opening, x, z)) && !(depth == 1 && limits == s_walker && LooksHigh(version));
                        SectorPlace start = EnemyStart.Of(hall.Room, At(s_shore, x, z), limits, flipped: false);

                        Assert.AreEqual(falls ? new SectorPlace(pool.Room, new VectorInt2(1, 1)) : new SectorPlace(hall.Room, s_shore), start, $"{name} at {x} {z} {limits.Habitat}");
                    }
                }
            }
        }
    }

    // TR1 to TR3 look for the room of an enemy two clicks over its feet, but for one that swims at its position (TRX Creature_Animate): one that walks or flies starts in the dry room over a pool of
    // one click, whichever room it is an object of.
    [TestMethod]
    public void APoolOfOneClickIsDryLandForTheWalkersOfTheFirstThreeGames()
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            (RoomBuilder hall, RoomBuilder pool, Level level) = CreateShore(version, 1, 20, RoomConnectionType.FullPortal);
            PathfindingPreview preview = PathfindingPreview.Build(level);

            foreach (EnemyLimits limits in EngineSpec.OfOrUnknown(version).Enemies.Movements.Values.Select(static movement => movement.Limits).OfType<EnemyLimits>().Distinct())
            {
                bool isInHall = LooksHigh(version) && limits.Habitat is EnemyHabitat.Land or EnemyHabitat.Air;
                string name = $"{version} {limits.Habitat} {limits.Zone}";
                SectorPlace fromHall = EnemyStart.Of(hall.Room, At(new VectorInt2(4, 4), 0.5f, 0.5f), limits, flipped: false);

                Assert.AreEqual(isInHall ? new SectorPlace(hall.Room, new VectorInt2(4, 4)) : new SectorPlace(pool.Room, new VectorInt2(2, 2)), fromHall, name);
                Assert.AreEqual(fromHall, EnemyStart.Of(pool.Room, At(new VectorInt2(2, 2), 0.5f, 0.5f), limits, flipped: false), name);

                if (isInHall && limits.Habitat == EnemyHabitat.Land)
                    Assert.AreEqual("Hall 48", Marked(preview, limits, fromHall), name);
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
        EnemyLimits limits = LimitsOfTr4(enemy);

        Assert.AreEqual(onSolidHalf, Marked(preview, limits, EnemyStart.Of(hall.Room, At(s_shore, 0.2f, 0.2f), limits, flipped: false)));
        Assert.AreEqual(overOpenHalf, Marked(preview, limits, EnemyStart.Of(hall.Room, At(s_shore, 0.8f, 0.8f), limits, flipped: false)));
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
            (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(version, 4, 20, opening);
            Assert.AreSame((falls ? pool : hall).Room, EnemyStart.Of(hall.Room, At(s_shore, 0.5f, 0.5f), s_walker, flipped: false).Room, opening.ToString());
        }
    }

    // A step along the diagonal in the floor of a pool, with the flat half so high that the game finds an enemy on it in the hall. Beside the middle of the sector and in it, the same half counts as for an opening.
    [TestMethod]
    [DataRow(DiagonalSplit.XnZn)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZn)]
    public void TheHalfOfADiagonalStepUnderTheEnemyDecides(DiagonalSplit high)
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions.Where(static version => EngineSpec.OfOrUnknown(version).Sectors.HasTriangles))
        {
            foreach (int raised in LooksHigh(version) ? new[] { 3, 4 } : [4])
            {
                (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(version, 4, 20, RoomConnectionType.FullPortal);

                pool.FloorCorners(2, 2, HeightAt(DiagonalSplit.XnZp), HeightAt(DiagonalSplit.XpZp), HeightAt(DiagonalSplit.XpZn), HeightAt(DiagonalSplit.XnZn), high.GetOpposite());

                bool isXEqualsZ = high is DiagonalSplit.XnZp or DiagonalSplit.XpZn;
                bool isHighAtLowX = high is DiagonalSplit.XnZp or DiagonalSplit.XnZn;
                bool middleIsAtLowX = !isXEqualsZ || version != TRVersion.Game.TombEngine;

                foreach ((float x, bool isAtLowX) in new[] { (0.4f, true), (0.5f, middleIsAtLowX), (0.6f, false) })
                {
                    SectorPlace start = EnemyStart.Of(hall.Room, At(new VectorInt2(4, 4), x, 0.5f), s_walker, flipped: false);
                    Assert.AreSame((isAtLowX == isHighAtLowX ? hall : pool).Room, start.Room, $"{version} raised {raised} at {x}");
                }

                int HeightAt(DiagonalSplit corner) => corner == high ? raised * Click : 0;
            }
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

        static Room StartIn(RoomBuilder room, int x, float part) => EnemyStart.Of(room.Room, At(new VectorInt2(x, 4), part, part), s_walker, flipped: false).Room;
    }

    // The bridge can be an object of either room. One under the opening, over the enemy or on another sector does not hold it.
    [TestMethod]
    [DataRow(true, 0, 0, 4, true)]
    [DataRow(true, 2, 3, 4, true)]
    [DataRow(true, 1, 0, 4, false)]
    [DataRow(true, 1, 1, 4, true)]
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

        SectorPlace start = EnemyStart.Of(hall.Room, At(new VectorInt2(4, 4), 0.5f, 0.5f) + new Vector3(0.0f, enemyClicks * Click, 0.0f), LimitsOfTr4(Baddy), flipped: false);
        Assert.AreSame((staysInHall ? hall : pool).Room, start.Room);

        Assert.AreEqual(staysInHall ? "Hall 48" : "Pool 16", Marked(PathfindingPreview.Build(level), LimitsOfTr4(Baddy), start));
    }

    // The surface of the bridge counts and not the height of its object. The enemy stands on the surface, which is so far under the object at the point, and one unit lower it is under the bridge and
    // falls. TombEngine looks from the middle of the body, so there it is the high edge that has to reach up. The numbers are those of BridgeTilt1Floor and BridgeTilt2Floor (tomb4, tomb5), of TRX objects/general/bridge.c and of GetTiltOffset (TombEngine).
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 336u, 0, 0.0f, 512, 512, 0, true)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 0.0f, 512, 512, 127, false)]
    [DataRow(TRVersion.Game.TR4, 337u, 1, 0.0f, 512, 512, 127, true)]
    [DataRow(TRVersion.Game.TR4, 338u, 1, 0.0f, 512, 512, 255, true)]
    [DataRow(TRVersion.Game.TR4, 338u, 0, 0.0f, 960, 512, 31, true)]
    [DataRow(TRVersion.Game.TR4, 338u, 0, 0.0f, 958, 512, 32, false)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 90.0f, 512, 52, 13, true)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 90.0f, 512, 972, 243, false)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 180.0f, 52, 512, 13, true)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 270.0f, 512, 972, 12, true)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 45.0f, 52, 972, 12, true)]
    [DataRow(TRVersion.Game.TR4, 337u, 0, 45.0f, 972, 52, 242, false)]
    [DataRow(TRVersion.Game.TRNG, 337u, 0, 0.0f, 512, 512, 127, false)]
    [DataRow(TRVersion.Game.TR5, 453u, 0, 0.0f, 512, 512, 255, false)]
    [DataRow(TRVersion.Game.TR5, 453u, 1, 0.0f, 512, 512, 255, true)]
    [DataRow(TRVersion.Game.TR1, 69u, 0, 0.0f, 512, 512, 128, true)]
    [DataRow(TRVersion.Game.TR2X, 119u, 0, 180.0f, 972, 512, 486, true)]
    [DataRow(TRVersion.Game.TR3, 144u, 0, 0.0f, 52, 512, 486, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, 0, 0.0f, 512, 512, 128, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, -1, 0.0f, 512, 512, 128, false)]
    [DataRow(TRVersion.Game.TombEngine, 1342u, 1, 0.0f, 512, 512, 256, true)]
    [DataRow(TRVersion.Game.TombEngine, 1344u, 2, 90.0f, 512, 512, 512, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, 1, 90.0f, 512, 52, 13, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, 0, 45.0f, 972, 52, -35, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, 1, 45.0f, 52, 972, 291, true)]
    [DataRow(TRVersion.Game.TombEngine, 1341u, -1, 45.0f, 972, 52, -35, false)]
    public void ATiltedBridgeHoldsTheEnemyWhereItsSurfaceReachesTheOpening(TRVersion.Game version, uint slot, int bridgeClicks, float rotation, int x, int z, int drop, bool staysInHall)
    {
        (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(version, 4, 20, RoomConnectionType.FullPortal);
        MoveableInstance bridge = EnemyReachRig.Moveable(slot, 4, 4);

        bridge.Position += new Vector3(0.0f, bridgeClicks * Click, 0.0f);
        bridge.RotationY = rotation;
        hall.Add(bridge);

        var surface = new Vector3(4 * Level.SectorSizeUnit + x, bridgeClicks * Click - drop, 4 * Level.SectorSizeUnit + z);

        Assert.AreSame((staysInHall ? hall : pool).Room, EnemyStart.Of(hall.Room, surface, s_walker, flipped: false).Room);
        Assert.AreSame(pool.Room, EnemyStart.Of(hall.Room, surface - Vector3.UnitY, s_walker, flipped: false).Room);
    }

    // The high edge of the ramp is level with the surface of the water. A walker stands on the ramp, a swimmer is in the water over it.
    [TestMethod]
    [DataRow(255)]
    [DataRow(100)]
    [DataRow(1)]
    public void ASwimmerOverARampStaysInThePool(int underSurface)
    {
        (RoomBuilder hall, RoomBuilder pool, _) = CreateShore(TRVersion.Game.TombEngine, 4, 20, RoomConnectionType.FullPortal);
        MoveableInstance ramp = EnemyReachRig.Moveable(1342, 4, 4);

        hall.Add(ramp);

        var position = new Vector3(4.5f * Level.SectorSizeUnit, -underSurface, 4.5f * Level.SectorSizeUnit);

        Assert.AreSame(pool.Room, EnemyStart.Of(hall.Room, position, s_swimmer, flipped: false).Room);
        Assert.AreSame(hall.Room, EnemyStart.Of(hall.Room, new Vector3(position.X, -256.0f, position.Z), s_walker, flipped: false).Room);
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

    private static bool LooksHigh(TRVersion.Game version)
        => version.Native() is TRVersion.Game.TR1 or TRVersion.Game.TR2 or TRVersion.Game.TR3;

    private static EnemyLimits LimitsOfTr4(uint enemy)
        => EngineSpec.OfOrUnknown(TRVersion.Game.TR4).Enemies.Movements[enemy].Limits!;

    // The rooms with their number of marked sectors.
    private static string Marked(PathfindingPreview preview, EnemyLimits limits, SectorPlace start)
    {
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, false, new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y));

        return string.Join(", ", EnemyReachFloorBuilder.Build(preview, area, flipped: false).Rooms.Select(static room => $"{room.Room.Name} {room.Tiles.Count}"));
    }
}
