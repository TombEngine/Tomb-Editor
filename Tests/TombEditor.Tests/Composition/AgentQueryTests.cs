using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The read-back queries of the agent for rooms and sectors, <c>rooms.list</c>, <c>rooms.get</c> and <c>sectors.get</c>: the values that they answer on the fixture level, the way that they follow a
/// change, and the refusals of a room that does not exist, an area that is empty or outside the room, and an area over the cap.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AgentQueryTests
{
    private const string Hall = "\"room\": 0";

    [TestMethod]
    public void TheRoomListAnswersEveryRoomOfTheFixtureWithItsSlot()
    {
        RoomListResult list = WithFixture(static workspace => HostRuns.Run(workspace, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!);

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
        (RoomListResult before, RoomListResult after) = WithFixture(static workspace =>
        {
            RoomListResult first = HostRuns.Run(workspace, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!;

            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"outside\"}");
            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{\"room\": 0, \"flag\": \"locked\"}");
            HostRuns.RunToCompletion(workspace, RoomCommandIds.Rename, "{\"room\": 0, \"name\": \"Great hall\"}");
            HostRuns.RunToCompletion(workspace, RoomCommandIds.Delete, "{\"rooms\": [4]}");
            HostRuns.RunToCompletion(workspace, RoomCommandIds.Add, "{\"slot\": 7}");

            return (first, HostRuns.Run(workspace, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!);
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
        (SectorsResult result, Room hall) = WithFixture(static workspace =>
        {
            CommandRunResult run = HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 4, \"z1\": 4}}", asAgent: true);

            return (run.ReadValue<SectorsResult>()!, workspace.Level.Rooms[FixtureLevel.HallSlot]!);
        });

        Assert.AreEqual(0, result.Room);
        Assert.AreEqual(new SectorRect(2, 3, 4, 4), result.Area);
        CollectionAssert.AreEqual(new[] { (2, 3), (2, 4), (3, 3), (3, 4), (4, 3), (4, 4) }, result.Sectors.Select(static sector => (sector.X, sector.Z)).ToArray());

        foreach (SectorInfo info in result.Sectors)
        {
            Sector sector = hall.Sectors[info.X, info.Z];

            Assert.AreEqual(sector.Type, info.Kind);
            Assert.AreEqual((sector.Floor.XnZn, sector.Floor.XpZn, sector.Floor.XpZp, sector.Floor.XnZp, sector.Floor.DiagonalSplit), (info.Floor.XnZn, info.Floor.XpZn, info.Floor.XpZp, info.Floor.XnZp, info.Floor.Split));
            Assert.AreEqual((sector.Ceiling.XnZn, sector.Ceiling.XpZn, sector.Ceiling.XpZp, sector.Ceiling.XnZp, sector.Ceiling.DiagonalSplit), (info.Ceiling.XnZn, info.Ceiling.XpZn, info.Ceiling.XpZp, info.Ceiling.XnZp, info.Ceiling.Split));
            Assert.AreEqual(sector.ForceFloorSolid, info.ForceFloorSolid);
        }

        Assert.AreEqual(SectorType.Floor, result.Sectors[0].Kind);
        Assert.IsTrue(result.Sectors[0].Ceiling.XnZn > result.Sectors[0].Floor.XnZn, "A floor sector has its ceiling above its floor.");
    }

    [TestMethod]
    public void TheSectorQueryShowsWhatTheEditCommandsChange()
    {
        const string Area = "\"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}";

        (SectorInfo before, SectorInfo raised, SectorInfo wall, SectorInfo flagged, SectorInfo diagonal, SectorInfo solid, SectorInfo border) = WithFixture(static workspace =>
        {
            SectorInfo Read(int x, int z)
                => HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": " + x + ", \"z0\": " + z + ", \"x1\": " + x + ", \"z1\": " + z + "}}", asAgent: true)
                    .ReadValue<SectorsResult>()!.Sectors.Single();

            SectorInfo first = Read(2, 2);

            HostRuns.RunToCompletion(workspace, SectorCommandIds.Raise, "{" + Hall + ", " + Area + ", \"amount\": 256}");
            SectorInfo afterRaise = Read(2, 2);

            HostRuns.RunToCompletion(workspace, SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"wall\"}");
            SectorInfo afterWall = Read(2, 2);

            HostRuns.RunToCompletion(workspace, SectorCommandIds.SetKind, "{" + Hall + ", " + Area + ", \"kind\": \"floor\"}");
            HostRuns.RunToCompletion(workspace, SectorCommandIds.SetFlag, "{" + Hall + ", " + Area + ", \"flag\": \"box\"}");
            SectorInfo afterFlag = Read(2, 2);

            HostRuns.RunToCompletion(workspace, SectorCommandIds.SetDiagonal, "{" + Hall + ", " + Area + ", \"target\": \"floorStep\"}");
            SectorInfo afterDiagonal = Read(2, 2);

            HostRuns.RunToCompletion(workspace, SectorCommandIds.ToggleForceFloorSolid, "{" + Hall + ", " + Area + "}");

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
    public void TheSectorQueryAnswersTheExtraSplitsAndTheDiagonals_AndWithFacesTheTextureOfEachFaceByItsIndexInTextureList()
    {
        const string Area = Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 3}";

        (SectorsResult plain, SectorsResult withFaces, TextureListResult textures) = WithFixture(static workspace => (
            HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Area + "}", asAgent: true).ReadValue<SectorsResult>()!,
            HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Area + ", \"faces\": true}", asAgent: true).ReadValue<SectorsResult>()!,
            HostRuns.Run(workspace, LevelInfoCommandIds.ListTextures, null, asAgent: true).ReadValue<TextureListResult>()!));

        // The fixture splits the sector (4, 2) once on the floor and once on the ceiling.
        SectorInfo split = At(plain, 4, 2);

        CollectionAssert.AreEqual(new[] { new SplitHeights(1024, 1024, 768, 768) }, split.ExtraFloorSplits.ToArray());
        CollectionAssert.AreEqual(new[] { new SplitHeights(2560, 2560, 2560, 2560) }, split.ExtraCeilingSplits.ToArray());
        Assert.AreEqual(0, At(plain, 2, 3).ExtraFloorSplits.Count);

        // A diagonal step that cuts off the corner of the lower X and the higher Z leaves the diagonal from the lower X and Z to the higher X and Z.
        Assert.AreEqual(DiagonalSplit.XnZp, At(plain, 3, 2).Floor.Split);
        Assert.AreEqual(SurfaceDiagonal.XnZnToXpZp, At(plain, 3, 2).Floor.Diagonal);

        Assert.IsTrue(plain.Sectors.All(static sector => sector.Faces is null), "Without faces the textures are left out.");
        Assert.AreEqual(plain.Sectors.Count, withFaces.Sectors.Count);

        FaceTexture floor = At(withFaces, 2, 2).Faces!.Single(static face => face.Face == SectorFace.Floor);
        FaceTexture wall = At(withFaces, 2, 2).Faces!.Single(static face => face.Face == SectorFace.Wall_PositiveX_QA);
        FaceTexture invisible = At(withFaces, 5, 3).Faces!.Single(static face => face.Face == SectorFace.Floor);

        Assert.AreEqual(0, floor.Texture);
        Assert.AreEqual("fixture", textures.Textures[floor.Texture!.Value].Name, "The texture id of a face is the index of the texture in textures.list.");
        Assert.AreEqual(new TextureRect(0.0f, 0.0f, 64.0f, 64.0f), floor.Area);
        Assert.AreEqual((BlendMode.Normal, false), (floor.BlendMode, floor.DoubleSided));
        Assert.AreEqual(new TextureRect(64.0f, 64.0f, 128.0f, 128.0f), wall.Area);
        Assert.AreEqual((BlendMode.Additive, true), (wall.BlendMode, wall.DoubleSided));
        Assert.IsTrue(invisible.Invisible);
        Assert.IsNull(invisible.Texture);
        Assert.IsNull(invisible.Area);
        CollectionAssert.Contains(At(withFaces, 3, 2).Faces!.Select(static face => face.Face).ToArray(), SectorFace.Floor_Triangle2);
        Assert.AreEqual(0, At(withFaces, 2, 3).Faces!.Count, "A sector without a textured face has none.");
    }

    [TestMethod]
    public void TheSectorFingerprintStaysForTheSameSectors_AndChangesWithTheSplitDirection()
    {
        (string first, string second, SectorInfo before, SectorsResult after, string other) = WithFixture(static workspace =>
        {
            const string Area = "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 2, \"z1\": 3}}";

            SectorsResult read = HostRuns.Run(workspace, SectorCommandIds.Get, Area, asAgent: true).ReadValue<SectorsResult>()!;
            string again = HostRuns.Run(workspace, SectorCommandIds.Get, Area, asAgent: true).ReadValue<SectorsResult>()!.Fingerprint;
            string elsewhere = HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 6, \"z0\": 6, \"x1\": 6, \"z1\": 6}}", asAgent: true).ReadValue<SectorsResult>()!.Fingerprint;

            HostRuns.RunToCompletion(workspace, SectorCommandIds.FlipSplit, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 3, \"x1\": 2, \"z1\": 3}, \"surface\": \"floor\"}");

            return (read.Fingerprint, again, read.Sectors.Single(), HostRuns.Run(workspace, SectorCommandIds.Get, Area, asAgent: true).ReadValue<SectorsResult>()!, elsewhere);
        });

        Assert.AreEqual(16, first.Length);
        Assert.AreEqual(first, second, "Two reads of unchanged sectors give one fingerprint.");
        Assert.AreNotEqual(first, other, "Other sectors give another fingerprint.");
        Assert.AreNotEqual(before.Floor.Diagonal, after.Sectors.Single().Floor.Diagonal, "Flipping the split of a flat floor turns its diagonal.");
        Assert.AreNotEqual(first, after.Fingerprint, "The fingerprint follows the change.");
    }

    [TestMethod]
    public void TheRoomQueryAnswersTheEnvironmentAndThePortalsOfARoom_WithTheAddressesOfTheObjectsCommands()
    {
        (RoomDetailsResult hall, RoomDetailsResult upper, ObjectListResult hallObjects, RoomDetailsResult flagged) = WithFixture(static workspace =>
        {
            RoomDetailsResult Read(int slot)
                => HostRuns.Run(workspace, RoomCommandIds.Get, "{\"room\": " + slot + "}", asAgent: true).ReadValue<RoomDetailsResult>()!;

            (RoomDetailsResult, RoomDetailsResult, ObjectListResult) first = (
                Read(FixtureLevel.HallSlot),
                Read(FixtureLevel.UpperSlot),
                HostRuns.Run(workspace, ObjectsCommandIds.List, "{" + Hall + "}", asAgent: true).ReadValue<ObjectListResult>()!);

            HostRuns.RunToCompletion(workspace, RoomCommandIds.SetFlag, "{" + Hall + ", \"flag\": \"outside\"}");

            return (first.Item1, first.Item2, first.Item3, Read(FixtureLevel.HallSlot));
        });

        Assert.AreEqual("Hall", hall.Room.Name);
        Assert.AreEqual(FixtureLevel.FlippedSlot, hall.Room.Flip?.Partner);
        Assert.AreEqual(RoomType.Normal, hall.Type);
        Assert.AreEqual(RoomType.Water, upper.Type);
        Assert.AreEqual(new ColorValue(0.25f, 0.25f, 0.25f), hall.AmbientLight);
        Assert.IsTrue(hall.LowestFloor <= 0 && hall.HighestCeiling >= 2816, "The height range spans the corners of the floor and the ceiling.");

        CollectionAssert.AreEquivalent(new int?[] { FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot }, hall.Portals.Select(static portal => portal.Portal.Destination).ToArray());

        PortalEntry ceiling = hall.Portals.Single(static portal => portal.Portal.Direction == PortalDirection.Ceiling);

        Assert.AreEqual(PortalOpacity.TraversableFaces, ceiling.Portal.Opacity);
        Assert.IsTrue(ceiling.Portal.Traversable);
        Assert.AreEqual("portal", hallObjects.Objects[ceiling.Object.Index].Kind, "The index of a portal is its index in objects.list.");
        Assert.AreEqual(hallObjects.Fingerprint, ceiling.Fingerprint);
        Assert.AreEqual(hallObjects.Fingerprint, hall.ObjectsFingerprint);
        Assert.AreEqual(hallObjects.Objects.Count, hall.ObjectCount);

        CollectionAssert.Contains(flagged.Room.Flags.ToArray(), RoomFlag.Outside);
        Assert.AreNotEqual(hall.Fingerprint, flagged.Fingerprint, "The fingerprint follows a change of the room.");
        Assert.AreEqual(hall.ObjectsFingerprint, flagged.ObjectsFingerprint, "A flag is no change of the object list.");
    }

    [TestMethod]
    public void TheRoomQueryRefusesARoomThatDoesNotExist()
    {
        CommandRunResult run = WithFixture(static workspace => HostRuns.Run(workspace, RoomCommandIds.Get, "{\"room\": 42}", asAgent: true));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, run.Outcome);
        StringAssert.Contains(run.Message, "Room 42 does not exist");
    }

    [TestMethod]
    public void TheSectorQueryReportsTheDeathFlagsOfALoadedLevel_AndSetFlagRefusesThem()
    {
        (SectorInfo lava, SectorInfo electric, CommandRunResult refused) = WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;

            hall.Sectors[2, 2].Flags |= SectorFlags.DeathLava | SectorFlags.Box;
            hall.Sectors[3, 2].Flags |= SectorFlags.DeathElectricity;

            SectorsResult read = HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 2}}", asAgent: true).ReadValue<SectorsResult>()!;

            return (read.Sectors[0], read.Sectors[1], HostRuns.Run(workspace, SectorCommandIds.SetFlag, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}, \"flag\": \"deathLava\"}", asAgent: true));
        });

        CollectionAssert.AreEquivalent(new[] { SectorFlag.Box, SectorFlag.DeathLava }, lava.Flags.ToArray());
        CollectionAssert.AreEquivalent(new[] { SectorFlag.DeathElectricity }, electric.Flags.ToArray());
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
    }

    [TestMethod]
    public void TheRoomListGivesANullPartnerForAFlipRoomThatIsNotInTheLevel_AndStillListsTheOtherRooms()
    {
        RoomListResult list = WithFixture(static workspace =>
        {
            workspace.Level.Rooms[FixtureLevel.FlippedSlot] = null;

            return HostRuns.Run(workspace, RoomCommandIds.List, null, asAgent: true).ReadValue<RoomListResult>()!;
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
            => WithFixture<int[]>(workspace =>
            {
                string area = "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 3, \"z1\": 3}}";
                int[] before = Corners(HostRuns.Run(workspace, SectorCommandIds.Get, area, asAgent: true).ReadValue<SectorsResult>()!);

                CommandRunResult run = HostRuns.Run(workspace, SectorCommandIds.Randomize, "{" + Hall + Rest + step + "}", asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

                int[] after = Corners(HostRuns.Run(workspace, SectorCommandIds.Get, area, asAgent: true).ReadValue<SectorsResult>()!);

                return [.. after.Zip(before, static (a, b) => a - b)];
            });

        int[] byDefault = Run(string.Empty);
        int[] click = Run(", \"stepHeight\": 256");
        int[] half = Run(", \"stepHeight\": 128");

        CollectionAssert.AreEqual(click, byDefault, "Without a step height the step is one click, 256 units.");
        CollectionAssert.AreEqual(click.Select(static delta => delta / 2).ToArray(), half, "The same seed moves the same corners by steps of the given size.");
        Assert.IsTrue(click.Any(static delta => delta != 0), "The run moved something.");

        CommandRunResult refused = WithFixture(workspace => HostRuns.Run(workspace, SectorCommandIds.Randomize, "{" + Hall + Rest + ", \"stepHeight\": 0}", asAgent: true));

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

        (CommandRunOutcome Outcome, string Message)[] runs = WithFixture(workspace =>
        {
            workspace.Level.Rooms[5] = new Room(workspace.Level, 40, 40, workspace.Level.Settings.DefaultAmbientLight, "Big");

            return cases.Select(row =>
            {
                CommandRunResult run = HostRuns.Run(workspace, SectorCommandIds.Get, row.Json, asAgent: true);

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
        (CommandRunResult square, CommandRunResult wide, CommandRunResult strip, CommandRunResult over) = WithFixture(static workspace =>
        {
            workspace.Level.Rooms[5] = new Room(workspace.Level, 40, 40, workspace.Level.Settings.DefaultAmbientLight, "Big");

            return (
                HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 4, \"z0\": 5, \"x1\": 19, \"z1\": 20}}", asAgent: true),
                HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 31, \"z1\": 7}}", asAgent: true),
                HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 0, \"z0\": 9, \"x1\": 39, \"z1\": 9}}", asAgent: true),
                HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 5, \"area\": {\"x0\": 4, \"z0\": 5, \"x1\": 20, \"z1\": 20}}", asAgent: true));
        });

        Assert.AreEqual(256, SectorServices.MaxReadSectors);
        Assert.AreEqual(256, square.ReadValue<SectorsResult>()?.Sectors.Count, square.Message);
        Assert.AreEqual(256, wide.ReadValue<SectorsResult>()?.Sectors.Count, "A 32 by 8 area is as big as 16 by 16 and is answered: the cap counts sectors, not the sides.");
        Assert.AreEqual(40, strip.ReadValue<SectorsResult>()?.Sectors.Count);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, over.Outcome);
        StringAssert.Contains(over.Message, "17 by 16 = 272 sectors");
        StringAssert.Contains(over.Message, "at most 256 sectors");
    }

    private static SectorInfo At(SectorsResult result, int x, int z)
        => result.Sectors.Single(sector => sector.X == x && sector.Z == z);

    [TestMethod]
    public void TheSectorQueriesAnswerTheStepHalfThatTheAgentDetachedAndMoved_OfEverySplit_AndLeaveItOutOnceJoined()
    {
        const string Row = "\"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 2}, \"surface\": \"floor\"";
        DiagonalSplit[] splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

        (SectorsResult split, SectorsResult detached, SectorsResult moved, SectorAnswer space, int roomY, SectorsResult joined, string joinedJson) = WithFixture(workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;

            for (int index = 0; index < splits.Length; index++)
                hall.Sectors[2 + index, 2].Floor.DiagonalSplit = splits[index];

            CommandRunResult Read()
                => HostRuns.Run(workspace, SectorCommandIds.Get, "{" + Hall + ", \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 2}}", asAgent: true);

            SectorsResult first = Read().ReadValue<SectorsResult>()!;

            HostRuns.RunToCompletion(workspace, SectorCommandIds.DetachHalves, "{" + Hall + ", " + Row + "}");
            SectorsResult second = Read().ReadValue<SectorsResult>()!;

            // Lowers the step half of each sector at its diagonal corner of the lower X, as the keys of the floor diagonal step do with that corner arrow.
            for (int index = 0; index < splits.Length; index++)
            {
                string arrow = CornerArrow(splits[index].GetDiagonalCorners().AtLowXEnd);
                string area = "\"area\": {\"x0\": " + (2 + index) + ", \"z0\": 2, \"x1\": " + (2 + index) + ", \"z1\": 2}";

                HostRuns.RunToCompletion(workspace, SectorCommandIds.Raise, "{" + Hall + ", " + area + ", \"amount\": -256, \"arrow\": \"" + arrow + "\", \"oppositeDiagonal\": true}");
            }

            SectorsResult third = Read().ReadValue<SectorsResult>()!;
            SectorAnswer report = HostRuns.Run(workspace, SpatialCommandIds.Sector, "{\"room\": 0, \"x\": 2, \"z\": 2}", asAgent: true).ReadValue<SectorAnswer>()!;

            HostRuns.RunToCompletion(workspace, SectorCommandIds.JoinHalves, "{" + Hall + ", " + Row + "}");
            CommandRunResult last = Read();

            return (first, second, third, report, hall.Position.Y, last.ReadValue<SectorsResult>()!, last.Value!.Value.GetRawText());
        });

        for (int index = 0; index < splits.Length; index++)
        {
            SurfaceHeights before = split.Sectors[index].Floor;
            SurfaceHeights after = moved.Sectors[index].Floor;
            int apex = CornerOf(before, splits[index].GetApex());
            string name = splits[index].ToString();

            Assert.AreEqual(splits[index], before.Split, name);
            Assert.IsNull(before.StepHalf, name + ": a step half that is not detached is flat at its apex and left out.");
            Assert.AreEqual(new StepHalfHeights(apex, apex), detached.Sectors[index].Floor.StepHalf, name + ": detaching keeps the shape.");
            Assert.AreEqual(new StepHalfHeights(apex - 256, apex), after.StepHalf, name + ": the arrow moved the step half at its corner of the lower X only.");
            Assert.AreEqual((before.XnZn, before.XpZn, before.XpZp, before.XnZp), (after.XnZn, after.XpZn, after.XpZp, after.XnZp), name + ": the main half and the apex stayed.");
            Assert.IsNull(joined.Sectors[index].Floor.StepHalf, name + ": joined again.");
        }

        Assert.AreEqual(moved.Sectors[0].Floor.StepHalf?.Offset(roomY), space.Floor.StepHalf, "space.sector gives the step half in world heights.");
        Assert.IsFalse(joinedJson.Contains("stepHalf", StringComparison.Ordinal), "A surface whose step half is not detached answers no stepHalf at all, as before.");
    }

    private static string CornerArrow(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => "cornerNW",
        SectorEdge.XpZp => "cornerNE",
        SectorEdge.XpZn => "cornerSE",
        _ => "cornerSW"
    };

    private static int CornerOf(SurfaceHeights heights, SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => heights.XnZp,
        SectorEdge.XpZp => heights.XpZp,
        SectorEdge.XpZn => heights.XpZn,
        _ => heights.XnZn
    };

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
