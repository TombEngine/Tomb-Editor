using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.TextViews;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// <c>rooms.build</c> through the real host: a new room and a reshaped room are one undo step each that undo and redo restore, the map of a room written back changes
/// nothing, a new letter on the border of the hall connects it to the annex, and a refusal (a bad blueprint, or a new portal that leads to no room) leaves the level as it was.
/// </summary>
[TestClass]
[DoNotParallelize]
public class BlueprintCommandTests
{
    private const string NewRoom = "plan\nz\\x 0 1 2 3\n2 # # # #\n1 # . F #\n0 # # # #\nfloor\nz\\x 0 1 2 3\n2 # # # #\n1 # 0>2 1 #\n0 # # # #";

    private static readonly GroupCommandRow[] s_rows = [new(BlueprintCommandIds.Build, CommandKind.Action, "Blueprints.Build")];

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    [TestMethod]
    public void TheCoreIsAnActionWithItsEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<BlueprintCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void ANewRoomAndAReshapeAreOneUndoStepEach_AndTheUndoAndTheRedoRestoreTheLevel()
    {
        foreach ((string name, string arguments) in new[]
        {
            ("a new room", Json(new { blueprint = NewRoom, x = 40, y = 0, z = 40, name = "Built" })),
            ("a reshape", Json(new { blueprint = "plan\nz\\x 6 7\n4 # .\nfloor\nz\\x 6 7\n4 # 3", room = FixtureLevel.HallSlot }))
        })
        {
            WithRig(rig =>
            {
                string before = rig.Dump();
                int stepsBefore = rig.UndoSteps;

                rig.Run(BlueprintCommandIds.Build, arguments).AssertCompleted(name);

                string after = rig.Dump();

                Assert.AreNotEqual(before, after, name + " changed the level.");
                Assert.AreEqual(stepsBefore + 1, rig.UndoSteps, name + " is one step.");

                rig.RunUi("edit.undo").AssertCompleted(name);

                Assert.AreEqual(before, rig.Dump(), name + ": the undo restores the level.");

                rig.RunUi("edit.redo").AssertCompleted(name);

                Assert.AreEqual(after, rig.Dump(), name + ": the redo restores the change.");
            });
        }
    }

    [TestMethod]
    public void ANewRoomIsBuiltInAFreeSlotWhereTheArgumentsPlaceIt_AndTheAnswerDrawsIt()
    {
        WithRig(rig =>
        {
            BuildRoomResult built = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = NewRoom, x = 40, y = 512, z = 40, name = "Built" })).ReadValue<BuildRoomResult>()!;
            Room room = rig.Workspace.Level.Rooms[built.Room]!;

            Assert.IsTrue(built.Built);
            Assert.AreEqual("Built", room.Name);
            Assert.AreEqual(new VectorInt3(40, 512, 40), room.Position);
            Assert.AreEqual((4, 3), (built.SizeX, built.SizeZ));
            CollectionAssert.AreEqual(new[] { "plan", "floor", "ceiling" }, built.Layers.Select(static layer => layer.Name).ToArray());
            Assert.AreEqual("1    # 0>2   1   #", built.Layers[1].Rows[2].Trim());
        });
    }

    [TestMethod]
    public void TheMapOfTheHallWrittenBackChangesNothing_AndMakesNoUndoStep()
    {
        WithRig(rig =>
        {
            RoomMapResult map = rig.Run(TextViewCommandIds.Map, Json(new { room = FixtureLevel.HallSlot, layers = new[] { "plan", "floor", "ceiling" } })).ReadValue<RoomMapResult>()!;
            string blueprint = string.Join('\n', map.Layers.SelectMany(static layer => new[] { layer.Name }.Concat(layer.Rows)));
            int stepsBefore = rig.UndoSteps;

            BuildRoomResult result = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint, room = FixtureLevel.HallSlot })).ReadValue<BuildRoomResult>()!;

            Assert.AreEqual(0, result.SectorsChanged);
            Assert.AreEqual(stepsBefore, rig.UndoSteps);
            CollectionAssert.AreEqual(map.Layers[1].Rows.ToArray(), result.Layers[1].Rows.ToArray());
        });
    }

    [TestMethod]
    public void ANewLetterOnTheEastBorderOfTheHallConnectsItToTheAnnex()
    {
        WithRig(rig =>
        {
            BuildRoomResult result = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = "plan\nz\\x 9\n6 C", room = FixtureLevel.HallSlot })).ReadValue<BuildRoomResult>()!;
            BlueprintPortalResult portal = result.NewPortals.Single();

            Assert.AreEqual(FixtureLevel.AnnexSlot, portal.Destination);
            Assert.AreEqual(PortalDirection.WallPositiveX, portal.Direction);
            Assert.AreEqual(1, result.SectorsChanged, "The sector of the new portal counts, though the letter keeps its shape in the plan.");
            Assert.AreSame(rig.Handles.Annex, rig.Handles.Hall.Sectors[9, 6].WallPortal?.AdjoiningRoom);
            Assert.AreEqual(portal.Letter, result.Layers[0].Rows[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1], "The answer draws the area of the blueprint with the letter that the portal has now.");
        });
    }

    [TestMethod]
    public void ANewRoomHasAtMostTheSectorsThatTheEngineTakes()
    {
        WithRig(rig =>
        {
            CommandRunResult refused = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = PlanOf(33), x = 60, y = 0, z = 60 }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, refused.Message);
            StringAssert.Contains(refused.Message, "at most 32 by 32 sectors");
            rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = PlanOf(32), x = 60, y = 0, z = 60 })).AssertCompleted("32 sectors");
        }, FixtureKind.Tr2);

        // A room of three rows, with one row inside its walls.
        static string PlanOf(int size)
            => "plan\nz\\x " + string.Join(' ', Enumerable.Range(0, size)) + "\n2" + Row(size, inside: '#') + "\n1" + Row(size, inside: '.') + "\n0" + Row(size, inside: '#');

        static string Row(int size, char inside)
            => string.Concat(Enumerable.Range(0, size).Select(x => " " + (x == 0 || x == size - 1 ? '#' : inside)));
    }

    [TestMethod]
    public void ARoomOverTheEngineSizeLimitCanBeReshaped_ButNotGrown()
    {
        WithRig(rig =>
        {
            Level level = rig.Workspace.Level;
            int slot = Array.FindIndex(level.Rooms, static room => room is null);

            // 33 sectors on x, over the limit of 32 of the classic engines, as an old level or a merge of rooms can have.
            level.Rooms[slot] = new Room(level, 33, 3, level.Settings.DefaultAmbientLight, "Long") { Position = new VectorInt3(80, 0, 80) };

            BuildRoomResult reshaped = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = "floor\nz\\x 5\n1 2", room = slot })).ReadValue<BuildRoomResult>()!;

            Assert.AreEqual(1, reshaped.SectorsChanged);
            Assert.AreEqual((33, 3), (reshaped.SizeX, reshaped.SizeZ));

            // The same room grown by one sector to the west.
            int[] columns = [.. Enumerable.Range(-1, 34)];
            string Row(int z, Func<int, string> cell) => z + " " + string.Join(' ', columns.Select(cell));
            string grown = "plan\nz\\x " + string.Join(' ', columns) + "\n"
                + Row(2, static _ => "#") + "\n" + Row(1, static x => x is -1 or 32 ? "#" : ".") + "\n" + Row(0, static _ => "#");
            string before = rig.Dump();
            CommandRunResult refused = rig.Run(BlueprintCommandIds.Build, Json(new { blueprint = grown, room = slot }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, refused.Message);
            StringAssert.Contains(refused.Message, "would be 34 by 3 sectors");
            Assert.AreEqual(before, rig.Dump(), "The refused growth changed nothing.");
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    public void ARefusedBlueprintLeavesTheLevelAsItWas()
    {
        foreach ((string name, string arguments, CommandRunOutcome outcome, string message) in new[]
        {
            ("an unknown symbol", Json(new { blueprint = "plan\nz\\x 6\n4 %", room = FixtureLevel.HallSlot }), CommandRunOutcome.InvalidArguments, "Line 3, column 3"),
            ("a position for a room that exists", Json(new { blueprint = "plan\nz\\x 6\n4 #", room = FixtureLevel.HallSlot, x = 3 }), CommandRunOutcome.InvalidArguments, "for a new room"),

            // The floor changes first; the portal then finds no room below the hall, and the step puts the floor back.
            ("a floor portal over nothing", Json(new { blueprint = "plan\nz\\x 6 7\n4 C .\nfloor\nz\\x 6 7\n4 C 3", room = FixtureLevel.HallSlot }), CommandRunOutcome.Unavailable, "leads to no room")
        })
        {
            WithRig(rig =>
            {
                string before = rig.Dump();
                int stepsBefore = rig.UndoSteps;

                CommandRunResult run = rig.Run(BlueprintCommandIds.Build, arguments);

                Assert.AreEqual(outcome, run.Outcome, name + ": " + run.Message);
                StringAssert.Contains(run.Message, message, name);
                Assert.AreEqual(before, rig.Dump(), name + " changed nothing.");
                Assert.AreEqual(stepsBefore, rig.UndoSteps, name + " made no step.");
            });
        }
    }

    private static string Json(object value)
        => JsonSerializer.Serialize(value, s_json);

    private static void WithRig(Action<BlueprintRig> body, FixtureKind kind = FixtureKind.TombEngine)
        => StaWorker.Run(
            "A blueprint test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                try
                {
                    using var rig = new BlueprintRig(workspace, handles);

                    body(rig);

                    return 0;
                }
                finally
                {
                    workspace.Dispose();
                }
            });

    /// <summary>A workspace over the fixture with a command host: the agent runner for the commands and the runner of the surfaces for the undo.</summary>
    private sealed class BlueprintRig : IDisposable
    {
        private readonly GroupHostRig _rig;

        public BlueprintRig(Workspace workspace, FixtureHandles handles)
        {
            Workspace = workspace;
            Handles = handles;
            _rig = GroupHostRig.Create(workspace);
        }

        public Workspace Workspace { get; }

        public FixtureHandles Handles { get; }

        public int UndoSteps
            => Workspace.Undo.Bridge.History.UndoDescriptions.Count;

        public CommandRunResult Run(string id, string? argumentsJson = null)
            => _rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();

        public CommandRunResult RunUi(string id, string? argumentsJson = null)
            => _rig.Run(id, argumentsJson);

        public string Dump()
            => LevelTextDump.Create(Workspace.Level, LevelDumpOptions.WithoutUiState);

        public void Dispose()
            => _rig.Dispose();
    }
}
