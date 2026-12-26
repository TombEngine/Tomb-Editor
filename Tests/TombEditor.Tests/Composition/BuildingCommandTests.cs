using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Building command group: the table of the cores, the one undo step of a run, a refusal that leaves the level as it was, and one completing run of each core for the tests of
/// the list of an agent. The plans behind the cores are tested in TombLib.Tests, on Linux.
/// </summary>
[TestClass]
[DoNotParallelize]
public class BuildingCommandTests
{
    // The annex is 8 by 8 sectors at X 8, so its open sectors are 1 to 6 on X and Z; the hall joins it by a wall portal over rows 2 to 4.
    private const int Annex = FixtureLevel.AnnexSlot;

    private static readonly GroupCommandRow[] s_rows =
    [
        new(BuildingCommandIds.Corridor, CommandKind.Action, "Building.Corridor"),
        new(BuildingCommandIds.ConnectRooms, CommandKind.Action, "Building.ConnectRooms"),
        new(BuildingCommandIds.Door, CommandKind.Action, "Building.Door"),
        new(BuildingCommandIds.Stairs, CommandKind.Action, "Building.Stairs"),
        new(BuildingCommandIds.Slope, CommandKind.Action, "Building.Slope"),
        new(BuildingCommandIds.Pit, CommandKind.Action, "Building.Pit"),
        new(BuildingCommandIds.Ledge, CommandKind.Action, "Building.Ledge")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupHaveTheirKindsAndEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<BuildingCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void StairsRiseRowByRow_AndOneUndoTakesTheRunBack()
    {
        WithFixture(static workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;
            CommandRunResult run = HostRuns.Run(workspace, BuildingCommandIds.Stairs, StairsJson(512), asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
            Assert.AreEqual((256, 512), (annex.Sectors[3, 1].Floor.XnZp, annex.Sectors[3, 2].Floor.XnZp), "Two rows of one click each.");

            workspace.Undo.Undo();

            Assert.AreEqual((0, 0), (annex.Sectors[3, 1].Floor.XnZp, annex.Sectors[3, 2].Floor.XnZp), "One undo step takes the whole run back.");
            return 0;
        });
    }

    [TestMethod]
    [DataRow("qa", SectorFace.Floor, SectorFace.Floor_Triangle2)]
    [DataRow("ws", SectorFace.Ceiling, SectorFace.Ceiling_Triangle2)]
    public void ASurfaceThatBecomesFlatAgainAnswersThatItKeepsTheHalfTileOfATriangle(string part, SectorFace first, SectorFace second)
        => WithFixture(editor =>
        {
            Room annex = editor.Level.Rooms[Annex]!;
            string sector = "{\"room\": 1, \"area\": {\"x0\": 3, \"z0\": 3, \"x1\": 3, \"z1\": 3}, \"part\": \"" + part + "\", \"arrow\": \"cornerNE\", \"allowTriangles\": true, \"amount\": ";
            string tile = "{\"room\": 1, \"faces\": [{\"x\": 3, \"z\": 3, \"face\": \"" + first + "\"}, {\"x\": 3, \"z\": 3, \"face\": \"" + second + "\"}], \"texture\": {\"texture\": 0, \"tile\": 1}}";
            int amount = part == "qa" ? 512 : -512;

            Texture();
            Assert.IsNull(Raise(amount).ResizedFaces, "A square that is cut in two is not smeared.");
            Texture();
            CollectionAssert.AreEqual(new[] { new FaceAddress(3, 3, first) }, Raise(-amount).ResizedFaces?.Rooms.Single().Faces.ToArray());

            // What the answer says to do puts the tile right.
            Texture();
            Assert.IsFalse(annex.Sectors[3, 3].GetFaceTexture(first).TextureIsTriangle);
            return 0;

            SectorEditResult Raise(int by)
            {
                CommandRunResult run = HostRuns.Run(editor, SectorCommandIds.Raise, sector + by + "}", asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
                return run.ReadValue<SectorEditResult>()!;
            }

            void Texture()
            {
                CommandRunResult run = HostRuns.Run(editor, TexturingCommandIds.ApplyFaces, tile, asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
            }
        });

    [TestMethod]
    public void AChangeOfTheShapeAnswersTheFacesWithoutATexture_AndTheWallsWhoseTextureItSqueezed()
    {
        const string Wall = "{\"room\": 1, \"area\": {\"x0\": 3, \"z0\": 0, \"x1\": 3, \"z1\": 0}, \"amount\": 512, \"part\": \"qa\"}";
        const string Ledge = "{\"room\": 1, \"area\": {\"x0\": 5, \"z0\": 5, \"x1\": 5, \"z1\": 5}, \"height\": 512}";
        const string Blueprint = "{\"room\": 1, \"blueprint\": \"floor\\nz\\\\x 1\\n5 2\"}";

        WithFixture(static workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;

            TextureAll(annex, TextureArea.None);
            Assert.IsNull(HostRuns.Run(workspace, SectorCommandIds.Raise, Wall, asAgent: true).ReadValue<SectorEditResult>()?.UntexturedFaces, "Nothing is told of a room that has no texture yet.");
            workspace.Undo.Undo();

            TextureArea tile = FixtureLevel.CreateTextureArea(workspace.Level.Settings.Textures[0]);

            TextureAll(annex, tile);

            SectorEditResult? divided = HostRuns.Run(workspace, SectorCommandIds.Raise, Wall, asAgent: true).ReadValue<SectorEditResult>();

            AssertNames(annex, divided?.UntexturedFaces);
            CollectionAssert.AreEqual(new[] { new FaceAddress(3, 0, SectorFace.Wall_PositiveZ_QA) }, divided?.UntexturedFaces?.Rooms.Single().Faces.ToArray());
            CollectionAssert.AreEqual(new[] { new FaceAddress(3, 0, SectorFace.Wall_PositiveZ_Middle) }, divided?.ResizedFaces?.Rooms.Single().Faces.ToArray());
            Assert.AreEqual(tile, annex.Sectors[3, 0].GetFaceTexture(SectorFace.Wall_PositiveZ_Middle), "The texture itself is not touched.");
            annex.Sectors[3, 0].SetFaceTexture(SectorFace.Wall_PositiveZ_QA, tile);

            LedgeAnswer? ledge = HostRuns.Run(workspace, BuildingCommandIds.Ledge, Ledge, asAgent: true).ReadValue<LedgeAnswer>();

            Assert.AreEqual(4, ledge?.UntexturedFaces?.Count, "A block of its own has four sides.");
            Assert.IsNull(ledge?.ResizedFaces);
            AssertNames(annex, ledge?.UntexturedFaces);
            workspace.Undo.Undo();

            CommandRunResult built = HostRuns.Run(workspace, BlueprintCommandIds.Build, Blueprint, asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, built.Outcome, built.Message);
            AssertNames(annex, built.ReadValue<BuildRoomResult>()?.UntexturedFaces);
            return 0;
        });

        static void TextureAll(Room room, TextureArea texture)
        {
            foreach (SectorFaceIdentity face in room.RoomGeometry.VertexRangeLookup.Keys)
                room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, texture);

            room.Rebuild(false);
        }

        static void AssertNames(Room room, FacesToTexture? answer)
        {
            FaceAddress[] holes = [.. room.RoomGeometry.VertexRangeLookup.Keys
                .Where(face => room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face).Texture is null)
                .Select(static face => new FaceAddress(face.Position.X, face.Position.Y, face.Face))];

            Assert.AreNotEqual(0, holes.Length);
            Assert.AreEqual(holes.Length, answer?.Count);
            CollectionAssert.AreEqual(holes, answer?.Rooms.Single(static faces => faces.Room == Annex).Faces.ToArray());
        }
    }

    [TestMethod]
    [DataRow("qa", "floor2", 1, SectorFace.Wall_PositiveZ_QA, SectorFace.Wall_PositiveZ_Floor2)]
    [DataRow("ws", "ceiling2", -1, SectorFace.Wall_PositiveZ_WS, SectorFace.Wall_PositiveZ_Ceiling2)]
    public void ADivisionThatGoesBackToTheSurfaceBesideIt_IsGone_AndTheOtherPieceKeepsItsTexture(string surface, string split, int direction, SectorFace piece, SectorFace division)
    {
        WithFixture(workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;
            TextureArea tile = FixtureLevel.CreateTextureArea(workspace.Level.Settings.Textures[0]);

            Raise(surface, 1024);
            annex.Sectors[3, 0].SetFaceTexture(piece, tile);
            Raise(split, 512);

            Assert.IsTrue(IsDrawn(division) && IsDrawn(piece));

            Raise(split, -512);

            Assert.IsFalse(IsDrawn(division));
            Assert.IsTrue(IsDrawn(piece));
            Assert.AreEqual(tile, annex.Sectors[3, 0].GetFaceTexture(piece));
            return 0;

            void Raise(string part, int amount)
                => Assert.AreEqual(
                    CommandRunOutcome.Completed,
                    HostRuns.Run(workspace, SectorCommandIds.Raise, $"{{\"room\": 1, \"area\": {{\"x0\": 3, \"z0\": 0, \"x1\": 3, \"z1\": 0}}, \"amount\": {direction * amount}, \"part\": \"{part}\"}}", asAgent: true).Outcome);

            bool IsDrawn(SectorFace face)
                => annex.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(3, 0, face));
        });
    }

    [TestMethod]
    public void StairsThatLaraCannotWalk_AreRefused_AndTheLevelStaysAsItWas()
    {
        WithFixture(static workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;
            CommandRunResult run = HostRuns.Run(workspace, BuildingCommandIds.Stairs, StairsJson(1024), asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Unavailable, run.Outcome, "Steps of two clicks are climbs, not steps.");
            StringAssert.Contains(run.Message, "512");
            Assert.AreEqual(0, annex.Sectors[3, 2].Floor.XnZp);
            return 0;
        });
    }

    [TestMethod]
    public void TheBlocksFollowTheMovementLimitsOfTheLevel_NotTheDefaults()
    {
        WithFixture(static workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;
            workspace.Level.Settings.MovementProfile = MovementProfile.Default with { StepHeight = 128 };

            CommandRunResult run = HostRuns.Run(workspace, BuildingCommandIds.Stairs, StairsJson(512), asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Unavailable, run.Outcome, "Steps of one click are climbs for a level whose step is half a click.");
            StringAssert.Contains(run.Message, "128");
            Assert.AreEqual(0, annex.Sectors[3, 2].Floor.XnZp);
            return 0;
        });
    }

    [TestMethod]
    public void ACorridorIsANewRoomJoinedAtBothEnds_AndOneUndoTakesItAway()
    {
        WithFixture(static workspace =>
        {
            int pier = AddPier(workspace);
            int rooms = workspace.Level.ExistingRooms.Count();
            CommandRunResult run = HostRuns.Run(workspace, BuildingCommandIds.Corridor, CorridorJson(pier), asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            CorridorAnswer answer = run.ReadValue<CorridorAnswer>()!;
            Room corridor = workspace.Level.Rooms[answer.Corridor.Room.Slot]!;

            Assert.AreEqual(rooms + 1, workspace.Level.ExistingRooms.Count());
            Assert.AreEqual(Heading.East, answer.Along);
            Assert.AreSame(workspace.Level.Rooms[Annex], corridor.Portals.Single(portal => portal.Direction == PortalDirection.WallNegativeX).AdjoiningRoom);
            Assert.AreSame(workspace.Level.Rooms[pier], corridor.Portals.Single(portal => portal.Direction == PortalDirection.WallPositiveX).AdjoiningRoom);

            workspace.Undo.Undo();

            Assert.AreEqual(rooms, workspace.Level.ExistingRooms.Count(), "One undo step takes the corridor and both its portals away.");
            return 0;
        });
    }

    [TestMethod]
    public void ADoorWithATriggerUnderIt_IsPlacedWithItsTrigger_AndOneUndoTakesBothAway()
    {
        WithFixture(static workspace =>
        {
            Room annex = workspace.Level.Rooms[Annex]!;
            int objects = annex.Objects.Count;
            int triggers = annex.Sectors[5, 5].Triggers.Count;
            CommandRunResult run = HostRuns.Run(workspace, BuildingCommandIds.Door, DoorJson(), asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            DoorAnswer answer = run.ReadValue<DoorAnswer>()!;
            TriggerInstance trigger = annex.Sectors[5, 5].Triggers.Single();

            Assert.AreEqual(180.0f, answer.RotationY, "A door that closes the sector on positive Z faces it.");
            Assert.IsInstanceOfType(trigger.Target, typeof(MoveableInstance));
            Assert.AreEqual(objects + 1, annex.Objects.Count);

            workspace.Undo.Undo();

            Assert.AreEqual((objects, triggers), (annex.Objects.Count, annex.Sectors[5, 5].Triggers.Count), "One undo step takes the door and its trigger away.");
            return 0;
        });
    }

    /// <summary>
    /// One run of each core of the group that completes on the fixture. The cores work in the annex, which the tests of the selection do not select as the unrelated room, and the
    /// corridor run adds a room to lead to first.
    /// </summary>
    /// <returns>The id of each core and the arguments of its run.</returns>
    internal static IEnumerable<(string Id, Func<Workspace, FixtureHandles, string?> Arguments)> AgentRuns()
    {
        yield return (BuildingCommandIds.Corridor, static (workspace, _) => CorridorJson(AddPier(workspace)));
        yield return (BuildingCommandIds.ConnectRooms, static (_, _) => "{\"from\": 0, \"to\": 1, \"area\": {\"x0\": 9, \"z0\": 5, \"x1\": 9, \"z1\": 6}}");
        yield return (BuildingCommandIds.Door, static (_, _) => DoorJson());
        yield return (BuildingCommandIds.Stairs, static (_, _) => StairsJson(512));
        yield return (BuildingCommandIds.Slope, static (_, _) => "{\"room\": 1, \"area\": {\"x0\": 5, \"z0\": 1, \"x1\": 6, \"z1\": 2}, \"up\": \"north\", \"rise\": 512}");
        yield return (BuildingCommandIds.Pit, static (_, _) => "{\"room\": 1, \"area\": {\"x0\": 5, \"z0\": 5, \"x1\": 6, \"z1\": 6}, \"depth\": 512}");
        yield return (BuildingCommandIds.Ledge, static (_, _) => "{\"room\": 1, \"area\": {\"x0\": 1, \"z0\": 5, \"x1\": 2, \"z1\": 6}, \"height\": 512}");
    }

    private static string StairsJson(int rise)
        => "{\"room\": 1, \"area\": {\"x0\": 3, \"z0\": 1, \"x1\": 4, \"z1\": 2}, \"up\": \"north\", \"rise\": " + rise + "}";

    private static string CorridorJson(int to)
        => "{\"from\": 1, \"to\": " + to + "}";

    // A door in annex sector (5, 5) that closes (5, 6), opened by a trigger on its own sector.
    private static string DoorJson()
        => "{\"room\": 1, \"x\": 5, \"z\": 5, \"blocks\": \"north\", \"itemId\": " + DoorId() + ", \"opener\": \"trigger\"}";

    // The first moveable that the catalogs of TombEngine, the game of the fixture, make a door.
    private static uint DoorId()
    {
        CatalogSetup.EnsureLoaded();

        return Enumerable.Range(1, 2000)
            .Select(static id => (uint)id)
            .First(static id => PlaceableCategories.OfMoveable(TRVersion.Game.TombEngine, id) == PlaceableCategory.Door);
    }

    // A room of 6 by 6 sectors four sectors east of the annex, over the same rows, for a corridor to lead to.
    private static int AddPier(Workspace workspace)
    {
        var pier = new Room(workspace.Level, 6, 6, workspace.Level.Settings.DefaultAmbientLight, "Pier") { Position = new VectorInt3(20, 0, 0) };
        int slot = workspace.Level.AssignRoomToFree(pier);

        pier.Rebuild(relight: false);
        return slot;
    }

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
