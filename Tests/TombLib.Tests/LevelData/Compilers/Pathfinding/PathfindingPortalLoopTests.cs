using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding;

/// <summary>
/// Broken levels whose portals lead in a circle, or to a room that is not there: the generator ends, tells it once and gives boxes to the rest of the level. The editor does not make such portals, but a
/// damaged file can have them.
/// </summary>
[TestClass]
public class PathfindingPortalLoopTests
{
    private const int TimeLimit = 60_000;

    private static readonly VectorInt2 s_sector = new(2, 2);

    [TestMethod]
    [Timeout(TimeLimit)]
    [DataRow(TRVersion.Game.TR4, 2)]
    [DataRow(TRVersion.Game.TR4, 3)]
    [DataRow(TRVersion.Game.TR4, 5)]
    [DataRow(TRVersion.Game.TombEngine, 2)]
    [DataRow(TRVersion.Game.TombEngine, 3)]
    [DataRow(TRVersion.Game.TombEngine, 5)]
    public void WallPortalsThatLeadInACircleEnd(TRVersion.Game version, int roomCount)
    {
        // The coordinates are larger than the rooms, so each probe looks for the sector through the portals.
        Level level = Ring(version, roomCount, ceiling: Room.DefaultHeight, new VectorInt3(20, 0, 20),
            static (sector, next) => sector.WallPortal = new PortalInstance(new RectangleInt2(s_sector, s_sector), PortalDirection.WallPositiveX, next));

        AssertEnds(level);
    }

    [TestMethod]
    [Timeout(TimeLimit)]
    [DataRow(TRVersion.Game.TR4, 0)]
    [DataRow(TRVersion.Game.TR4, 20)]
    [DataRow(TRVersion.Game.TombEngine, 0)]
    [DataRow(TRVersion.Game.TombEngine, 20)]
    public void FloorPortalsThatLeadInACircleEnd(TRVersion.Game version, int place)
    {
        // The rooms have no height, so the floor of each lies on the ceiling of the next.
        Level level = Ring(version, 3, ceiling: 0, new VectorInt3(place, 0, place), static (sector, next) =>
        {
            sector.FloorPortal = new PortalInstance(new RectangleInt2(s_sector, s_sector), PortalDirection.Floor, next);
            sector.CeilingPortal = new PortalInstance(new RectangleInt2(s_sector, s_sector), PortalDirection.Ceiling, next);
        });

        AssertEnds(level);
    }

    [TestMethod]
    [Timeout(TimeLimit)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AWallPortalToARoomThatIsSomewhereElseIsAWall(TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        Room room = builder.AddRoom("Room", 6, 6).Room;
        Room elsewhere = builder.AddRoom("Elsewhere", 6, 6, new VectorInt3(40, 0, 40)).Room;

        // The probe of the sector beside it meets the portal while the box grows.
        room.Sectors[3, 2].WallPortal = new PortalInstance(new RectangleInt2(3, 2, 3, 2), PortalDirection.WallPositiveX, elsewhere);

        PathfindingData data = Generate(builder.Level, new CollectingProgressReporter());

        Assert.AreNotEqual(PathfindingData.NoBox, data.SectorBox(room, 1, 1));
        Assert.AreNotEqual(data.SectorBox(room, 2, 2), data.SectorBox(room, 3, 2));
    }

    private static void AssertEnds(Level level)
    {
        var reporter = new CollectingProgressReporter();
        PathfindingData data = Generate(level, reporter);

        Assert.AreNotEqual(PathfindingData.NoBox, data.SectorBox(level.Rooms[0]!, 1, 1), "the sectors beside the portals");
        Assert.IsTrue(reporter.Warnings.Count > 0);
        Assert.IsTrue(reporter.Warnings.Count(static warning => warning.StartsWith("Portals that lead back", StringComparison.Ordinal)) <= 1);

        // Each warning has its place, once.
        CollectionAssert.AllItemsAreUnique(data.PortalLoops.ToArray());
        Assert.AreEqual(reporter.Warnings.Distinct().Count(), data.PortalLoops.Count);

        // The preview has the rooms of the level.
        PathfindingWarning[] loops = [.. PathfindingPreview.Build(level).Warnings.Where(static warning => warning.Kind == PathfindingWarningKind.PortalLoop)];
        CollectionAssert.AreEqual(data.PortalLoops.Select(static loop => (loop.Room, loop.Sector)).ToArray(), loops.Select(static warning => (warning.Room, warning.Sector)).ToArray());
        Assert.IsTrue(loops.All(warning => level.Rooms.Contains(warning.Room)));
    }

    private static PathfindingData Generate(Level level, IProgressReporter reporter)
        => PathfindingGenerator.Generate(level.Rooms, PathfindingRules.ForGame(level.Settings.GameVersion), reporter);

    // Rooms at one place, each joined with the next one in one sector and the last one with the first.
    private static Level Ring(TRVersion.Game version, int roomCount, int ceiling, VectorInt3 position, Action<Sector, Room> join)
    {
        var builder = new LevelBuilder(version);
        Room[] rooms = [.. Enumerable.Range(0, roomCount).Select(number => builder.AddRoom("Room " + number, 6, 6, position, ceiling: ceiling).Room)];

        for (int number = 0; number < roomCount; number++)
            join(rooms[number].Sectors[s_sector.X, s_sector.Y], rooms[(number + 1) % roomCount]);

        return builder.Level;
    }
}
