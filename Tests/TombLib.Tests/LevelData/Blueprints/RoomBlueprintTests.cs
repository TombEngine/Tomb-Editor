using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Blueprints;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.LevelData.Analysis.TextViews;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Blueprints;

/// <summary>
/// Rooms built and reshaped from a text blueprint (<see cref="RoomBlueprint"/>, <see cref="RoomBlueprintPlanner"/>, <see cref="RoomBlueprintBuilder"/>): the
/// blueprint of a map builds the same room, an edited map written back gives the edited map, an unchanged one changes nothing, a blueprint can cover part
/// of a room or grow it, and a bad blueprint is refused with the line and the column of its problem.
/// </summary>
[TestClass]
public class RoomBlueprintTests
{
    [TestMethod]
    public void TheBlueprintOfAMapBuildsTheSameRoom_WithItsWallPortalAndItsFloorOpening()
    {
        (_, Room? original, _, _) = BlueprintFixture.Build();
        string blueprint = BlueprintFixture.BlueprintOf(original!);
        (Level level, _, Room annex, Room cellar) = BlueprintFixture.Build(withHall: false);

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(blueprint), null);
        Room built = RoomBlueprintBuilder.Create(level, plan, "Built");

        level.Rooms[BlueprintFixture.HallSlot] = built;

        foreach (BlueprintPortal portal in plan.Portals)
            RoomBlueprintBuilder.AddPortal(level, built, portal, portal.Direction == PortalDirection.Floor ? cellar : annex);

        Assert.AreEqual(2, plan.Portals.Count);
        Assert.AreEqual(blueprint, BlueprintFixture.BlueprintOf(built), "Map, blueprint, room and map again give the same grids.");
    }

    [TestMethod]
    public void WritingBackAnUnchangedMapChangesNothing_EvenTheShapesThatABlueprintCannotSpell()
    {
        (_, Room hall) = TextViewFixture.Build();

        // The hall has a diagonal floor step (an uneven cell), flags and objects that the plan, floor and ceiling grids do not show.
        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(BlueprintFixture.BlueprintOf(hall)), hall);

        Assert.AreEqual(0, plan.Sectors.Count);
        Assert.AreEqual(0, plan.Portals.Count);
        Assert.IsFalse(plan.Resizes);
    }

    [TestMethod]
    public void AnEditedMapWrittenBackGivesTheEditedMap()
    {
        (Level level, Room? hall, _, _) = BlueprintFixture.Build();
        string edited = BlueprintFixture.BlueprintOf(hall!);

        // A floor becomes a wall, a diagonal wall turns to another corner and rises, a sloped floor becomes flat, a flat floor becomes a slope.
        edited = BlueprintFixture.SetCell(edited, "plan", 3, 5, "#");
        edited = BlueprintFixture.SetCell(edited, "floor", 3, 5, "#");
        edited = BlueprintFixture.SetCell(edited, "ceiling", 3, 5, "#");
        edited = BlueprintFixture.SetCell(edited, "plan", 1, 5, "J");
        edited = BlueprintFixture.SetCell(edited, "floor", 1, 5, "1");
        edited = BlueprintFixture.SetCell(edited, "floor", 4, 5, "3");
        edited = BlueprintFixture.SetCell(edited, "floor", 4, 3, "1^3");
        edited = BlueprintFixture.SetCell(edited, "ceiling", 5, 3, "10<11");

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(edited), hall);

        RoomBlueprintBuilder.Reshape(level, hall!, plan);

        Assert.AreEqual(5, plan.Sectors.Count);
        Assert.AreEqual(edited, BlueprintFixture.Normalize(BlueprintFixture.BlueprintOf(hall!)));
        Assert.AreEqual(SectorType.Wall, hall!.Sectors[3, 5].Type);
        Assert.AreEqual(DiagonalSplit.XpZn, hall.Sectors[1, 5].Floor.DiagonalSplit, "A J is a diagonal wall in the south-east half.");
    }

    [TestMethod]
    public void ABlueprintOfAPartOfTheRoomChangesThoseSectorsOnly()
    {
        (Level level, Room? hall, _, _) = BlueprintFixture.Build();
        string expected = BlueprintFixture.SetCell(BlueprintFixture.SetCell(BlueprintFixture.BlueprintOf(hall!), "floor", 4, 3, "4"), "floor", 5, 3, "-1");
        const string part =
            "floor\n"
            + "z\\x  4 5\n"
            + "  3  4 -1\n";

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(part), hall);

        RoomBlueprintBuilder.Reshape(level, hall!, plan);

        Assert.AreEqual(2, plan.Sectors.Count);
        Assert.AreEqual(expected, BlueprintFixture.Normalize(BlueprintFixture.BlueprintOf(hall!)));
    }

    [TestMethod]
    public void ABlueprintBeyondTheRoomGrowsIt_AndMovesItWestWithoutMovingItsObjects()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder small = builder.AddRoom("Small", 4, 3, new VectorInt3(10, 0, 10));
        MoveableInstance lara = small.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        Level level = builder.Build();
        Room room = small.Room;
        Vector3 laraInWorld = lara.Position + new Vector3(room.Position.X * Level.SectorSizeUnit, 0.0f, room.Position.Z * Level.SectorSizeUnit);
        const string grown =
            "plan\n"
            + "z\\x  -1 0 1 2 3 4\n"
            + "  2   # # # # # #\n"
            + "  1   # . . . . #\n"
            + "  0   # # # # # #\n"
            + "floor\n"
            + "z\\x  -1 0 1 2 3 4\n"
            + "  2   # # # # # #\n"
            + "  1   # 1 0 0 2 #\n"
            + "  0   # # # # # #\n";

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(grown), room);

        RoomBlueprintBuilder.Reshape(level, room, plan);

        Assert.IsTrue(plan.Resizes);
        Assert.AreEqual((6, 3), (room.NumXSectors, room.NumZSectors));
        Assert.AreEqual(9, room.Position.X, "The room grew one sector to the west, so it starts one sector further west.");
        Assert.AreEqual(laraInWorld, lara.Position + new Vector3(room.Position.X * Level.SectorSizeUnit, 0.0f, room.Position.Z * Level.SectorSizeUnit));
        CollectionAssert.AreEqual(
            new[] { "z\\x  0 1 2 3 4 5", "  2  # # # # # #", "  1  # 1 0 0 2 #", "  0  # # # # # #" },
            RoomTextMap.Render(room, layers: [RoomMapLayer.Floor]).Layers[0].Rows.ToArray());
    }

    [TestMethod]
    public void ANewLetterInThePlanAndTheFloorGridOpensTheFloorIntoTheRoomBelow()
    {
        (Level level, Room? hall, _, Room cellar) = BlueprintFixture.Build();
        const string opening =
            "plan\n"
            + "z\\x  4\n"
            + "  2  C\n"
            + "floor\n"
            + "z\\x  4\n"
            + "  2  C\n";

        hall!.Sectors[4, 2].Floor = BlueprintHeight.Flat(512);

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(opening), hall);

        RoomBlueprintBuilder.Reshape(level, hall, plan);
        RoomBlueprintBuilder.AddPortal(level, hall, plan.Portals.Single(), cellar);

        Assert.AreEqual(new BlueprintPortal('C', PortalDirection.Floor, new RectangleInt2(4, 2, 4, 2), 3, 6), plan.Portals[0]);
        Assert.AreEqual(0, plan.Sectors.Count, "The letter keeps the shape of the sector; the portal changes it.");
        Assert.AreEqual(1, plan.CountChangedSectors(), "The sector of the new portal counts as changed, since its floor moves.");
        Assert.AreEqual(0, hall.Sectors[4, 2].Floor.Max, "The floor takes the height of the ceiling of the cellar, so it opens.");
        Assert.AreNotEqual(Room.RoomConnectionType.NoPortal, hall.GetFloorRoomConnectionInfo(new VectorInt2(4, 2)).AnyType);
    }

    [TestMethod]
    public void ANewFloorOpeningOpensInTheFlipRoomToo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder cellar = builder.AddRoom("Cellar", 5, 5, new VectorInt3(0, -3072, 0), ceiling: 3072);
        RoomBuilder hall = builder.AddRoom("Hall", 5, 5);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 1);
        Level level = builder.Build();
        const string opening =
            "plan\n"
            + "z\\x  2\n"
            + "  2  C\n"
            + "floor\n"
            + "z\\x  2\n"
            + "  2  C\n";

        hall.Room.Sectors[2, 2].Floor = BlueprintHeight.Flat(512);
        flipped.Room.Sectors[2, 2].Floor = BlueprintHeight.Flat(768);

        RoomBlueprintPlan plan = RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(opening), hall.Room);
        IReadOnlyList<PortalInstance> added = RoomBlueprintBuilder.AddPortal(level, hall.Room, plan.Portals.Single(), cellar.Room);

        CollectionAssert.AreEquivalent(new[] { hall.Room, flipped.Room, cellar.Room }, added.Select(static portal => portal.Room).ToArray());
        Assert.AreEqual(0, hall.Room.Sectors[2, 2].Floor.Max, "The floor takes the height of the ceiling of the cellar, so it opens.");
        Assert.AreEqual(0, flipped.Room.Sectors[2, 2].Floor.Max, "The flip room gets the same portal, and its floor opens the same way.");
    }

    [TestMethod]
    public void ANewWallPortalLeavesTheExtraSplitsOfTheWall()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);
        RoomBuilder annex = builder.AddRoom("Annex", 6, 6, new VectorInt3(4, 0, 0), slot: 1);
        Level level = builder.Build();
        Sector wall = hall.Room.Sectors[5, 2];

        wall.Floor.SetHeight(1024);
        wall.ExtraFloorSplits.Add(new SectorSplit(512));
        wall.ExtraCeilingSplits.Add(new SectorSplit(2816));

        RoomBlueprintBuilder.AddPortal(level, hall.Room, new BlueprintPortal('B', PortalDirection.WallPositiveX, new RectangleInt2(5, 2, 5, 2), 3, 6), annex.Room);

        Assert.AreSame(annex.Room, wall.WallPortal?.AdjoiningRoom);
        Assert.AreEqual(512, wall.ExtraFloorSplits.Single().Max);
        Assert.AreEqual(2816, wall.ExtraCeilingSplits.Single().Max);
    }

    [TestMethod]
    public void ALoweredFloorAndARaisedCeilingPushTheExtraSplitsAlong()
    {
        (Level level, Room? hall, _, _) = BlueprintFixture.Build();
        Sector sector = hall!.Sectors[4, 3];
        const string moved =
            "floor\n"
            + "z\\x  4\n"
            + "  3  -1\n"
            + "ceiling\n"
            + "z\\x  4\n"
            + "  3  14\n";

        // The floor is at 384 units and the ceiling at 3072; the splits, which the grids do not show, sit just below and above them.
        sector.ExtraFloorSplits.Add(new SectorSplit(256));
        sector.ExtraCeilingSplits.Add(new SectorSplit(3328));

        RoomBlueprintBuilder.Reshape(level, hall, RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(moved), hall));

        Assert.AreEqual(-256, sector.Floor.Max);
        Assert.AreEqual(3584, sector.Ceiling.Min);
        Assert.AreEqual(1, sector.ExtraFloorSplits.Count, "The split is kept.");
        Assert.IsTrue(sector.ExtraFloorSplits[0].Max <= sector.Floor.Min, "The floor split stays at or below the floor.");
        Assert.IsTrue(sector.ExtraCeilingSplits[0].Min >= sector.Ceiling.Max, "The ceiling split stays at or above the ceiling.");
    }

    [TestMethod]
    public void ANewRoomWithOnlyAPlanIsFlatAtZeroUnderTheDefaultCeiling()
    {
        (Level level, _, _, _) = BlueprintFixture.Build(withHall: false);
        const string box =
            "plan:\n"
            + "z\\x 0 1 2 3\n"
            + " 2  # # # #\n"
            + " 1  # . F #\n"
            + " 0  # # # #\n";

        Room room = RoomBlueprintBuilder.Create(level, RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(box), null), "Box");

        Assert.AreEqual((4, 3), (room.NumXSectors, room.NumZSectors));
        Assert.AreEqual(SectorType.Floor, room.Sectors[1, 1].Type);
        Assert.AreEqual(0, room.Sectors[1, 1].Floor.Max);
        Assert.AreEqual(Room.DefaultHeight, room.Sectors[1, 1].Ceiling.Min);
        Assert.AreEqual(DiagonalSplit.XnZp, room.Sectors[2, 1].Floor.DiagonalSplit);
        Assert.AreEqual(SectorType.BorderWall, room.Sectors[0, 1].Type);
    }

    [TestMethod]
    [DataRow("6", false)]
    [DataRow("16", true)]
    public void TheWallsOfANewRoomKeepTheDefaultCeiling_SoAHigherRoomHasThemInTwoPieces(string ceiling, bool divided)
    {
        (Level level, _, _, _) = BlueprintFixture.Build(withHall: false);
        string box = "plan\nz\\x 0 1 2\n 2 # # #\n 1 # . #\n 0 # # #\nceiling\nz\\x 0 1 2\n 2 # # #\n 1 # " + ceiling + " #\n 0 # # #";

        Room room = RoomBlueprintBuilder.Create(level, RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(box), null), "Box");
        room.Rebuild(false);

        Assert.AreEqual(Room.DefaultHeight, room.Sectors[0, 1].Ceiling.Min);
        Assert.AreEqual(divided, room.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(0, 1, SectorFace.Wall_PositiveX_WS)));
    }

    [TestMethod]
    [DataRow("plan\nz\\x 0 1 2\n 2 # # #\n 1 # h #\n 0 # # #", 4, 6, "not a cell of the plan grid")]
    [DataRow("plan\nz\\x 0 1 2\n 2 # # #\n 0 # # #", 4, 2, "one z after the other")]
    [DataRow("plan\nz\\x 0 1 2\n 2 # # #\n 1 # . # #\n 0 # # #", 4, 10, "has 4 cells")]
    [DataRow("floor\nz\\x 0 1 2\n 2 # # #\n 1 # 2>x #\n 0 # # #", 4, 6, "not a cell of the floor grid")]
    [DataRow("objects\nz\\x 0 1 2\n 2 # # #", 1, 1, "cannot be written back")]
    [DataRow("z\\x 0 1 2\n 2 # # #", 1, 1, "starts with the name of a grid")]
    [DataRow("plan\nz\\x 0 1 2\n 2 # # #\n 1 # . #\n 0 # # #\nfloor\nz\\x 0 1\n 2 # #", 7, 1, "covers the same sectors")]
    [DataRow("plan\nz\\x 0 2 3\n 2 # # #", 2, 7, "one x after the other")]
    [DataRow("plan\n\n", 1, 1, "has no rows")]
    public void ATextThatIsNotABlueprintIsRefusedAtItsLineAndColumn(string text, int line, int column, string reason)
    {
        var refusal = Assert.ThrowsException<RoomBlueprintException>(() => RoomBlueprint.Parse(text));

        Assert.AreEqual((line, column), (refusal.Line, refusal.Column), refusal.Message);
        StringAssert.Contains(refusal.Message, reason);
    }

    [TestMethod]
    [DataRow("plan\nz\\x 0\n 3 .\n", 3, 4, "is part of portal B in the west wall")]
    [DataRow("plan\nz\\x 3 4\n 6 # .\n", 3, 6, "on the border of the room, which is wall")]
    [DataRow("plan\nz\\x 4\n 2 A\nfloor\nz\\x 4\n 2 A\n", 3, 4, "Portal A of the room is not drawn at x 4, z 2")]
    [DataRow("plan\nz\\x 4\n 2 C\nfloor\nz\\x 4\n 2 0\n", 3, 4, "write C in the floor grid too")]
    [DataRow("floor\nz\\x 4\n 3 0~2\n", 3, 4, "is an uneven floor")]
    [DataRow("floor\nz\\x 4\n 3 13\n", 3, 4, "above the ceiling at 12 clicks")]
    [DataRow("floor\nz\\x 1\n 5 1>2\n", 3, 4, "A diagonal wall leaves a flat floor beside it")]
    [DataRow("plan\nz\\x 3\n 5 #\nfloor\nz\\x 3\n 5 0\n", 6, 4, "write # in the floor grid")]
    [DataRow("plan\nz\\x 6 7 8\n 3 . # #\n", 2, 1, "rooms.crop")]
    [DataRow("ceiling\nz\\x 4 5 6\n 3 C 12 12\n 2 C C 12\n", 3, 4, "do not fill a rectangle")]
    [DataRow("plan\nz\\x 7\n 6 C\n", 3, 4, "reaches a corner of the room")]
    public void ABlueprintThatBreaksTheRulesOfTheRoomIsRefusedAtTheCellOfTheProblem(string text, int line, int column, string reason)
    {
        (_, Room? hall, _, _) = BlueprintFixture.Build();

        var refusal = Assert.ThrowsException<RoomBlueprintException>(() => RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(text), hall));

        Assert.AreEqual((line, column), (refusal.Line, refusal.Column), refusal.Message);
        StringAssert.Contains(refusal.Message, reason);
    }

    [TestMethod]
    public void AGrowingBlueprintCannotLeaveAPortalOfAWallInsideTheRoom()
    {
        (_, Room? hall, _, _) = BlueprintFixture.Build();
        TextLayer plan = RoomTextMap.Render(hall!, layers: [RoomMapLayer.Plan]).Layers[0];

        // The plan grown by one column to the west, which would put the west wall portal B inside the room.
        IEnumerable<string> rows = plan.Rows.Skip(1)
            .Select(static row => row.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Select(static cells => cells[0] + " # " + string.Join(' ', cells.Skip(1)));
        string grown = "plan\nz\\x -1 0 1 2 3 4 5 6 7\n" + string.Join('\n', rows);

        var refusal = Assert.ThrowsException<RoomBlueprintException>(() => RoomBlueprintPlanner.Plan(RoomBlueprint.Parse(grown), hall));

        Assert.AreEqual((7, 5), (refusal.Line, refusal.Column), refusal.Message);
        StringAssert.Contains(refusal.Message, "Portal B in the west wall would end up inside the room");
    }
}
