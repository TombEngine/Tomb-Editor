using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The heights that an agent gives in the engines whose collision knows whole clicks only: every command that takes one refuses a height off the clicks with the nearest whole clicks and
/// changes nothing, takes it with <c>visualOffset</c>, and takes any height in Tomb Engine; the commands of the window take any step height, as before.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WholeClicksTests
{
    private const string HallArea = "\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 2, \"x1\": 7, \"z1\": 3}";

    private static readonly (string Id, string Arguments, string Nearest)[] s_offTheClicks =
    [
        (SectorCommandIds.Raise, "{" + HallArea + ", \"amount\": 100}", "0 and 256"),
        (SectorCommandIds.Raise, "{" + HallArea + ", \"amount\": -300, \"part\": \"ws\"}", "-512 and -256"),
        (SectorCommandIds.Randomize, "{" + HallArea + ", \"surface\": \"floor\", \"direction\": \"up\", \"stepHeight\": 64, \"seed\": 1, \"allowTriangles\": true}", "0 and 256"),
        (SectorCommandIds.Realign, "{" + HallArea + ", \"surface\": \"floor\", \"stepHeight\": 128}", "0 and 256"),
        (SectorCommandIds.ConvertToQuads, "{" + HallArea + ", \"surface\": \"floor\", \"stepHeight\": 128}", "0 and 256"),
        (SectorCommandIds.Smooth, "{" + HallArea + ", \"surface\": \"ceiling\", \"stepHeight\": 300, \"allowTriangles\": true}", "256 and 512"),
        (SectorCommandIds.Average, "{" + HallArea + ", \"surface\": \"floor\", \"stepHeight\": 128}", "0 and 256"),
        (RoomCommandIds.Move, "{\"rooms\": [4], \"y\": 200}", "0 and 256"),
        (BlueprintCommandIds.Build, "{\"room\": 0, \"blueprint\": \"floor\\nz\\\\x 6 7\\n4 1.5 2\"}", "256 and 512"),
        (BlueprintCommandIds.Build, "{\"x\": 60, \"y\": 100, \"z\": 60, \"blueprint\": \"plan\\nz\\\\x 0 1 2\\n2 # # #\\n1 # . #\\n0 # # #\"}", "0 and 256")
    ];

    [TestMethod]
    public void AHeightOffTheClicksIsRefusedWithTheNearestWholeClicks_AndChangesNothing()
    {
        foreach ((string id, string arguments, string nearest) in s_offTheClicks)
        {
            WithWorkspace(FixtureKind.Tr2, (workspace, _) =>
            {
                string before = Dump(workspace);
                int steps = Steps(workspace);
                CommandRunResult run = HostRuns.Run(workspace, id, arguments, asAgent: true);

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, run.Outcome, id + ": " + run.Message);
                StringAssert.Contains(run.Message, "nearest whole clicks are " + nearest + " units", id);
                StringAssert.Contains(run.Message, "visualOffset", id);
                Assert.AreEqual(before, Dump(workspace), id + " changed nothing.");
                Assert.AreEqual(steps, Steps(workspace), id + " made no step.");
            });
        }
    }

    [TestMethod]
    public void AnOffsetThatIsWantedForItsLooksIsTaken_AndTombEngineTakesEveryHeight()
    {
        foreach ((string id, string arguments, _) in s_offTheClicks)
        {
            WithWorkspace(FixtureKind.Tr2, (workspace, _) => Completes(workspace, id, arguments[..^1] + ", \"visualOffset\": true}"));
            WithWorkspace(FixtureKind.TombEngine, (workspace, _) => Completes(workspace, id, arguments));
        }
    }

    [TestMethod]
    public void WholeClicksAndTheSplitsOfAWallNeedNoArgument()
    {
        WithWorkspace(FixtureKind.Tr2, static (workspace, _) =>
        {
            Completes(workspace, SectorCommandIds.Raise, "{" + HallArea + ", \"amount\": -512}");
            Completes(workspace, SectorCommandIds.Raise, "{\"room\": 0, \"area\": {\"x0\": 4, \"z0\": 2, \"x1\": 4, \"z1\": 2}, \"amount\": 100, \"part\": \"floor2\"}");

            // The hall has a floor corner at 128 already: a blueprint that leaves it alone is not refused for it.
            Completes(workspace, BlueprintCommandIds.Build, "{\"room\": 0, \"blueprint\": \"ceiling\\nz\\\\x 6\\n6 11\"}");
        });
    }

    [TestMethod]
    public void TheCornersOfAGhostBlockFollowTheSameRule()
    {
        WithWorkspace(FixtureKind.Tr2, static (workspace, handles) =>
        {
            Room room = handles.Ghost.Room!;
            List<ObjectInstance> objects = [.. ObjectList.Of(room)];
            string target = JsonSerializer.Serialize(new { room = Array.IndexOf(workspace.Level.Rooms, room), index = objects.IndexOf(handles.Ghost), fingerprint = ObjectList.Fingerprint(objects) });
            string arguments = "{\"target\": " + target + ", \"floorCorners\": {\"xnZn\": 128}";

            CommandRunResult refused = HostRuns.Run(workspace, ObjectsCommandIds.Edit, arguments + "}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, refused.Message);
            StringAssert.Contains(refused.Message, "0 and 256 units");

            Completes(workspace, ObjectsCommandIds.Edit, arguments + ", \"visualOffset\": true}");
            Assert.AreEqual(128, handles.Ghost.Floor.XnZn);
        });
    }

    [TestMethod]
    public void ARoomThatIsOffTheClicksCanBeMovedBackToThem()
    {
        WithWorkspace(FixtureKind.Tr2, static (workspace, _) =>
        {
            Room room = workspace.Level.Rooms[4];
            int whole = room.Position.Y;

            room.Position = new VectorInt3(room.Position.X, whole + 128, room.Position.Z);

            CommandRunResult refused = HostRuns.Run(workspace, RoomCommandIds.Move, "{\"rooms\": [4], \"y\": -64}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, refused.Message);

            Completes(workspace, RoomCommandIds.Move, "{\"rooms\": [4], \"y\": -128}");
            Assert.AreEqual(whole, room.Position.Y);
        });
    }

    [TestMethod]
    public void TheCommandsOfTheWindowTakeAnyStepHeight()
    {
        WithWorkspace(FixtureKind.Tr2, static (workspace, handles) =>
        {
            int before = handles.Hall.Sectors[6, 2].Floor.XnZn;

            workspace.Get<UserSectorServices>().Raise(new RaiseArguments(0, new SectorRect(6, 2, 6, 2), 64));

            Assert.AreEqual(before + 64, handles.Hall.Sectors[6, 2].Floor.XnZn);
        });
    }

    private static void Completes(Workspace workspace, string id, string arguments)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, arguments, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + " " + arguments + ": " + run.Message);
    }

    private static string Dump(Workspace workspace)
        => LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

    private static int Steps(Workspace workspace)
        => workspace.Undo.Bridge.History.UndoDescriptions.Count;

    private static void WithWorkspace(FixtureKind kind, Action<Workspace, FixtureHandles> body)
    {
        StaWorker.Run(
            "A whole clicks test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                using (workspace)
                    body(workspace, handles);

                return 0;
            });
    }
}
