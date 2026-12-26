using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Building;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Building;

/// <summary>
/// A corridor planned between two rooms joins them where the editor's portals need it (the rooms and the corridor overlap by their border walls), so Lara
/// walks from one room to the other once the corridor room and its portals are made as the plan says; rooms that do not face each other across a gap, a
/// corridor through another room and a corridor Lara could not use are refused.
/// </summary>
[TestClass]
public class CorridorPlannerTests
{
    private const int MaxRoomSectors = 255;

    private static readonly MovementProfile s_profile = MovementProfile.Default;

    [TestMethod]
    public void ACorridorAcrossAGapAlongX_JoinsTheRooms_AndLaraWalksThrough()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room east = builder.AddRoom("East", 8, 5, new VectorInt3(12, 0, 0)).Room;

        CorridorPlan plan = CorridorPlanner.Plan(west, east, 1, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors);
        Room corridor = Make(builder, west, east, plan);

        Assert.AreEqual(Direction.PositiveX, plan.Along);
        Assert.AreEqual(6, plan.Length, "The corridor runs over the gap of four sectors and the last open row of each room.");
        Assert.AreEqual(new VectorInt2(6, 1), plan.SectorPosition, "It sits in the middle of the three rows where the rooms face each other.");

        RouteResult route = BuildingLevels.Route(builder.Build(), new RoomCell(west, 2, 2), new RoomCell(east, 5, 2));

        Assert.IsTrue(route.Found);
        Assert.IsTrue(route.Steps.All(step => step.Move.Kind == MoveKind.Walk));
        Assert.IsTrue(route.Steps.Any(step => step.Move.To?.Room == corridor), "The way goes through the corridor.");
    }

    [TestMethod]
    public void ACorridorTowardNegativeZ_WithAStepUpAtTheFarEnd_IsWalked_AndTheAnswerTellsTheStep()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room north = builder.AddRoom("North", 6, 6, new VectorInt3(0, 0, 10)).Room;
        RoomBuilder south = builder.AddRoom("South", 6, 6, new VectorInt3(0, 0, 0));

        south.Floor(new RectangleInt2(1, 1, 4, 4), 256);

        CorridorPlan plan = CorridorPlanner.Plan(north, south.Room, 2, 1024, null, 1, s_profile, Level.FullClickHeight, MaxRoomSectors);

        Make(builder, north, south.Room, plan);

        Assert.AreEqual(Direction.NegativeZ, plan.Along);
        Assert.AreEqual(new RectangleInt2(1, 0, 2, 0), plan.FromStrip, "The portal of the first room is on its south border, at the place asked for.");
        Assert.IsTrue(plan.Notes.Any(note => note.Contains("step of 256 units up", StringComparison.Ordinal)));
        Assert.IsTrue(BuildingLevels.Route(builder.Build(), new RoomCell(north, 2, 3), new RoomCell(south.Room, 2, 2)).Found);
    }

    [TestMethod]
    public void RoomsWhoseBorderWallsLieOnOneAnother_GetACorridorOneSectorLong()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room east = builder.AddRoom("East", 8, 5, new VectorInt3(7, 0, 0)).Room;

        CorridorPlan plan = CorridorPlanner.Plan(west, east, 1, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors);

        Make(builder, west, east, plan);

        Assert.AreEqual(1, plan.Length);
        Assert.IsTrue(BuildingLevels.Route(builder.Build(), new RoomCell(west, 2, 2), new RoomCell(east, 5, 2)).Found);
    }

    [TestMethod]
    public void RoomsThatTouch_OrDoNotFaceEachOther_AreRefused()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room touching = builder.AddRoom("Touching", 8, 5, new VectorInt3(6, 0, 0)).Room;
        Room diagonal = builder.AddRoom("Diagonal", 5, 5, new VectorInt3(20, 0, 20)).Room;

        var touch = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, touching, 1, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors));
        var apart = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, diagonal, 1, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors));

        StringAssert.Contains(touch.Message, "build.connect-rooms");
        StringAssert.Contains(apart.Message, "both X and Z");
    }

    [TestMethod]
    public void ACorridorThroughAnotherRoom_IsRefused_ButOneOverItIsNot()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room east = builder.AddRoom("East", 8, 5, new VectorInt3(14, 0, 0)).Room;

        builder.AddRoom("Between", 5, 5, new VectorInt3(8, -1024, 0), ceiling: 2048);

        var refusal = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, east, 1, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors));

        StringAssert.Contains(refusal.Message, "room 2");

        // Each room has a ceiling of twelve clicks, so a corridor whose floor is the ceiling of the room between passes over it.
        CorridorPlan over = CorridorPlanner.Plan(west, east, 1, 1024, 1024, null, s_profile, Level.FullClickHeight, MaxRoomSectors);

        Assert.AreEqual(1024, over.Floor);
    }

    [TestMethod]
    public void ACorridorLaraCouldNotUse_IsRefused()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room west = builder.AddRoom("West", 8, 5).Room;
        Room east = builder.AddRoom("East", 8, 5, new VectorInt3(12, 0, 0)).Room;

        var low = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, east, 1, 256, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors));
        var high = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, east, 1, 1024, 2048, null, s_profile, Level.FullClickHeight, MaxRoomSectors));
        var wide = Assert.ThrowsException<BuildRefusedException>(() => CorridorPlanner.Plan(west, east, 4, 1024, null, null, s_profile, Level.FullClickHeight, MaxRoomSectors));

        StringAssert.Contains(low.Message, "lower than");
        StringAssert.Contains(high.Message, "2048 units above");
        StringAssert.Contains(wide.Message, "over 3 sectors");
    }

    // Makes the corridor room and its portals the way the editor makes them: the room at the plan's place, the portal of the first room into it, and the
    // portal of its far border into the second room (adding a portal to one room adds the other side too).
    private static Room Make(LevelBuilder builder, Room from, Room to, CorridorPlan plan)
    {
        Level level = builder.Level;
        Room corridor = builder.AddRoom("Corridor", plan.SizeX, plan.SizeZ, new VectorInt3(plan.SectorPosition.X, plan.Floor, plan.SectorPosition.Y)).Room;
        PortalDirection toward = plan.Along switch
        {
            Direction.PositiveX => PortalDirection.WallPositiveX,
            Direction.NegativeX => PortalDirection.WallNegativeX,
            Direction.PositiveZ => PortalDirection.WallPositiveZ,
            _ => PortalDirection.WallNegativeZ
        };

        plan.ShapeCorridor(corridor);
        from.AddObject(level, new PortalInstance(plan.FromStrip, toward, corridor));
        corridor.AddObject(level, new PortalInstance(plan.FarStrip, toward, to));

        return corridor;
    }
}
