using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Analysis.TextViews;

/// <summary>
/// The top-down text map of a room (<see cref="RoomTextMap"/>): north up, the plan grid with its walls, diagonal walls and portal openings, the shapes of the
/// floor and the ceiling in clicks, the objects and the flags, a legend that covers every symbol a grid holds, and the cut of a large area.
/// </summary>
[TestClass]
public class RoomTextMapTests
{
    [TestMethod]
    public void ThePlanShowsNorthUp_WithWallsADiagonalWallAndTheLettersOfTheWallAndFloorOpenings()
    {
        (_, Room hall) = TextViewFixture.Build();

        TextLayer plan = Layer(RoomTextMap.Render(hall), "plan");

        CollectionAssert.AreEqual(
            new[]
            {
                "z\\x  0 1 2 3 4 5 6",
                "  5  # # # # # # #",
                "  4  # F . . . . #",
                "  3  B . A A . . #",
                "  2  B . A A . . #",
                "  1  # . . . . # #",
                "  0  # # # # # # #"
            },
            plan.Rows.ToArray());
    }

    [TestMethod]
    public void ThePortalLettersNameWhereEachPortalLeads()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomMapView map = RoomTextMap.Render(hall);

        Assert.AreEqual(2, map.Portals.Count);
        Assert.AreEqual(new MapPortal("A", PortalDirection.Floor, 2, 2, 2, 3, 3, true), map.Portals[0]);
        Assert.AreEqual(new MapPortal("B", PortalDirection.WallNegativeX, 1, 0, 2, 0, 3, true), map.Portals[1]);
        StringAssert.Contains(Layer(map, "plan").Legend.Single(entry => entry.Symbol == "B").Meaning, "west wall into room 1");
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp, "F")]
    [DataRow(DiagonalSplit.XpZp, "7")]
    [DataRow(DiagonalSplit.XnZn, "L")]
    [DataRow(DiagonalSplit.XpZn, "J")]
    public void ADiagonalWallIsDrawnWithTheSymbolOfTheCornerItFills(DiagonalSplit split, string symbol)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 3, 3).DiagonalWall(1, 1, split).FloorCorners(1, 1, 256, 256, 256, 256, split).Room;

        builder.Build();

        RoomMapView map = RoomTextMap.Render(room);

        Assert.AreEqual("  1  # " + symbol + " #", Layer(map, "plan").Rows[2]);
        StringAssert.Contains(Layer(map, "plan").Legend.Single(entry => entry.Symbol == symbol).Meaning, "diagonal wall");

        // The floor beside the wall is the flat half at the height of the opposite corner.
        Assert.AreEqual("  1  # 1 #", Layer(map, "floor").Rows[2]);
    }

    [TestMethod]
    public void TheFloorGridGivesHeightsInClicks_WithTheWayASlopeRises_AndLettersForTheOpenings()
    {
        (_, Room hall) = TextViewFixture.Build();

        TextLayer floor = Layer(RoomTextMap.Render(hall), "floor");

        CollectionAssert.AreEqual(
            new[]
            {
                "z\\x    0   1   2   3   4   5   6",
                "  5    #   #   #   #   #   #   #",
                "  4    #   0   0   0 0~2   0   #",
                "  3    B   0   A   A   2   0   #",
                "  2    B   0   A   A   0   0   #",
                "  1    #   0 0>1 1>2   0   #   #",
                "  0    #   #   #   #   #   #   #"
            },
            floor.Rows.ToArray());
    }

    [TestMethod]
    [DataRow(Direction.PositiveX, "0>1")]
    [DataRow(Direction.NegativeX, "0<1")]
    [DataRow(Direction.PositiveZ, "0^1")]
    [DataRow(Direction.NegativeZ, "0v1")]
    public void ASlopeCellPointsTheWayTheSurfaceRises(Direction rising, string cell)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 3, 3).FloorSlope(new RectangleInt2(1, 1, 1, 1), rising, 256).Room;

        builder.Build();

        Assert.AreEqual("  1    # " + cell + "   #", Layer(RoomTextMap.Render(room), "floor").Rows[2]);
    }

    [TestMethod]
    public void AHeightThatIsNotAWholeClickIsWrittenWithDecimals()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 3, 3).Floor(new RectangleInt2(1, 1, 1, 1), -384).Room;

        builder.Build();

        Assert.AreEqual("  1     # -1.5    #", Layer(RoomTextMap.Render(room), "floor").Rows[2]);
    }

    [TestMethod]
    public void AFloorPortalWhoseFloorDoesNotMeetTheRoomBelowIsDrawnAsFloor()
    {
        (_, Room hall) = TextViewFixture.Build();

        hall.Sectors[3, 3].Floor.XnZn = hall.Sectors[3, 3].Floor.XnZp = hall.Sectors[3, 3].Floor.XpZn = hall.Sectors[3, 3].Floor.XpZp = 128;

        RoomMapView map = RoomTextMap.Render(hall);

        Assert.AreEqual("  3  B . A . . . #", Layer(map, "plan").Rows[3]);
        Assert.AreEqual("  3    B   0   A 0.5   2   0   #", Layer(map, "floor").Rows[3]);
    }

    [TestMethod]
    public void TheObjectsGridMarksLaraAndCountsSeveralObjectsInOneSector_AndTheKindsCanBeFiltered()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomMapView all = RoomTextMap.Render(hall);
        RoomMapView statics = RoomTextMap.Render(hall, objectKinds: [MapObjectKind.Static]);

        Assert.AreEqual("  4  # . . . 2 . #", Layer(all, "objects").Rows[2]);
        Assert.AreEqual("  1  # L . . . # #", Layer(all, "objects").Rows[5]);
        CollectionAssert.AreEqual(new[] { MapObjectKind.Lara, MapObjectKind.Light, MapObjectKind.Static }, all.Objects.Select(static mark => mark.Kind).ToArray());
        Assert.IsTrue(all.Objects.Skip(1).All(static mark => mark.X == 4 && mark.Z == 4));

        Assert.AreEqual("  4  # . . . S . #", Layer(statics, "objects").Rows[2]);
        Assert.AreEqual("  1  # . . . . # #", Layer(statics, "objects").Rows[5]);
        Assert.AreEqual(1, statics.Objects.Count);
    }

    [TestMethod]
    public void TheFlagsGridMarksOneFlagByItsLetterAndSeveralWithAPlus()
    {
        (_, Room hall) = TextViewFixture.Build();

        TextLayer flags = Layer(RoomTextMap.Render(hall), "flags");

        Assert.AreEqual("  4  # . . . . + #", flags.Rows[2]);
        Assert.AreEqual("  2  # . . . D . #", flags.Rows[4]);
    }

    [TestMethod]
    public void EveryLayerHasALegendThatCoversEverySymbolItHolds_AndNothingElse()
    {
        (_, Room hall) = TextViewFixture.Build();

        foreach (TextLayer layer in RoomTextMap.Render(hall).Layers)
        {
            HashSet<string> symbols = [.. layer.Rows.Skip(1).SelectMany(static row => row.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)).Select(cell => Pattern(layer.Name, cell))];
            HashSet<string> legend = [.. layer.Legend.Select(static entry => entry.Symbol)];

            Assert.IsTrue(symbols.SetEquals(legend), $"{layer.Name}: the grid holds {string.Join(" ", symbols.Order())}, the legend {string.Join(" ", legend.Order())}.");
            Assert.AreEqual(legend.Count, layer.Legend.Count, $"{layer.Name}: no symbol has two entries.");
        }
    }

    [TestMethod]
    public void InARoomWithManyPortalsEverySymbolKeepsOneMeaning_AndThePortalsBeyondTheLettersShareOneMark()
    {
        // Every diagonal wall and a flat floor sit beside 60 floor openings into the cellar, more portals than a room has letters.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10)
            .DiagonalWall(1, 8, DiagonalSplit.XnZp)
            .DiagonalWall(2, 8, DiagonalSplit.XpZp)
            .DiagonalWall(3, 8, DiagonalSplit.XnZn)
            .DiagonalWall(4, 8, DiagonalSplit.XpZn);
        RoomBuilder cellar = builder.AddRoom("Cellar", 10, 10, new VectorInt3(0, -3072, 0), ceiling: 3072);

        for (int x = 1; x <= 8; x++)
        {
            for (int z = 1; z <= 8; z++)
            {
                if (z < 8 || x > 4)
                    hall.Portal(new RectangleInt2(x, z, x, z), PortalDirection.Floor, cellar.Room);
            }
        }

        builder.Build();

        RoomMapView map = RoomTextMap.Render(hall.Room);
        string[] letters = [.. map.Portals.Select(static portal => portal.Letter)];

        foreach (TextLayer layer in map.Layers.Where(static layer => layer.Name is "plan" or "floor"))
        {
            string[] symbols = [.. layer.Legend.Select(static entry => entry.Symbol)];

            CollectionAssert.AllItemsAreUnique(symbols, layer.Name + ": a symbol of the grid is never also the letter of a portal.");
        }

        Assert.AreEqual(60, letters.Length);
        Assert.AreEqual(45, letters.Where(static letter => letter != "?").Distinct().Count(), "The first 45 portals have a letter each.");
        Assert.AreEqual(15, letters.Count(static letter => letter == "?"), "The other 15 share one mark.");

        StringAssert.Contains(Layer(map, "plan").Legend.Single(static entry => entry.Symbol == "F").Meaning, "diagonal wall");
        StringAssert.Contains(Layer(map, "floor").Legend.Single(static entry => entry.Symbol == "h").Meaning, "flat floor");
        Assert.AreEqual(1, Layer(map, "floor").Legend.Count(static entry => entry.Symbol == "?"), "The shared mark has one entry in the floor legend.");
    }

    [TestMethod]
    public void OnlyTheAskedLayersAreDrawn_InTheirFixedOrder()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomMapView map = RoomTextMap.Render(hall, layers: [RoomMapLayer.Objects, RoomMapLayer.Plan]);

        CollectionAssert.AreEqual(new[] { "plan", "objects" }, map.Layers.Select(static layer => layer.Name).ToArray());
    }

    [TestMethod]
    public void AWindowShowsOnlyItsSectors_AndThePortalsThatTouchIt()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomMapView map = RoomTextMap.Render(hall, new RectangleInt2(3, 1, 5, 2));

        Assert.IsNull(map.Cut);
        CollectionAssert.AreEqual(new[] { "z\\x  3 4 5", "  2  A . .", "  1  . . #" }, Layer(map, "plan").Rows.ToArray());
        CollectionAssert.AreEqual(new[] { "A" }, map.Portals.Select(static portal => portal.Letter).ToArray());
        Assert.AreEqual(0, map.Objects.Count);
    }

    [TestMethod]
    public void AnAreaLargerThanTheCapIsCut_AndTheMapSaysSo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Long", 40, 5).Room;

        builder.Build();

        RoomMapView map = RoomTextMap.Render(room);

        Assert.AreEqual(new RectangleInt2(0, 0, RoomTextMap.MaxSide - 1, 4), map.Area);
        Assert.IsNotNull(map.Cut);
        StringAssert.Contains(map.Cut, "x 0-31, z 0-4");
        Assert.AreEqual(RoomTextMap.MaxSide + 1, Layer(map, "plan").Rows[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [TestMethod]
    public void ADetachedStepHalfIsNotedUnderItsGrid_WithItsHeightsAtTheDiagonalCorners_AndCountsInTheRangeOfItsCell()
    {
        RoomMapView map = RoomTextMap.Render(TextViewFixture.BuildDetachedHalves());
        TextLayer floor = Layer(map, "floor");
        TextLayer ceiling = Layer(map, "ceiling");

        CollectionAssert.AreEqual(
            new[]
            {
                "z\\x     0    1    2    3    4    5",
                "  3     #    #    #    #    #    #",
                "  2     #  0~2  0~1    0    0    #",
                "  1     # -1~2 -1~2 -1~2 -1~2    #",
                "  0     #    #    #    #    #    #"
            },
            floor.Rows.ToArray());
        CollectionAssert.AreEqual(
            new[] { "x 2, z 2: step half: 0/1", "x 1, z 1: step half: -1/0", "x 2, z 1: step half: -1/0", "x 3, z 1: step half: -1/0", "x 4, z 1: step half: -1/0" },
            floor.Notes?.ToArray(),
            "The step half that is not detached (x 1, z 2) has no note.");

        CollectionAssert.AreEqual(
            new[]
            {
                "z\\x      0     1     2     3     4     5",
                "  3      #     #     #     #     #     #",
                "  2      #    12    12    12    12     #",
                "  1      # 10~13 10~13 10~13 10~13     #",
                "  0      #     #     #     #     #     #"
            },
            ceiling.Rows.ToArray());
        CollectionAssert.AreEqual(
            new[] { "x 1, z 1: step half: 13/12", "x 2, z 1: step half: 13/12", "x 3, z 1: step half: 13/12", "x 4, z 1: step half: 13/12" },
            ceiling.Notes?.ToArray());
    }

    [TestMethod]
    public void AGridWithNoDetachedStepHalf_HasNoNotes()
    {
        (_, Room hall) = TextViewFixture.Build();

        RoomMapView map = RoomTextMap.Render(hall);

        Assert.IsTrue(map.Layers.All(static layer => layer.Notes is null), "The hall has a diagonal step and a diagonal wall, none detached.");
    }

    [TestMethod]
    public void ASectorThatAPortalOpensInOneTriangleOnlyIsNoted_WithItsSolidHalf()
    {
        (_, Room deck, Room pool) = PoolFixture.Build();
        RoomMapView above = RoomTextMap.Render(deck, null, [RoomMapLayer.Plan, RoomMapLayer.Floor, RoomMapLayer.Ceiling]);
        RoomMapView below = RoomTextMap.Render(pool, null, [RoomMapLayer.Ceiling]);

        foreach (string name in new[] { "plan", "floor" })
        {
            string note = above.Layers.Single(layer => layer.Name == name).Notes!.Single();

            StringAssert.StartsWith(note, "x 2, z 2: portal A opens only the north-west (xnZp) half; the south-east (xpZn) half is solid at 0");
            StringAssert.Contains(note, "drawn as one face");
        }

        Assert.IsNull(above.Layers.Single(static layer => layer.Name == "ceiling").Notes);
        Assert.IsNull(below.Layers.Single().Notes, "In the pool the other half is a diagonal wall, which the plan draws.");
    }

    [TestMethod]
    public void AWindowOutsideTheRoomIsRefused()
    {
        (_, Room hall) = TextViewFixture.Build();

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => RoomTextMap.Render(hall, new RectangleInt2(5, 0, 7, 2)));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => RoomTextMap.Render(hall, new RectangleInt2(3, 0, 2, 2)));
    }

    private static TextLayer Layer(RoomMapView map, string name)
        => map.Layers.Single(layer => layer.Name == name);

    // The legend symbol of a cell: height cells by their pattern, counts of objects as n, everything else as itself.
    private static string Pattern(string layer, string cell)
    {
        if (layer is "floor" or "ceiling")
        {
            if (cell.Skip(1).FirstOrDefault(static character => character is '>' or '<' or '^' or 'v' or '~') is var separator and not '\0')
                return "a" + separator + "b";

            return char.IsDigit(cell[^1]) ? "h" : cell;
        }

        return layer == "objects" && cell.Length == 1 && cell[0] is >= '2' and <= '9' ? "n" : cell;
    }
}
