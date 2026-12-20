using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The two read-back queries of the agent, <c>rooms.list</c> and <c>sectors.get</c>: the values that they answer on the fixture level, the way that they follow a change, and the refusals of
/// a room that does not exist, an area that is empty or outside the room, and an area over the cap.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AgentQueryTests
{
    private const string Hall = "\"room\": 0";

    [TestMethod]
    public void TheRoomListAnswersEveryRoomOfTheFixtureWithItsSlot()
    {
        RoomListResult list = WithFixture(static editor => HostRuns.Run(editor, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!);

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, list.Rooms.Select(static room => room.Slot).ToArray());

        RoomSummary hall = list.Rooms[0];
        RoomSummary annex = list.Rooms[1];
        RoomSummary upper = list.Rooms[2];
        RoomSummary flipped = list.Rooms[3];

        Assert.AreEqual("Hall", hall.Name);
        Assert.AreEqual((0, 0, 0), (hall.X, hall.Y, hall.Z));
        Assert.AreEqual((10, 10), (hall.SizeX, hall.SizeZ));
        Assert.AreEqual((8, 0, 0), (annex.X, annex.Y, annex.Z));
        Assert.AreEqual((8, 8), (annex.SizeX, annex.SizeZ));
        Assert.AreEqual((2, 3072, 2), (upper.X, upper.Y, upper.Z));
        Assert.AreEqual((6, 6), (upper.SizeX, upper.SizeZ));

        CollectionAssert.DoesNotContain(hall.Flags.ToArray(), RoomFlag.Outside);
        CollectionAssert.Contains(annex.Flags.ToArray(), RoomFlag.Outside, "The annex is an outside room (set-flag on it answers false when it toggles).");
        CollectionAssert.Contains(hall.Tags.ToArray(), "main");
        CollectionAssert.DoesNotContain(annex.Tags.ToArray(), "main");

        Assert.AreEqual(FixtureLevel.FlippedSlot, hall.Flip?.Partner);
        Assert.IsFalse(hall.Flip?.IsFlipRoom);
        Assert.AreEqual(FixtureLevel.HallSlot, flipped.Flip?.Partner);
        Assert.IsTrue(flipped.Flip?.IsFlipRoom);
        Assert.IsNull(annex.Flip, "A room that has no flip room has no flip relation.");
    }

    [TestMethod]
    public void TheRoomListFollowsWhatTheOtherCommandsChange_AndLeavesTheFreedSlotOut()
    {
        (RoomListResult before, RoomListResult after) = WithFixture(static editor =>
        {
            RoomListResult first = HostRuns.Run(editor, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!;

            HostRuns.RunToCompletion(editor, RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"outside\"}");
            HostRuns.RunToCompletion(editor, RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"locked\"}");
            HostRuns.RunToCompletion(editor, RoomCommandIds.Rename, "{\"room\": 0, \"name\": \"Great hall\"}");
            HostRuns.RunToCompletion(editor, RoomCommandIds.Delete, "{\"rooms\": [4]}");
            HostRuns.RunToCompletion(editor, RoomCommandIds.Add, "{\"slot\": 7}");

            return (first, HostRuns.Run(editor, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!);
        });

        Assert.AreEqual(5, before.Rooms.Count);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 7 }, after.Rooms.Select(static room => room.Slot).ToArray(), "Slot 4 was freed and slot 7 was added; the list has no empty slots.");

        RoomSummary hall = after.Rooms[0];

        Assert.AreEqual("Great hall", hall.Name);
        CollectionAssert.AreEquivalent(new[] { RoomFlag.Outside, RoomFlag.Locked }, hall.Flags.ToArray());
    }

    [TestMethod]
    public void TheSectorsOfAnAreaAreAnsweredByColumnThenRow_WithTheHeightsOfTheRoom()
    {
        (SectorsResult result, Room hall) = WithFixture(static editor =>
        {
            CommandRunResult run = HostRuns.Run(editor, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 4, \"z1\": 4}}", asAgent: true);

            return (run.ReadValue<SectorsResult>()!, editor.Level.Rooms[FixtureLevel.HallSlot]!);
        });

        Assert.AreEqual(0, result.Room);
        Assert.AreEqual(new SectorRect(2, 3, 4, 4), result.Area);
        CollectionAssert.AreEqual(new[] { (2, 3), (2, 4), (3, 3), (3, 4), (4, 3), (4, 4) }, result.Sectors.Select(static sector => (sector.X, sector.Z)).ToArray());

        foreach (SectorInfo info in result.Sectors)
        {
            Sector sector = hall.Sectors[info.X, info.Z];

            Assert.AreEqual(sector.Type, info.Kind);
            Assert.AreEqual(new SurfaceHeights(sector.Floor.XnZn, sector.Floor.XpZn, sector.Floor.XpZp, sector.Floor.XnZp, sector.Floor.DiagonalSplit), info.Floor);
            Assert.AreEqual(new SurfaceHeights(sector.Ceiling.XnZn, sector.Ceiling.XpZn, sector.Ceiling.XpZp, sector.Ceiling.XnZp, sector.Ceiling.DiagonalSplit), info.Ceiling);
            Assert.AreEqual(sector.ForceFloorSolid, info.ForceFloorSolid);
        }

        Assert.AreEqual(SectorType.Floor, result.Sectors[0].Kind);
        Assert.IsTrue(result.Sectors[0].Ceiling.XnZn > result.Sectors[0].Floor.XnZn, "A floor sector has its ceiling above its floor.");
    }

    [TestMethod]
    public void TheSectorQueryShowsWhatTheEditCommandsChange()
    {
        const string Area = "\"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}";

        (SectorInfo before, SectorInfo raised, SectorInfo wall, SectorInfo flagged, SectorInfo diagonal, SectorInfo solid, SectorInfo border) = WithFixture(static editor =>
        {
            SectorInfo Read(int x, int z)
                => HostRuns.Run(editor, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": " + x + ", \"z0\": " + z + ", \"x1\": " + x + ", \"z1\": " + z + "}}", asAgent: true)
                    .ReadValue<SectorsResult>()!.Sectors.Single();

            SectorInfo first = Read(2, 2);

            HostRuns.RunToCompletion(editor, SectorCommandIds.Raise, "{" + Hall + ", " + Area + ", \"amount\": 256}");
            SectorInfo afterRaise = Read(2, 2);

            HostRuns.RunToCompletion(editor, SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"wall\"}");
            SectorInfo afterWall = Read(2, 2);

            HostRuns.RunToCompletion(editor, SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"floor\"}");
            HostRuns.RunToCompletion(editor, SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"box\"}");
            SectorInfo afterFlag = Read(2, 2);

            HostRuns.RunToCompletion(editor, SectorCommandIds.SetDiagonal, "{" + Hall + ", " + Area + ", \"target\": \"floorStep\"}");
            SectorInfo afterDiagonal = Read(2, 2);

            HostRuns.RunToCompletion(editor, SectorCommandIds.ToggleForceFloorSolid, "{" + Hall + ", " + Area + "}");

            return (first, afterRaise, afterWall, afterFlag, afterDiagonal, Read(2, 2), Read(0, 0));
        });

        Assert.AreEqual(before.Floor.XnZn + 256, raised.Floor.XnZn);
        Assert.AreEqual(before.Floor.XpZp + 256, raised.Floor.XpZp);
        Assert.AreEqual(before.Ceiling, raised.Ceiling, "The raise changed the floor only.");
        Assert.AreEqual(SectorType.Wall, wall.Kind);
        CollectionAssert.DoesNotContain(before.Flags.ToArray(), SectorFlag.Box);
        CollectionAssert.Contains(flagged.Flags.ToArray(), SectorFlag.Box);
        Assert.AreEqual(DiagonalSplit.None, before.Floor.Split);
        Assert.AreNotEqual(DiagonalSplit.None, diagonal.Floor.Split);
        Assert.IsFalse(before.ForceFloorSolid);
        Assert.IsTrue(solid.ForceFloorSolid);
        Assert.AreEqual(SectorType.BorderWall, border.Kind, "The sector at the corner of a room is a border wall.");
    }

    [TestMethod]
    public void TheSectorQueryReportsTheDeathFlagsOfALoadedLevel_AndSetFlagRefusesThem()
    {
        (SectorInfo lava, SectorInfo electric, CommandRunResult refused) = WithFixture(static editor =>
        {
            Room hall = editor.Level.Rooms[FixtureLevel.HallSlot]!;

            hall.Sectors[2, 2].Flags |= SectorFlags.DeathLava | SectorFlags.Box;
            hall.Sectors[3, 2].Flags |= SectorFlags.DeathElectricity;

            SectorsResult read = HostRuns.Run(editor, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 2}}", asAgent: true).ReadValue<SectorsResult>()!;

            return (read.Sectors[0], read.Sectors[1], HostRuns.Run(editor, SectorCommandIds.SetFlag, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}, \"flag\": \"deathLava\"}", asAgent: true));
        });

        CollectionAssert.AreEquivalent(new[] { SectorFlag.Box, SectorFlag.DeathLava }, lava.Flags.ToArray());
        CollectionAssert.AreEquivalent(new[] { SectorFlag.DeathElectricity }, electric.Flags.ToArray());
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
    }

    [TestMethod]
    public void TheRoomListGivesANullPartnerForAFlipRoomThatIsNotInTheLevel_AndStillListsTheOtherRooms()
    {
        RoomListResult list = WithFixture(static editor =>
        {
            editor.Level.Rooms[FixtureLevel.FlippedSlot] = null;

            return HostRuns.Run(editor, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!;
        });

        Assert.AreEqual(4, list.Rooms.Count);
        Assert.IsNotNull(list.Rooms[0].Flip);
        Assert.IsNull(list.Rooms[0].Flip?.Partner);
    }

    [TestMethod]
    public void TheRandomStepHeightIsAnArgument_AndWithoutItTheStepIsOneClick()
    {
        const string Rest = ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}, \"surface\": \"floor\", \"direction\": \"up\", \"sharp\": true, \"seed\": 7";

        int[] Run(string step)
            => WithFixture<int[]>(editor =>
            {
                string area = "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}}";
                int[] before = Corners(HostRuns.Run(editor, SectorCommandIds.Get, area, asAgent: true).ReadValue<SectorsResult>()!);

                CommandRunResult run = HostRuns.Run(editor, SectorCommandIds.Randomize, "{" + Hall + Rest + step + "}", asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

                int[] after = Corners(HostRuns.Run(editor, SectorCommandIds.Get, area, asAgent: true).ReadValue<SectorsResult>()!);

                return [.. after.Zip(before, static (a, b) => a - b)];
            });

        int[] byDefault = Run(string.Empty);
        int[] click = Run(", \"stepHeight\": 256");
        int[] half = Run(", \"stepHeight\": 128");

        CollectionAssert.AreEqual(click, byDefault, "Without a step height the step is one click, 256 units.");
        CollectionAssert.AreEqual(click.Select(static delta => delta / 2).ToArray(), half, "The same seed moves the same corners by steps of the given size.");
        Assert.IsTrue(click.Any(static delta => delta != 0), "The run moved something.");

        CommandRunResult refused = WithFixture(editor => HostRuns.Run(editor, SectorCommandIds.Randomize, "{" + Hall + Rest + ", \"stepHeight\": 0}", asAgent: true));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);

        static int[] Corners(SectorsResult result)
            => [.. result.Sectors.SelectMany(static sector => new[] { sector.Floor.XnZn, sector.Floor.XpZn, sector.Floor.XpZp, sector.Floor.XnZp })];
    }

    [TestMethod]
    public void TheSectorQueryRefusesARoomThatDoesNotExistAnAreaThatIsEmptyOrOutsideAndOneOverTheCap()
    {
        (string Json, string Message)[] cases =
        [
            ("{\"room\": 99, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 1, \"z1\": 1}}", "Room 99 does not exist"),
            ("{\"room\": -1, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 1, \"z1\": 1}}", "Room -1 does not exist"),
            ("{\"room\": 0, \"area\": {\"x0\": 5, \"z0\": 2, \"x1\": 2, \"z1\": 4}}", "is empty"),
            ("{\"room\": 0, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 500, \"z1\": 1}}", "is not inside room 0"),
            ("{\"room\": 0, \"area\": {\"x0\": -1, \"z0\": 0, \"x1\": 1, \"z1\": 1}}", "is not inside room 0"),
            ("{\"room\": 0}", "area"),
            ("{\"room\": 0, \"area\": null}", "area"),
            ("{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 39, \"z1\": 39}}", "40 by 40 = 1600 sectors"),
            ("{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 39, \"z1\": 7}}", "at most 256 sectors")
        ];

        (CommandRunOutcome Outcome, string Message)[] runs = WithFixture(editor =>
        {
            editor.Level.Rooms[5] = new Room(editor.Level, 40, 40, editor.Level.Settings.DefaultAmbientLight, "Big");

            return cases.Select(row =>
            {
                CommandRunResult run = HostRuns.Run(editor, SectorCommandIds.Get, row.Json, asAgent: true);

                return (run.Outcome, run.Message ?? string.Empty);
            }).ToArray();
        });

        for (int i = 0; i < cases.Length; i++)
        {
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, runs[i].Outcome, cases[i].Json + ": " + runs[i].Message);
            StringAssert.Contains(runs[i].Message, cases[i].Message, cases[i].Json);
        }
    }

    [TestMethod]
    public void TheCapIs256SectorsOfAnyShape_AndTheLargestAreasAreAnswered()
    {
        (CommandRunResult square, CommandRunResult wide, CommandRunResult strip, CommandRunResult over) = WithFixture(static editor =>
        {
            editor.Level.Rooms[5] = new Room(editor.Level, 40, 40, editor.Level.Settings.DefaultAmbientLight, "Big");

            return (
                HostRuns.Run(editor, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 4, \"z0\": 5, \"x1\": 19, \"z1\": 20}}", asAgent: true),
                HostRuns.Run(editor, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 31, \"z1\": 7}}", asAgent: true),
                HostRuns.Run(editor, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 9, \"x1\": 39, \"z1\": 9}}", asAgent: true),
                HostRuns.Run(editor, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 4, \"z0\": 5, \"x1\": 20, \"z1\": 20}}", asAgent: true));
        });

        Assert.AreEqual(256, SectorServices.MaxReadSectors);
        Assert.AreEqual(256, square.ReadValue<SectorsResult>()?.Sectors.Count, square.Message);
        Assert.AreEqual(256, wide.ReadValue<SectorsResult>()?.Sectors.Count, "A 32 by 8 area is as big as 16 by 16 and is answered: the cap counts sectors, not the sides.");
        Assert.AreEqual(40, strip.ReadValue<SectorsResult>()?.Sectors.Count);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, over.Outcome);
        StringAssert.Contains(over.Message, "17 by 16 = 272 sectors");
        StringAssert.Contains(over.Message, "at most 256 sectors");
    }

    private static T WithFixture<T>(Func<Editor, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Selection.InRoom, Action: (editor, _) => value = body(editor));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
