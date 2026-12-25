using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The zone grid of a kind of enemy on the lanes of the pathfinding levels: room PositiveX holds five lanes at z 1, 3, 5, 7 and 9, each four sectors
/// long (x 1 to 4), rising by k clicks per sector on lane k, as flat steps or as one even slope.
/// </summary>
[TestClass]
public class EnemyZoneMapTests
{
    [TestMethod]
    public void OnStepsTheZonesFollowTheStepEachKindOfEnemyClimbs()
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            (PathfindingPreview preview, Room room) = Lanes("Steps", version);

            // Basic enemies climb one click, humans a sector, flyers anything.
            Assert.AreEqual("1 4 4 4 4", ZonesPerLane(preview, room, EnemyZone.Basic), version + " basic");
            Assert.AreEqual("1 1 1 1 4", ZonesPerLane(preview, room, EnemyZone.Human), version + " human");
            Assert.AreEqual("1 1 1 1 1", ZonesPerLane(preview, room, EnemyZone.Flyer), version + " flyer");
        }
    }

    [TestMethod]
    public void OnSlopesTheSteepLanesAreSlopeBoxesBeforeTR3_NoBoxesFromTR3On_AndSlopeBoxesInTombEngine()
    {
        // A slope of three clicks or more over a sector is steep. Before TR3 a steep floor is a slope box that no ground zone enters, from TR3 on a dry
        // steep floor is in no box, and TombEngine keeps slope boxes that only flyers, swimmers and amphibious enemies cross.
        (PathfindingPreview tr2, Room tr2Room) = Lanes("Slopes", TRVersion.Game.TR2);
        Assert.AreEqual("1 4 4 4 4", ZonesPerLane(tr2, tr2Room, EnemyZone.Basic));
        Assert.AreEqual("1 1 4 4 4", ZonesPerLane(tr2, tr2Room, EnemyZone.Human));
        Assert.AreEqual("1 1 1 1 1", ZonesPerLane(tr2, tr2Room, EnemyZone.Flyer));

        (PathfindingPreview tr4, Room tr4Room) = Lanes("Slopes", TRVersion.Game.TR4);
        EnemyZoneMapView tr4Map = EnemyZoneMap.Render(tr4, tr4Room, null, EnemyZone.Flyer, flipped: false);
        Assert.AreEqual("1 1 0 0 0", ZonesPerLane(tr4, tr4Room, EnemyZone.Flyer));
        Assert.AreEqual(EnemyZoneMap.NoBox, Cell(tr4Map, 2, 5));
        Assert.IsTrue(tr4Map.Layer.Legend.Any(static entry => entry.Symbol == "-"), "the legend explains the floor in no box");

        (PathfindingPreview tombEngine, Room tombEngineRoom) = Lanes("Slopes", TRVersion.Game.TombEngine);
        Assert.AreEqual("1 1 4 4 4", ZonesPerLane(tombEngine, tombEngineRoom, EnemyZone.Human));
        Assert.AreEqual("1 1 1 1 1", ZonesPerLane(tombEngine, tombEngineRoom, EnemyZone.Flyer));
        Assert.AreEqual("1 1 1 1 1", ZonesPerLane(tombEngine, tombEngineRoom, EnemyZone.Water));
        Assert.IsTrue(EnemyZoneMap.Render(tombEngine, tombEngineRoom, null, EnemyZone.Human, flipped: false).Areas.Any(static area => area.Slope));
    }

    [TestMethod]
    public void TheGridHasTheRowsOfTheTextMap_AndTheLegendAndAreasDescribeEverySymbolOnce()
    {
        (PathfindingPreview preview, Room room) = Lanes("Steps", TRVersion.Game.TR4);
        var window = new RectangleInt2(0, 0, 5, 4);
        EnemyZoneMapView view = EnemyZoneMap.Render(preview, room, window, EnemyZone.Basic, flipped: false, laraZone: preview.ZoneOf(EnemyZone.Basic, false, preview.BoxAt(room, 1, 1)));
        RoomMapView plan = RoomTextMap.Render(room, window, [RoomMapLayer.Plan]);

        Assert.AreEqual("basicZones", view.Layer.Name);
        Assert.AreEqual(plan.Layers[0].Rows[0], view.Layer.Rows[0], "the columns are named as in the text map");
        CollectionAssert.AreEqual(plan.Layers[0].Rows.Select(static row => row[..4]).ToArray(), view.Layer.Rows.Select(static row => row[..4]).ToArray(), "the rows are labelled as in the text map");

        string[] symbols = [.. view.Layer.Rows.Skip(1).SelectMany(static row => row[4..].Split(' ', StringSplitOptions.RemoveEmptyEntries)).Distinct().Order()];
        CollectionAssert.AreEqual(symbols, view.Layer.Legend.Select(static entry => entry.Symbol).Order().ToArray(), "every symbol has one legend entry");

        EnemyZoneMapArea lara = view.Areas.Single(static area => area.Lara);
        Assert.AreEqual('A', lara.Symbol);
        StringAssert.Contains(view.Layer.Legend.Single(static entry => entry.Symbol == "A").Meaning, "Lara's zone");

        foreach (EnemyZoneMapArea area in view.Areas)
        {
            int covered = 0;

            foreach (RectangleInt2 rectangle in area.Sectors)
            {
                for (int x = rectangle.X0; x <= rectangle.X1; x++)
                {
                    for (int z = rectangle.Y0; z <= rectangle.Y1; z++)
                    {
                        Assert.AreEqual(area.Symbol, Cell(view, x, z), $"sector ({x}, {z}) of the rectangles of {area.Symbol}");
                        covered++;
                    }
                }
            }

            Assert.AreEqual(area.SectorCount, covered, $"the rectangles of {area.Symbol} cover each of its sectors once");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ASectorWithTheWallHalfOfAGhostBlockIsAWallAsOneWithADrawnDiagonalWallIs(TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder room = builder.AddRoom("Room", 8, 8);
        room.DiagonalWall(2, 2, DiagonalSplit.XnZp).GhostWall(4, 4, DiagonalSplit.XnZp);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());

        EnemyZoneMapView view = EnemyZoneMap.Render(preview, room.Room, null, EnemyZone.Human, flipped: false);

        Assert.AreEqual(EnemyZoneMap.Wall, Cell(view, 2, 2), "The drawn wall.");
        Assert.AreEqual(EnemyZoneMap.Wall, Cell(view, 4, 4), "The wall of the ghost block.");
    }

    [TestMethod]
    public void AnAreaLargerThanTheTextMapIsCutAsTheTextMapCutsIt()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Large", 40, 6).Room;
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());

        EnemyZoneMapView view = EnemyZoneMap.Render(preview, room, null, EnemyZone.Human, flipped: false);
        RoomMapView plan = RoomTextMap.Render(room, null, [RoomMapLayer.Plan]);

        Assert.AreEqual(plan.Area, view.Area);
        Assert.IsNotNull(view.Cut);
        Assert.AreEqual(plan.Layers[0].Rows[0], view.Layer.Rows[0]);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => EnemyZoneMap.Render(preview, room, new RectangleInt2(38, 0, 41, 2), EnemyZone.Human, flipped: false));
    }

    // The zones of each lane: how many different zones its four sectors are in (0 when none is in a box).
    private static string ZonesPerLane(PathfindingPreview preview, Room room, EnemyZone zone)
    {
        EnemyZoneMapView view = EnemyZoneMap.Render(preview, room, null, zone, flipped: false);
        IEnumerable<int> counts = Enumerable.Range(1, 5).Select(lane => Enumerable.Range(1, 4)
            .Select(x => Cell(view, x, 2 * lane - 1))
            .Where(static symbol => char.IsLetter(symbol))
            .Distinct()
            .Count());

        return string.Join(" ", counts);
    }

    private static char Cell(EnemyZoneMapView view, int x, int z)
    {
        string row = view.Layer.Rows[1 + view.Area.Y1 - z];
        string[] cells = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return cells[1 + x - view.Area.X0][0];
    }

    private static (PathfindingPreview Preview, Room Room) Lanes(string levelName, TRVersion.Game version)
    {
        Level level = PathfindingLevels.Build(levelName, version);
        return (PathfindingPreview.Build(level), level.ExistingRooms.Single(static room => room.Name == "PositiveX"));
    }
}
