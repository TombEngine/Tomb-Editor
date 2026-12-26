using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Lights command group: the claim of the Add light commands and of the ambient light command, the table of the cores, the effect and the undo of each core, the refusals of the settings that a type or a game version does not have, the ambient light of a gray-only
/// game version, the relight outside the Lighting mode, and the strict-dialog check that no core shows anything.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LightsCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(LightsCommandIds.Add, CommandKind.Action, "Lights.Add"),
        new(LightsCommandIds.Move, CommandKind.Action, "Lights.Move"),
        new(LightsCommandIds.Edit, CommandKind.Action, "Lights.Edit"),
        new(LightsCommandIds.SetRoomAmbient, CommandKind.Action, "Lights.SetRoomAmbient"),
        new(LightsCommandIds.SetRoomSun, CommandKind.Action, "Lights.SetRoomSun"),
        new(LightsCommandIds.Relight, CommandKind.Action, "Lights.Relight")
    ];

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    [TestMethod]
    public void TheCoresAreActionsWithTheirEnglishTexts_AndTheGroupClaimsTheAddLightCommandsAndTheAmbientLightCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            InteractiveClaim.Verify<LightsCommandContributor>(rig, ["AddPointLight", "AddShadow", "AddSunLight", "AddSpotLight", "AddEffectLight", "AddFogBulb", "EditAmbientLight"]);
        });
    }

    [TestMethod]
    public void EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel()
    {
        foreach ((string name, Func<LightsRig, (string Id, string? Arguments)> build) in UndoCases())
        {
            WithRig(rig =>
            {
                (string id, string? arguments) = build(rig);
                string before = rig.Dump();
                int stepsBefore = rig.UndoSteps;

                rig.Run(id, arguments).AssertCompleted(name);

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
    public void AnAddedLightSitsAboveTheMiddleOfItsSectorWithItsSettings_AndTheAnswerCarriesItsAddress()
    {
        WithRig(rig =>
        {
            Room hall = rig.Handles.Hall;
            CommandRunResult run = rig.Run(LightsCommandIds.Add, Json(new
            {
                room = 0,
                x = 3,
                z = 2,
                type = "spot",
                height = 768,
                settings = new { color = new { r = 1.0f, g = 0.5f, b = 0.25f }, intensity = 0.75f, innerAngle = 10, outerAngle = 30, directionY = 90, directionX = -45 }
            }));

            run.AssertCompleted();

            LightResult added = run.ReadValue<LightResult>()!;
            var light = (LightInstance)rig.Workspace.Get<ObjectLookup>().Resolve(new ObjectTarget(0, added.Light.Object.Index, added.Light.Fingerprint));

            Assert.AreEqual(LightType.Spot, light.Type);
            Assert.AreEqual(hall.GetFloorMidpointPosition(3, 2) + new Vector3(0.0f, 768.0f, 0.0f), light.Position);
            Assert.AreEqual(new Vector3(1.0f, 0.5f, 0.25f), light.Color);
            Assert.AreEqual(0.75f, light.Intensity);
            Assert.AreEqual(10.0f, light.InnerAngle);
            Assert.AreEqual(30.0f, light.OuterAngle);
            Assert.AreEqual(90.0f, light.RotationY);
            Assert.AreEqual(-45.0f, light.RotationX);
            Assert.AreEqual(1.0f, light.InnerRange, "A setting that is left out keeps the default of the type.");
            Assert.IsTrue(added.Support.LightsMoveables && added.Support.BakedIntoRooms, "Tomb Engine bakes a spot light and gives it to the game.");
            Assert.IsTrue(added.LightingPending, "Outside the Lighting mode the editor marks the room instead of baking it.");
            Assert.AreNotSame(light, rig.Workspace.Selection.Object, "The new light is not selected.");
        });
    }

    [TestMethod]
    [DataRow(DiagonalSplit.XnZp)]
    [DataRow(DiagonalSplit.XpZp)]
    [DataRow(DiagonalSplit.XpZn)]
    [DataRow(DiagonalSplit.XnZn)]
    public void TheOpenHalfOfADiagonalWallTakesALight_AndItsSolidHalfDoesNot(DiagonalSplit split)
    {
        WithRig(rig =>
        {
            const float Low = 3072.0f;

            Room hall = rig.Handles.Hall;
            Sector sector = hall.Sectors[3, 3];

            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = split;
            sector.Ceiling.DiagonalSplit = split;
            hall.Rebuild(false);

            SectorEdge open = split.GetApex();
            float openX = open is SectorEdge.XpZp or SectorEdge.XpZn ? 1024.0f : 0.0f;
            float openZ = open is SectorEdge.XnZp or SectorEdge.XpZp ? 1024.0f : 0.0f;

            CommandRunResult run = rig.Run(LightsCommandIds.Add, Json(new { room = 0, x = 3, z = 3, type = "point", height = 512, settings = new { intensity = 1, outerRange = 8 } }));

            run.AssertCompleted();

            LightResult added = run.ReadValue<LightResult>()!;
            var light = (LightInstance)rig.Workspace.Get<ObjectLookup>().Resolve(new ObjectTarget(0, added.Light.Object.Index, added.Light.Fingerprint));

            Assert.AreEqual(1024.0f / 3.0f, Math.Abs(light.Position.X - Low - openX), 0.01f, "The light is a third of the sector away from the corner of the open half.");
            Assert.AreEqual(1024.0f / 3.0f, Math.Abs(light.Position.Z - Low - openZ), 0.01f);
            Assert.AreEqual(sector.Floor.GetHeight(open) + 512.0f, light.Position.Y, 0.01f);

            const float FromCorner = 100.0f;

            rig.Run(LightsCommandIds.Move, Json(new { target = Target(rig.Workspace, light), toX = Low + Math.Abs(openX - FromCorner), toZ = Low + Math.Abs(openZ - FromCorner) })).AssertCompleted();

            CommandRunResult solid = rig.Run(LightsCommandIds.Move, Json(new { target = Target(rig.Workspace, light), toX = Low + 1024.0f - Math.Abs(openX - FromCorner), toZ = Low + 1024.0f - Math.Abs(openZ - FromCorner) }));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, solid.Outcome);
            StringAssert.Contains(solid.Message, "solid half");

            // The baking takes the sector as a full wall, which the answer says.
            Assert.IsTrue(added.Support.Notes.Any(static note => note.Contains("obstructedByGeometry", StringComparison.Ordinal)));

            Vector3 far = new(6144.0f, hall.Sectors[6, 6].Floor.XnZn, 6144.0f);

            Assert.AreEqual(0.0f, RoomGeometry.GetRaytraceResult(hall, light, far, false));

            LightResult free = rig.Run(LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, light), settings = new { obstructedByGeometry = false } })).ReadValue<LightResult>()!;

            Assert.AreEqual(1.0f, RoomGeometry.GetRaytraceResult(hall, light, far, false));
            Assert.IsFalse(free.Support.Notes.Any(static note => note.Contains("obstructedByGeometry", StringComparison.Ordinal)));
        });
    }

    [TestMethod]
    public void AnEditNamesWhatChanged_AndAnEditToTheSameValuesMakesNoUndoStep()
    {
        WithRig(rig =>
        {
            object target = Target(rig.Workspace, rig.Handles.Light);
            LightResult changed = rig.Run(LightsCommandIds.Edit, Json(new { target, settings = new { intensity = 0.25f, outerRange = 8, enabled = false } })).ReadValue<LightResult>()!;

            CollectionAssert.AreEqual(new[] { "intensity", "outerRange", "enabled" }, changed.Changed.ToArray());
            Assert.AreEqual(0.25f, rig.Handles.Light.Intensity);
            Assert.AreEqual(8.0f, rig.Handles.Light.OuterRange);
            Assert.IsFalse(rig.Handles.Light.Enabled);

            int steps = rig.UndoSteps;
            LightResult same = rig.Run(LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), settings = new { intensity = 0.25f } })).ReadValue<LightResult>()!;

            Assert.AreEqual(0, same.Changed.Count);
            Assert.AreEqual(steps, rig.UndoSteps, "Nothing changed, so there is no undo step.");

            // A new type keeps the values of the settings it does not use and checks the settings against the new type.
            LightResult sun = rig.Run(LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), type = "sun", settings = new { directionX = -60 } })).ReadValue<LightResult>()!;

            CollectionAssert.AreEqual(new[] { "type", "directionX" }, sun.Changed.ToArray());
            Assert.AreEqual(8.0f, rig.Handles.Light.OuterRange, "The range of the point light is kept.");
        });
    }

    [TestMethod]
    public void TheCoresRefuseWhatTheTypeOrTheGameVersionDoesNotHave_WithoutChangingAnything()
    {
        foreach ((string name, FixtureKind kind, CommandRunOutcome outcome, Func<LightsRig, (string Id, string Arguments)> build) in RefusalCases())
        {
            WithRig(rig =>
            {
                (string id, string arguments) = build(rig);
                string before = rig.Dump();
                int steps = rig.UndoSteps;
                CommandRunResult run = rig.Run(id, arguments);

                Assert.AreEqual(outcome, run.Outcome, name + ": " + run.Message);
                Assert.IsFalse(string.IsNullOrWhiteSpace(run.Message), name + " says why.");
                Assert.AreEqual(before, rig.Dump(), name + " changed nothing.");
                Assert.AreEqual(steps, rig.UndoSteps, name + " made no undo step.");
            }, kind);
        }
    }

    [TestMethod]
    public void ASunIsAddedToARoomWithoutOne_AndTheOneOfARoomIsChanged_InOneStep()
    {
        WithRig(rig =>
        {
            Room hall = rig.Handles.Hall;
            Room annex = rig.Handles.Annex;
            var existing = new LightInstance(LightType.Sun) { Position = new Vector3(1536.0f, 1024.0f, 1536.0f) };

            hall.AddObject(rig.Workspace.Level, existing);

            int steps = rig.UndoSteps;
            RoomSunResult result = rig.Run(LightsCommandIds.SetRoomSun, Json(new { rooms = new[] { 0, 1 }, settings = new { directionY = 45, directionX = -30, intensity = 0.3f } })).ReadValue<RoomSunResult>()!;

            Assert.AreEqual(steps + 1, rig.UndoSteps, "Both rooms are one step.");
            Assert.IsFalse(result.Rooms[0].Added);
            CollectionAssert.AreEqual(new[] { "intensity", "directionY", "directionX" }, result.Rooms[0].Changed.ToArray());
            Assert.AreEqual(-30.0f, existing.RotationX);
            Assert.IsTrue(result.Rooms[1].Added);

            LightInstance added = annex.Objects.OfType<LightInstance>().Single(static light => light.Type == LightType.Sun);

            Assert.AreEqual(annex.GetLocalCenter(), added.Position, "A new sun sits in the middle of its room.");
            Assert.AreEqual(45.0f, added.RotationY);
            Assert.AreEqual(0.3f, added.Intensity);
            Assert.IsTrue(result.Support.LightsMoveables, "Tomb Engine gives a sun light to the game.");
        });
    }

    [TestMethod]
    public void TheAmbientLightOfATr2LevelIsStoredAsItsBrightnessInGray()
    {
        WithRig(rig =>
        {
            RoomAmbientResult result = rig.Run(LightsCommandIds.SetRoomAmbient, Json(new { rooms = new[] { 0 }, color = new { r = 2.0f, g = 0.0f, b = 0.0f } })).ReadValue<RoomAmbientResult>()!;
            Vector3 stored = rig.Handles.Hall.Properties.AmbientLight;

            Assert.IsTrue(result.ConvertedToGray);
            Assert.AreEqual(stored.X, stored.Y);
            Assert.AreEqual(stored.Y, stored.Z);
            Assert.AreEqual(new ColorValue(stored.X, stored.Y, stored.Z), result.Rooms[0].Color, "The answer gives what the room has.");
        }, FixtureKind.Tr2);
    }

    [TestMethod]
    public void TheRelightBakesThePendingRoomsOutsideTheLightingMode_WithoutAnUndoStepOrAChangeOfTheLevel()
    {
        WithRig(rig =>
        {
            Room hall = rig.Handles.Hall;

            rig.Run(LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), settings = new { intensity = 1.5f } })).AssertCompleted();

            Assert.AreNotEqual(EditorMode.Lighting, rig.Workspace.Modes.Mode);
            Assert.IsTrue(hall.PendingRelight, "Outside the Lighting mode the edit marks the room.");

            string before = rig.Dump();
            int steps = rig.UndoSteps;
            bool unsaved = rig.Workspace.Document.HasUnsavedChanges;
            RelightResult result = rig.Run(LightsCommandIds.Relight, Json(new { rooms = new[] { 0 } })).ReadValue<RelightResult>()!;

            CollectionAssert.AreEqual(new[] { 0 }, result.Rooms.ToArray());
            Assert.IsFalse(hall.PendingRelight, "The room is baked.");
            Assert.AreEqual(steps, rig.UndoSteps);
            Assert.AreEqual(before, rig.Dump());
            Assert.AreEqual(unsaved, rig.Workspace.Document.HasUnsavedChanges);

            RelightResult all = rig.Run(LightsCommandIds.Relight, "{}").ReadValue<RelightResult>()!;

            CollectionAssert.AreEqual(rig.Workspace.Level.ExistingRooms.Select(room => Array.IndexOf(rig.Workspace.Level.Rooms, room)).Order().ToArray(), all.Rooms.ToArray());
        });
    }

    [TestMethod]
    public void EveryCoreRunsWithStrictDialogs_AndShowsNothing()
    {
        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in StrictCases())
        {
            StrictCoreRun run = ObjectsCommandTests.RunStrict(id, arguments, Characterization.Selection.InSectors);

            Assert.AreEqual(outcome, run.Result.Outcome, id + ": " + run.Result.Message);
            run.AssertShowedNothing(id);
        }
    }

    internal static IEnumerable<(string Id, CommandRunOutcome Outcome, Func<Workspace, FixtureHandles, string?> Arguments)> StrictCases()
    {
        const CommandRunOutcome Done = CommandRunOutcome.Completed;

        yield return (LightsCommandIds.Add, Done, (_, _) => Json(new { room = 0, x = 2, z = 2, type = "point", height = 512 }));
        yield return (LightsCommandIds.Move, Done, (workspace, handles) => Json(new { target = Target(workspace, handles.Light), toX = 6656, toY = 1024 }));
        yield return (LightsCommandIds.Edit, Done, (workspace, handles) => Json(new { target = Target(workspace, handles.Light), settings = new { intensity = 0.6f } }));
        yield return (LightsCommandIds.SetRoomAmbient, Done, (_, _) => Json(new { rooms = new[] { 0 }, color = new { r = 0.5f, g = 0.5f, b = 0.6f } }));
        yield return (LightsCommandIds.SetRoomSun, Done, (_, _) => Json(new { rooms = new[] { 1 }, settings = new { directionX = -45 } }));
        yield return (LightsCommandIds.Relight, Done, (_, _) => "{}");

        // Bad input and a refusal: nothing is shown.
        yield return (LightsCommandIds.Edit, CommandRunOutcome.InvalidArguments, (workspace, handles) => Json(new { target = Target(workspace, handles.Light), settings = new { innerAngle = 10 } }));
        yield return (LightsCommandIds.Edit, CommandRunOutcome.Unavailable, (workspace, handles) => Json(new { target = new { room = 0, index = 0, fingerprint = "0000000000000000" }, settings = new { intensity = 1 } }));
    }

    private static IEnumerable<(string Name, Func<LightsRig, (string Id, string? Arguments)> Build)> UndoCases()
    {
        yield return ("add point", static rig => (LightsCommandIds.Add, Json(new { room = 0, x = 2, z = 2, type = "point", height = 512 })));
        yield return ("add sun", static rig => (LightsCommandIds.Add, Json(new { room = 1, x = 3, z = 3, type = "sun", settings = new { directionX = -60 } })));
        yield return ("move", static rig => (LightsCommandIds.Move, Json(new { target = Target(rig.Workspace, rig.Handles.Light), toX = 2560, toZ = 3584 })));
        yield return ("edit", static rig => (LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), type = "spot", settings = new { color = new { r = 0.2f, g = 0.4f, b = 1.0f }, outerAngle = 40 } })));
        yield return ("set ambient", static rig => (LightsCommandIds.SetRoomAmbient, Json(new { rooms = new[] { 0, 1 }, color = new { r = 0.1f, g = 0.1f, b = 0.2f } })));
        yield return ("set sun", static rig => (LightsCommandIds.SetRoomSun, Json(new { rooms = new[] { 0, 1 }, settings = new { directionY = 30, directionX = -50 } })));
    }

    private static IEnumerable<(string Name, FixtureKind Kind, CommandRunOutcome Outcome, Func<LightsRig, (string Id, string Arguments)> Build)> RefusalCases()
    {
        const FixtureKind Ten = FixtureKind.TombEngine;
        const CommandRunOutcome Invalid = CommandRunOutcome.InvalidArguments;
        const CommandRunOutcome Refused = CommandRunOutcome.Unavailable;

        yield return ("angles of a point light", Ten, Invalid, static rig => (LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), settings = new { innerAngle = 10, directionY = 90 } })));
        yield return ("ranges of a sun", Ten, Invalid, static rig => (LightsCommandIds.SetRoomSun, Json(new { rooms = new[] { 0 }, settings = new { outerRange = 4 } })));
        yield return ("dynamic shadows of a sun", Ten, Invalid, static rig => (LightsCommandIds.Add, Json(new { room = 0, x = 2, z = 2, type = "sun", settings = new { castsDynamicShadows = true } })));
        yield return ("a color out of range", Ten, Invalid, static rig => (LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), settings = new { color = new { r = 3.0f, g = 1.0f, b = 1.0f } } })));
        yield return ("nothing to edit", Ten, Invalid, static rig => (LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light) })));
        yield return ("an object that is no light", Ten, Invalid, static rig => (LightsCommandIds.Edit, Json(new { target = new { luaName = "door_main" }, settings = new { intensity = 1 } })));
        yield return ("a sector outside the room", Ten, Invalid, static rig => (LightsCommandIds.Add, Json(new { room = 0, x = 40, z = 2, type = "point" })));
        yield return ("a point outside the room", Ten, Invalid, static rig => (LightsCommandIds.Move, Json(new { target = Target(rig.Workspace, rig.Handles.Light), toX = -100 })));
        yield return ("a room that does not exist", Ten, Invalid, static rig => (LightsCommandIds.SetRoomAmbient, Json(new { rooms = new[] { 99 }, color = new { r = 1, g = 1, b = 1 } })));
        yield return ("a point in a wall", Ten, Invalid, static rig => (LightsCommandIds.Move, Json(new { target = Target(rig.Workspace, rig.Handles.Light), toX = 2560 })));
        yield return ("a sector that is a wall", Ten, Invalid, static rig => (LightsCommandIds.Add, Json(new { room = 0, x = 0, z = 0, type = "point" })));
        yield return ("a stale address", Ten, Refused, static rig => (LightsCommandIds.Move, Json(new { target = new { room = 0, index = 2, fingerprint = "0000000000000000" }, toY = 10 })));
        yield return ("a fog bulb in TR2", FixtureKind.Tr2, Refused, static rig => (LightsCommandIds.Add, Json(new { room = 0, x = 2, z = 2, type = "fogBulb" })));
        yield return ("dynamic shadows in TR2", FixtureKind.Tr2, Refused, static rig => (LightsCommandIds.Edit, Json(new { target = Target(rig.Workspace, rig.Handles.Light), settings = new { castsDynamicShadows = true } })));
        yield return ("a room with two suns", Ten, Refused, static rig =>
        {
            rig.Handles.Annex.AddObject(rig.Workspace.Level, new LightInstance(LightType.Sun) { Position = new Vector3(1536.0f, 512.0f, 1536.0f) });
            rig.Handles.Annex.AddObject(rig.Workspace.Level, new LightInstance(LightType.Sun) { Position = new Vector3(2560.0f, 512.0f, 1536.0f) });

            return (LightsCommandIds.SetRoomSun, Json(new { rooms = new[] { 0, 1 }, settings = new { intensity = 0.2f } }));
        });
    }

    private static string Json(object value)
        => JsonSerializer.Serialize(value, s_json);

    private static object Target(Workspace workspace, ObjectInstance instance)
    {
        ObjectResult described = workspace.Get<ObjectLookup>().Describe(instance);

        return new { room = described.Object.Room, index = described.Object.Index, fingerprint = described.Fingerprint };
    }

    private static void WithRig(Action<LightsRig> body, FixtureKind kind = FixtureKind.TombEngine)
        => StaWorker.Run(
            "A lights test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                try
                {
                    using var rig = new LightsRig(workspace, handles);

                    body(rig);

                    return 0;
                }
                finally
                {
                    workspace.Dispose();
                }
            });

    /// <summary>A workspace over the fixture with a command host: the agent runner for the cores and the runner of the surfaces for the undo.</summary>
    private sealed class LightsRig : IDisposable
    {
        private readonly GroupHostRig _rig;

        public LightsRig(Workspace workspace, FixtureHandles handles)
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
