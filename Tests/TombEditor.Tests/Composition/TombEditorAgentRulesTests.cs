using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using System.Text.Json;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.AgentSession;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.LevelStyle;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.Triggers;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The list of the commands of Tomb Editor that an agent can reach (<see cref="TombEditorAgentRules"/>): pinned by a golden with the kinds and the shapes of the arguments and answers,
/// every id a core of the real host, every Action run with strict dialogs, and no Interactive command, undo of any step or selection command on it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentRulesTests
{
    // The door has a Lua property for the class, so the run of objects.set-lua-properties has one to set.
    private static IDisposable? s_doorProperties;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Composition", "Goldens");

    // The cores that stay off the list on purpose, each with the reason (see the remarks of TombEditorAgentRules).
    private static readonly Dictionary<string, string> s_withheld = new(StringComparer.Ordinal)
    {
        [RoomCommandIds.SelectConnected] = "it changes the selection of the user only",
        [RoomCommandIds.SelectWhere] = "it changes the selection of the user only",
        [RoomCommandIds.SelectByTags] = "it changes the selection of the user only",
        [RoomCommandIds.SelectPrevious] = "it changes the selection of the user only",
        [RoomCommandIds.SwitchFlip] = "it selects the flip room and changes no level data"
    };

    // The cores that may move the selection of the user, each with the reason. They are fix-ups: the selection would otherwise hold a room, an object or sectors that the command removed, replaced
    // or reshaped. Every other core on the list leaves the selection, the tool action and the camera of the user as they are.
    private static readonly Dictionary<string, string> s_selectionFixUps = new(StringComparer.Ordinal)
    {
        [RoomCommandIds.Delete] = "the selected room is deleted, so the selection moves to the previous room or to the first room that is left",
        [RoomCommandIds.Merge] = "the selected room is merged into the first room, so it leaves the selection",
        [RoomCommandIds.Split] = "the selection of sectors of the selected room is cleared, because the sectors moved to the new room",
        [RoomCommandIds.Crop] = "the selection of sectors of the cropped room follows the crop",
        [RoomCommandIds.Resize] = "the selection of sectors of the resized room follows the resize, as it follows a crop",
        [RoomCommandIds.Transform] = "the transformed rooms are replaced by new rooms, so a selected one is replaced in the selection (the camera stays; the previous-room memory resets, as on the menu path)",
        [ObjectsCommandIds.Delete] = "the selected object is deleted, so it leaves the selection",
        [ObjectsCommandIds.SplitSectorObject] = "the selected object is replaced by its piece, which takes its place in the selection",
        [FlipMapsCommandIds.RemoveRoom] = "the selected flip room is deleted, so the editor selects its base room"
    };

    // The commands of the history and the view, which other tests cover (AgentUndoTests, AgentSessionQueryTests, NavigationCommandTests, LookCommandTests, CurrentViewCommandTests): what they do depends on the history,
    // moves the selection on purpose or needs a graphics device, so the runs of the fixture and the tests of the selection leave them out.
    private static readonly HashSet<string> s_historyAndView = new(StringComparer.Ordinal)
    {
        TombEditorUndoContributor.AgentUndoId,
        AgentSessionCommandIds.Summary,
        AgentSessionCommandIds.UnsavedChanges,
        NavigationCommandIds.Focus,
        NavigationCommandIds.Current,
        NavigationCommandIds.Look
    };

    // The cores that replace the whole level: the selection, the tool action and the view of the old level go with it, so the tests of the selection leave them out.
    private static readonly Dictionary<string, string> s_replaceTheLevel = new(StringComparer.Ordinal)
    {
        [LevelFileCommandIds.New] = "the new level replaces the level of the user",
        [LevelFileCommandIds.Open] = "the opened level replaces the level of the user",
        [LevelFileCommandIds.Import] = "the imported level replaces the level of the user"
    };

    // The files that the runs of the level file cores write and read.
    private static readonly string s_files = Path.Combine(Path.GetTempPath(), "te-agent-rules-" + Guid.NewGuid().ToString("N"));

    // The Queries of the list: they read the level and change nothing, so the tests of the selection leave them out.
    private static readonly HashSet<string> s_queries = new(StringComparer.Ordinal)
    {
        LevelInfoCommandIds.Summary,
        LevelInfoCommandIds.ListPortals,
        LevelInfoCommandIds.ListTriggers,
        LevelInfoCommandIds.ListLights,
        LevelInfoCommandIds.ListVolumes,
        LevelInfoCommandIds.ListEventSets,
        LevelInfoCommandIds.ListTextures,
        LevelBuildCommandIds.CompileLog,
        LevelBuildCommandIds.Check,
        PlayabilityCommandIds.Check,
        SpatialCommandIds.At,
        SpatialCommandIds.Sector,
        SpatialCommandIds.Connection,
        SpatialCommandIds.Route,
        SpatialCommandIds.Jump,
        SpatialCommandIds.LineOfSight,
        RulesCommandIds.Get,
        LevelGuideCommandIds.ReadToolbox,
        LevelGuideCommandIds.Read,
        LevelGuideCommandIds.ReadEngine,
        LevelGuideCommandIds.ReadTriggers,
        LevelGuideCommandIds.ReadDesign,
        LevelGuideCommandIds.ReadPlay,
        LevelStyleCommandIds.Measure,
        RoomCommandIds.List,
        RoomCommandIds.Get,
        SectorCommandIds.Get,
        ObjectsCommandIds.List,
        ObjectsCommandIds.Get,
        ObjectsCommandIds.GetLuaProperties,
        TextViewCommandIds.Map,
        TextViewCommandIds.Section,
        SeamCommandIds.List,
        PathfindingCommandIds.Summary,
        PathfindingCommandIds.Map,
        PathfindingCommandIds.Sector,
        PathfindingCommandIds.Reach,
        TexturingCommandIds.Preview,
        TexturingCommandIds.Sheet,
        TexturingCommandIds.GetTileMaps,
        TexturingAssistantCommandIds.Tiles,
        TexturingAssistantCommandIds.Check,
        PlaceablesCommandIds.List,
        PlaceablesCommandIds.Describe,
        TriggersCommandIds.Options,
        FlipMapsCommandIds.List,
        CamerasCommandIds.ListFlybys,
        ImportedGeometryCommandIds.List,
        LevelSetupCommandIds.Get,
        LevelSetupCommandIds.ListSounds,
        LightingAssistantCommandIds.Levels,
        LightingAssistantCommandIds.Check,
        NavigationCommandIds.Current,
        NavigationCommandIds.Look,
        NavigationCommandIds.Selection,
        AgentSessionCommandIds.Summary,
        AgentSessionCommandIds.UnsavedChanges
    };

    // The cores that have a room of the island or of the annex in their arguments, so the unrelated selection of the test sits on the other one of the two.
    private static readonly HashSet<string> s_touchesIsland = new(StringComparer.Ordinal) { RoomCommandIds.Delete, RoomCommandIds.Move, RoomCommandIds.Crop, RoomCommandIds.Resize };

    [ClassInitialize]
    public static void GiveTheDoorLuaProperties(TestContext _)
        => s_doorProperties = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);

    [ClassCleanup]
    public static void DeleteFiles()
    {
        s_doorProperties?.Dispose();

        if (Directory.Exists(s_files))
            Directory.Delete(s_files, recursive: true);
    }

    [TestMethod]
    public void TheListOfTheCommandsOfAnAgentIsPinned_WithTheKindsAndTheShapesOfTheirArgumentsAndAnswers()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            var text = new StringBuilder();

            foreach (string id in TombEditorAgentRules.CommandIds.Concat(TombEditorAgentRules.FullControlOnly))
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id + " is a command of the catalog.");

                _ = text.Append("id: ").AppendLine(id)
                    .Append("kind: ").AppendLine(descriptor.Kind.ToString())
                    .Append("arguments: ").AppendLine(descriptor.ParameterSchema.ToString())
                    .Append("answer: ").AppendLine(descriptor.ResultSchema?.ToString() ?? "(none)")
                    .AppendLine();
            }

            Golden.Verify(s_goldenFolder, "AgentCommands", text.ToString());
        });
    }

    [TestMethod]
    public void TheRuleHoldsTheListAndNothingElse()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            AgentAllowRule rule = TombEditorAgentDefinition.CreatePermissions(rig.Host).Rule;

            string[] reachable = [.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly];

            Assert.AreEqual(reachable.Length, reachable.Distinct(StringComparer.Ordinal).Count(), "No id is on the lists twice.");
            Assert.AreEqual(reachable.Length, rule.CommandIds.Count);

            foreach (CommandDescriptor descriptor in rig.Host.Catalog.Descriptors)
                Assert.AreEqual(reachable.Contains(descriptor.Id), rule.Allows(descriptor), descriptor.Id);
        });
    }

    [TestMethod]
    public void EveryIdOnTheListIsRegisteredInTheRealHost_AsAnActionOrAQuery()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            foreach (string id in TombEditorAgentRules.CommandIds)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id + " is registered once.");
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.IsTrue(descriptor.Kind is CommandKind.Action or CommandKind.Query, id + " is an Action or a Query, not " + descriptor.Kind + ".");
                Assert.AreEqual(s_queries.Contains(id), descriptor.Kind == CommandKind.Query, id + " is a Query exactly when the tests count it as one.");
            }
        });
    }

    [TestMethod]
    public void EveryCommandOfTheListIsRecommendedButTheLevelFiles_AndUndoAndRedoOfAnyStepAreReachedOnlyInFullControl()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);
            AgentPermissionSet permissions = TombEditorAgentDefinition.CreatePermissions(rig.Host);

            Assert.AreEqual(TombEditorAgentRules.CommandIds.Count + TombEditorAgentRules.FullControlOnly.Count, permissions.Permissions.Count, "Every command of the lists can be reached.");

            foreach (AgentPermission permission in permissions.Permissions.Where(static permission => !permission.IsFullControlOnly))
            {
                Assert.AreEqual(
                    !TombEditorAgentRules.OffByDefault.Contains(permission.CommandId),
                    permission.IsRecommended,
                    permission.CommandId + " is recommended unless it writes files or cannot be undone: a query, a step that the user can undo or the undo of a step of the agent.");
            }

            CollectionAssert.AreEqual(
                TombEditorAgentRules.FullControlOnly.ToArray(),
                permissions.Permissions.Where(static permission => permission.IsFullControlOnly).Select(static permission => permission.CommandId).ToArray(),
                "Undo and redo of any step, the user's included, are reached only in Full control.");

            foreach (string id in TombEditorAgentRules.FullControlOnly)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(permissions.Find(id)?.Description), id + " is described for the model.");
                Assert.IsFalse(permissions.RunsWithoutAsking(AgentToolSettings.Off with { Enabled = true, AutoChoices = new Dictionary<string, bool> { [id] = true } }, id), id + " never runs in Auto.");
            }
        });
    }

    [TestMethod]
    public void NoInteractiveCommandAndNoWithheldCoreIsOnTheList()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            foreach (CommandDescriptor descriptor in rig.Host.Catalog.Descriptors.Where(static descriptor => descriptor.Kind == CommandKind.Interactive))
                Assert.IsFalse(TombEditorAgentRules.CommandIds.Contains(descriptor.Id), descriptor.Id + " is Interactive.");

            foreach ((string id, string reason) in s_withheld)
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out _), id + " is a command of the catalog, so the list of the withheld ids is not stale.");
                Assert.IsFalse(TombEditorAgentRules.CommandIds.Contains(id), id + " is out of reach: " + reason + ".");
            }
        });
    }

    [TestMethod]
    public void EveryCoreOfTheGroupsIsOnTheListOrWithheldWithAReason()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            string[] claimed = [.. rig.Services.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds)];
            string[] cores = [.. rig.Host.Catalog.Descriptors
                .Where(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query)
                .Select(static descriptor => descriptor.Id)
                .Where(id => !claimed.Contains(id))];

            foreach (string id in cores)
                Assert.IsTrue(TombEditorAgentRules.CommandIds.Contains(id) || TombEditorAgentRules.FullControlOnly.Contains(id) || s_withheld.ContainsKey(id), id + " is neither on the lists nor withheld on purpose.");
        });
    }

    [TestMethod]
    public void EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing()
    {
        Dictionary<string, (Characterization.Selection Selection, Func<Workspace, FixtureHandles, string?> Arguments)> runs = Runs();

        foreach (string id in TombEditorAgentRules.CommandIds.Where(static id => !s_historyAndView.Contains(id)))
        {
            Assert.IsTrue(runs.TryGetValue(id, out var run), id + " has no run in the tables of the groups.");

            StrictCoreRun result = ObjectsCommandTests.RunStrict(id, run.Arguments, run.Selection);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Result.Outcome, id + ": " + result.Result.Message);
            result.AssertShowedNothing(id);
        }
    }

    [TestMethod]
    public void NoListedActionTouchesTheSelectionOfTheUser_ExceptTheFixUpsThatAreNamed()
    {
        Dictionary<string, (Characterization.Selection Selection, Func<Workspace, FixtureHandles, string?> Arguments)> runs = Runs();
        string[] actions = Actions();

        foreach (string id in actions)
        {
            // 1. The selection of the user is on a room and an object that the core does not touch, with a tool action started: nothing changes.
            Characterization.Selection unrelated = new("unrelated", EditorMode.Geometry, [s_touchesIsland.Contains(id) ? FixtureLevel.AnnexSlot : FixtureLevel.IslandSlot], new RectangleInt2(1, 1, 2, 2), s_touchesIsland.Contains(id) ? "AnnexStatic" : "IslandStatic");
            (SelectionState before, SelectionState after, CommandRunResult result, int cameraResets) = RunOnSelection(id, unrelated, runs[id].Arguments, startAction: true);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
            Assert.AreEqual(before, after, id + " changed the selection or the tool action of the user, which is not on the list of the fix-ups.");
            Assert.AreEqual(0, cameraResets, id + " reset the camera of the user.");

            // 2. The selection of the user is on the thing that the core changes: only the named fix-ups may move it, and none of them moves the view.
            (Characterization.Selection affected, string? selectedObject) = Affected(id, runs[id].Selection);

            (before, after, result, cameraResets) = RunOnSelection(id, affected, runs[id].Arguments, startAction: false, selectedObject);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

            // The deleted room is the selected room, so the selection has to move and the editor moves the view with it; no other run moves the view.
            if (id != RoomCommandIds.Delete)
                Assert.AreEqual(0, cameraResets, id + " reset the camera of the user.");

            if (!s_selectionFixUps.ContainsKey(id))
                Assert.AreEqual(before, after, id + " changed the selection of the user, which is not on the list of the fix-ups.");
            else if (id == RoomCommandIds.Transform)
                Assert.AreNotEqual(before, after, id + " replaced the rooms, so a selected one is swapped for its new room.");
        }

        foreach (string id in s_selectionFixUps.Keys)
            Assert.IsTrue(actions.Contains(id), id + " is a fix-up of the list, so it is on the list.");
    }

    [TestMethod]
    public void NoListedActionTouchesTheSelectionWhicheverObjectTheUserHasSelected_ExceptTheFixUpsThatAreNamed()
    {
        Dictionary<string, (Characterization.Selection Selection, Func<Workspace, FixtureHandles, string?> Arguments)> runs = Runs();

        // Nothing selected, and each kind of object in turn (Lara is added to the fixture by the run).
        string?[] selectedObjects = [null, "Lara", "Door", "Statue", "Light", "Camera", "Sink", "WallPortal", "CeilingPortal", "SwitchTrigger", "Ghost"];

        var problems = new List<string>();

        foreach (string id in Actions())
        {
            foreach (string? name in selectedObjects)
            {
                string what = id + " with " + (name ?? "nothing") + " selected";
                (SelectionState before, SelectionState after, CommandRunResult result, int cameraResets) = RunOnSelection(id, Characterization.Selection.InRoom, runs[id].Arguments, startAction: false, name);

                if (result.Outcome != CommandRunOutcome.Completed)
                    problems.Add(what + " did not complete: " + result.Message);
                else if (!MayMoveSelection(id, name) && !before.Equals(after))
                    problems.Add(what + " changed the selection of the user, which is not a fix-up of the list.");
                else if (!MayMoveSelection(id, name) && cameraResets > 0)
                    problems.Add(what + " reset the camera of the user.");
            }
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void ATransformSwapsOnlyTheTransformedRoomsInTheSelection_AndTheCameraAndTheSelectedRoomStay()
    {
        // The island is the selected room and the hall is selected too; only the hall (with its flip room) is transformed.
        var selection = new Characterization.Selection("partial", EditorMode.Geometry, [FixtureLevel.IslandSlot, FixtureLevel.HallSlot], null, null);
        SelectionState? before = null;
        SelectionState? after = null;
        Room? island = null;
        Room? newHall = null;
        int cameraResets = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, selection, Action: (workspace, _) =>
        {
            workspace.Hear(eventObject =>
            {
                if (eventObject is CameraResetMessage)
                    cameraResets++;
            });

            island = workspace.Level.Rooms[FixtureLevel.IslandSlot];
            before = SelectionState.Of(workspace);

            CommandRunResult result = HostRuns.Run(workspace, RoomCommandIds.Transform, "{\"rooms\": [0], \"transformation\": \"rotateClockwise\", \"removeOutsidePortals\": true}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);

            newHall = workspace.Level.Rooms[FixtureLevel.HallSlot];
            after = SelectionState.Of(workspace);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());
        Assert.IsNotNull(before);
        Assert.IsNotNull(after);
        Assert.AreEqual(2, before.Rooms.Count);
        Assert.AreSame(island, before.Room, "The island is the selected room.");
        Assert.AreSame(island, after.Room, "The selected room stays.");
        Assert.AreEqual(2, after.Rooms.Count);
        Assert.AreSame(island, after.Rooms[0]);
        Assert.AreSame(newHall, after.Rooms[1], "The hall in the selection is its new room.");
        Assert.AreNotSame(before.Rooms[1], after.Rooms[1]);
        Assert.AreEqual(0, cameraResets, "The view of the user does not move.");
    }

    // The runs that may move the selection of the user: the fix-ups of the list, and only when the selected object is the one that the core removes, replaces or reshapes.
    private static bool MayMoveSelection(string id, string? selectedObject)
        => id switch
        {
            ObjectsCommandIds.Delete => selectedObject == "Door",
            ObjectsCommandIds.SplitSectorObject => selectedObject == "SwitchTrigger",

            // The merge empties the rooms of the annex and the upper room, so the portals of the hall that lead to them go with them.
            RoomCommandIds.Merge => selectedObject is "WallPortal" or "CeilingPortal",

            // These run on the hall, which is the selected room here, and replace it or reshape it.
            RoomCommandIds.Transform or RoomCommandIds.Split => true,
            _ => false
        };

    // The Actions of the list that leave the level in place, which the tests of the selection run.
    private static string[] Actions()
    {
        string[] actions = [.. TombEditorAgentRules.CommandIds.Where(static id => !s_queries.Contains(id) && !s_historyAndView.Contains(id) && !s_replaceTheLevel.ContainsKey(id))];

        Assert.AreEqual(
            TombEditorAgentRules.CommandIds.Count - s_queries.Union(s_historyAndView).Count() - s_replaceTheLevel.Count,
            actions.Length,
            "The commands of the list that the tests of the selection leave out are the queries, the commands of the history and the view, and the cores that replace the level.");

        return actions;
    }

    // The selection of the user on the thing that a core changes: the rooms that its arguments name, the object that it works on, or the sectors of its area.
    private static (Characterization.Selection Selection, string? SelectedObject) Affected(string id, Characterization.Selection fromTable)
    {
        var area = new RectangleInt2(1, 1, 2, 2);

        return id switch
        {
            RoomCommandIds.Delete or RoomCommandIds.Move or RoomCommandIds.Crop or RoomCommandIds.Resize => (new("affected", EditorMode.Geometry, [FixtureLevel.IslandSlot], area, "IslandStatic"), null),
            RoomCommandIds.Merge => (new("affected", EditorMode.Geometry, [FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot], area, null), null),
            RoomCommandIds.Transform => (new("affected", EditorMode.Map2D, [FixtureLevel.HallSlot, FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot, FixtureLevel.FlippedSlot], null, null), null),
            ObjectsCommandIds.SplitSectorObject => (Characterization.Selection.ObjectAndSectors("SwitchTrigger", new RectangleInt2(6, 2, 6, 2)), null),
            ObjectsCommandIds.AssignScriptId => (Characterization.Selection.InRoom, "Sink"),
            ObjectsCommandIds.ColorStaticMeshes => (Characterization.Selection.InRoom, "Statue"),
            ObjectsCommandIds.MoveLara => (Characterization.Selection.InRoom, "Lara"),
            _ when id.StartsWith("objects.", StringComparison.Ordinal) => (Characterization.Selection.InRoom, "Door"),
            _ => (fromTable, null)
        };
    }

    // The state of the editor that an agent must leave alone: the references that the user's next command acts on.
    private sealed record SelectionState(Room? Room, IReadOnlyList<Room> Rooms, string Sectors, ObjectInstance? Object, object? Action)
    {
        public static SelectionState Of(Workspace workspace)
            => new(workspace.Room, [.. workspace.Selection.Rooms], workspace.Selection.Sectors.Valid ? workspace.Selection.Sectors.Bounds.ToString() : "none", workspace.Selection.Object, workspace.Modes.Action);

        public bool Equals(SelectionState? other)
            => other is not null
                && ReferenceEquals(Room, other.Room)
                && Rooms.SequenceEqual(other.Rooms)
                && Sectors == other.Sectors
                && ReferenceEquals(Object, other.Object)
                && ReferenceEquals(Action, other.Action);

        public override int GetHashCode()
            => HashCode.Combine(Room, Rooms.Count, Sectors, Object, Action);
    }

    // Runs a core as an agent does, with the user's selection as given, and tells the selection before and after, the answer and the resets of the camera. Lara is added to the fixture first, and
    // selectedObject, when given, is selected after the selection of the fixture is applied ("Lara" or the name of an object of the fixture).
    private static (SelectionState Before, SelectionState After, CommandRunResult Result, int CameraResets) RunOnSelection(
        string id,
        Characterization.Selection selection,
        Func<Workspace, FixtureHandles, string?> arguments,
        bool startAction,
        string? selectedObject = null)
    {
        using var strict = new DialogServiceScope(strict: true);

        SelectionState? before = null;
        SelectionState? after = null;
        CommandRunResult? result = null;
        int cameraResets = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, selection, Action: (workspace, handles) =>
        {
            // The fixture has no Lara, so the run adds her to the hall, where the first moveable of that id is the one that objects.move-lara moves.
            MoveableInstance lara = FixtureLevel.PlaceLara(workspace.Level);

            if (selectedObject is not null)
                workspace.Selection.SelectObject(selectedObject == "Lara" ? lara : handles.Get(selectedObject));

            if (startAction)
                workspace.Modes.SetAction(new EditorActionPlace(false, static (_, _) => new SinkInstance()));

            workspace.Hear(eventObject =>
            {
                if (eventObject is CameraResetMessage)
                    cameraResets++;
            });

            before = SelectionState.Of(workspace);
            result = HostRuns.Run(workspace, id, arguments(workspace, handles), null, strict.Messages, asAgent: true);
            after = SelectionState.Of(workspace);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, id + ": " + failure);

        return (before ?? throw new InvalidOperationException("The run did not start."), after ?? throw new InvalidOperationException("The run did not end."), result ?? throw new InvalidOperationException("The run gave no answer."), cameraResets);
    }

    /// <summary>Lists the ids of every action that an agent can reach in any mode; the other listed ids are queries, which change nothing.</summary>
    /// <returns>The ids.</returns>
    internal static IEnumerable<string> ReachableActions()
        => TombEditorAgentRules.CommandIds.Concat(TombEditorAgentRules.FullControlOnly).Where(static id => !s_queries.Contains(id));

    // One run of each core of the list that completes on the fixture, from the tables that the groups run their cores by.
    internal static Dictionary<string, (Characterization.Selection Selection, Func<Workspace, FixtureHandles, string?> Arguments)> Runs()
    {
        var runs = new Dictionary<string, (Characterization.Selection, Func<Workspace, FixtureHandles, string?>)>(StringComparer.Ordinal);

        foreach (object[] row in RoomGroupTests.Cores)
        {
            string json = (string)row[1];
            Characterization.Selection selection = (string)row[2] == "previous" ? CommandCases.Find("SelectPreviousRoom").Selection : Characterization.Selection.InRoom;

            runs.TryAdd((string)row[0], (selection, (_, _) => json.Length == 0 ? null : json));
        }

        foreach (object[] row in SectorGroupTests.Cores)
        {
            string json = (string)row[1];

            runs.TryAdd((string)row[0], (Characterization.Selection.InSectors, (_, _) => json));
        }

        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in ObjectsCommandTests.StrictCases())
        {
            if (outcome == CommandRunOutcome.Completed)
                runs.TryAdd(id, (Characterization.Selection.InSectors, arguments));
        }

        foreach ((string id, Func<Workspace, FixtureHandles, string?> arguments) in TexturingCommandTests.AgentRuns())
            runs.TryAdd(id, (Characterization.Selection.InRoom, arguments));

        foreach ((string id, Func<Workspace, FixtureHandles, string?> arguments) in BuildingCommandTests.AgentRuns())
            runs.TryAdd(id, (Characterization.Selection.InRoom, arguments));

        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in LightsCommandTests.StrictCases())
        {
            if (outcome == CommandRunOutcome.Completed)
                runs.TryAdd(id, (Characterization.Selection.InSectors, arguments));
        }

        foreach ((string id, CommandRunOutcome outcome, Func<Workspace, FixtureHandles, string?> arguments) in LevelDataCommandTests.StrictCases())
        {
            if (outcome == CommandRunOutcome.Completed)
                runs.TryAdd(id, (LevelDataCommandTests.SelectionFor(id), arguments));
        }

        runs.TryAdd(RoomCommandIds.List, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(RoomCommandIds.Get, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(ObjectsCommandIds.Get, (Characterization.Selection.InRoom, (_, _) => "{\"target\": {\"luaName\": \"door_main\"}}"));
        runs.TryAdd(LevelInfoCommandIds.Summary, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(LevelInfoCommandIds.ListPortals, (Characterization.Selection.InRoom, (_, _) => "{}"));
        runs.TryAdd(LevelInfoCommandIds.ListTriggers, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(LevelInfoCommandIds.ListLights, (Characterization.Selection.InRoom, (_, _) => "{}"));
        runs.TryAdd(LevelInfoCommandIds.ListVolumes, (Characterization.Selection.InRoom, (_, _) => "{}"));
        runs.TryAdd(LevelInfoCommandIds.ListEventSets, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(LevelInfoCommandIds.ListTextures, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(SpatialCommandIds.At, (Characterization.Selection.InRoom, (_, _) => "{\"x\": 1536, \"y\": 500, \"z\": 1536}"));
        runs.TryAdd(SpatialCommandIds.Sector, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0, \"x\": 1, \"z\": 1}"));
        runs.TryAdd(SpatialCommandIds.Connection, (Characterization.Selection.InRoom, (_, _) => "{\"from\": 0, \"to\": 1}"));
        runs.TryAdd(SpatialCommandIds.Route, (Characterization.Selection.InRoom, (_, _) => "{\"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 1, \"x\": 5, \"z\": 5}}"));
        runs.TryAdd(SpatialCommandIds.Jump, (Characterization.Selection.InRoom, (_, _) => "{\"from\": {\"room\": 0, \"x\": 1, \"z\": 7}, \"to\": {\"room\": 0, \"x\": 1, \"z\": 5}}"));
        runs.TryAdd(SpatialCommandIds.LineOfSight, (Characterization.Selection.InRoom, (_, _) => "{\"from\": {\"x\": 1536, \"y\": 1000, \"z\": 3584}, \"to\": {\"x\": 12000, \"y\": 1000, \"z\": 3584}}"));
        runs.TryAdd(RulesCommandIds.Get, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(RulesCommandIds.SetMovement, (Characterization.Selection.InRoom, (_, _) => "{\"grabGap\": 3.2}"));
        runs.TryAdd(RulesCommandIds.ResetMovement, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(RulesCommandIds.SetOnlySquares, (Characterization.Selection.InRoom, (_, _) => "{\"onlySquares\": true}"));
        runs.TryAdd(LevelGuideCommandIds.ReadToolbox, (Characterization.Selection.InRoom, (_, _) => "{\"section\": \"cameras\"}"));
        runs.TryAdd(LevelGuideCommandIds.Read, (Characterization.Selection.InRoom, (_, _) => "{\"section\": \"jumps\"}"));
        runs.TryAdd(LevelGuideCommandIds.ReadEngine, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(LevelGuideCommandIds.ReadTriggers, (Characterization.Selection.InRoom, (_, _) => "{\"section\": \"recipes\"}"));
        runs.TryAdd(LevelGuideCommandIds.ReadPlay, (Characterization.Selection.InRoom, (_, _) => "{\"section\": \"limits\"}"));
        runs.TryAdd(LevelGuideCommandIds.ReadDesign, (Characterization.Selection.InRoom, (_, _) => "{\"guide\": \"tomb-raider-4\"}"));
        runs.TryAdd(LevelStyleCommandIds.Measure, (Characterization.Selection.InRoom, (_, _) => "{\"style\": \"tomb-raider-4\"}"));
        runs.TryAdd(TextViewCommandIds.Map, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(TextViewCommandIds.Section, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0, \"axis\": \"x\", \"at\": 2}"));
        runs.TryAdd(TexturingAssistantCommandIds.Tiles, (Characterization.Selection.InRoom, (_, _) => "{\"texture\": 0}"));
        runs.TryAdd(TexturingAssistantCommandIds.Check, (Characterization.Selection.InRoom, (_, _) => "{\"rooms\": [0]}"));
        runs.TryAdd(SeamCommandIds.List, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(PathfindingCommandIds.Summary, (Characterization.Selection.InRoom, (_, _) => null));
        runs.TryAdd(PathfindingCommandIds.Map, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(PathfindingCommandIds.Sector, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0, \"x\": 1, \"z\": 1}"));
        runs.TryAdd(PathfindingCommandIds.Reach, (Characterization.Selection.InRoom, (_, _) => "{\"kind\": \"basic\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 1, \"x\": 5, \"z\": 5}}"));
        runs.TryAdd(BlueprintCommandIds.Build, (Characterization.Selection.InRoom, (_, _) => "{\"blueprint\": \"plan\\nz\\\\x 0 1 2\\n2 # # #\\n1 # . #\\n0 # # #\", \"x\": 60, \"z\": 60}"));
        runs.TryAdd(PlaceablesCommandIds.List, (Characterization.Selection.InRoom, (_, _) => "{\"category\": \"enemy\"}"));
        runs.TryAdd(PlaceablesCommandIds.Describe, (Characterization.Selection.InRoom, (_, _) => "{\"wish\": \"fire\"}"));
        runs.TryAdd(LightingAssistantCommandIds.Levels, (Characterization.Selection.InRoom, (_, _) => "{\"room\": 0}"));
        runs.TryAdd(LightingAssistantCommandIds.Check, (Characterization.Selection.InRoom, (_, _) => "{\"all\": true}"));
        runs.TryAdd(SectorCommandIds.Get, (Characterization.Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}"));
        runs.TryAdd(SectorCommandIds.Randomize, (Characterization.Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}, \"surface\": \"floor\", \"direction\": \"up\", \"seed\": 12345}"));
        runs.TryAdd(SectorCommandIds.AddPortal, (CommandCases.Find("AddPortal").Selection, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}}"));
        runs.TryAdd(SectorCommandIds.JoinHalves, (Characterization.Selection.InSectors, static (workspace, _) => DetachFloorHalvesToJoin(workspace)));
        runs.TryAdd(LevelFileCommandIds.New, (Characterization.Selection.InRoom, (_, _) => "{\"discardUnsavedChanges\": true}"));
        runs.TryAdd(LevelFileCommandIds.Open, (Characterization.Selection.InRoom, (_, _) => "{\"path\": " + JsonSerializer.Serialize(WriteLevelFile()) + ", \"discardUnsavedChanges\": true}"));
        runs.TryAdd(LevelFileCommandIds.Import, (Characterization.Selection.InRoom, (_, _) => "{\"path\": " + JsonSerializer.Serialize(WriteOldLevelFile()) + ", \"discardUnsavedChanges\": true}"));
        runs.TryAdd(LevelFileCommandIds.Save, (Characterization.Selection.InRoom, (_, _) => "{\"path\": " + JsonSerializer.Serialize(NewLevelFilePath()) + "}"));
        runs.TryAdd(LevelBuildCommandIds.Compile, (Characterization.Selection.InRoom, static (workspace, _) => NoCompile(workspace)));
        runs.TryAdd(LevelBuildCommandIds.Play, (Characterization.Selection.InRoom, static (workspace, _) => NoPlay(workspace)));
        runs.TryAdd(LevelBuildCommandIds.CompileLog, (Characterization.Selection.InRoom, (_, _) => "{\"kinds\": [\"warning\", \"error\"]}"));
        runs.TryAdd(LevelBuildCommandIds.Check, (Characterization.Selection.InRoom, (_, _) => "{}"));
        runs.TryAdd(NavigationCommandIds.Selection, (Characterization.Selection.InSectors, (_, _) => null));
        runs.TryAdd(PlayabilityCommandIds.Check, (Characterization.Selection.InRoom, (_, _) => "{\"kinds\": [\"room\", \"door\"]}"));

        return runs;
    }

    // The compile of the fixture is pointed at a folder that does not exist, so it does not start and writes no game files; it still runs through the agent path and answers.
    private static string NoCompile(Workspace workspace)
    {
        workspace.Level.Settings.GameLevelFilePath = Path.Combine(s_files, "no-such-folder", "fixture.ten");

        return "{}";
    }

    // The play of the fixture has Lara and a game executable, but its compile is pointed at a folder that does not exist, so no game starts; it still runs through the agent path and answers.
    private static string NoPlay(Workspace workspace)
    {
        LevelSettings settings = workspace.Level.Settings;

        InMemoryWad.AddLara(settings);

        if (!LaraStart.PlacedLaras(workspace.Level).Any())
            FixtureLevel.PlaceLara(workspace.Level);

        Directory.CreateDirectory(s_files);

        string executable = Path.Combine(s_files, "tomb.exe");

        File.WriteAllText(executable, string.Empty);
        settings.GameExecutableFilePath = executable;
        settings.GameLevelFilePath = Path.Combine(s_files, "no-such-folder", "fixture.ten");

        return "{}";
    }

    // The fixture has no detached halves, so the run of the join detaches the floor halves of its area first, in the level data alone, which leaves the selection of the user as it is.
    private static string DetachFloorHalvesToJoin(Workspace workspace)
    {
        Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot];

        for (int x = 2; x <= 5; x++)
        {
            for (int z = 2; z <= 4; z++)
                DiagonalHalves.Detach(hall.Sectors[x, z], SectorVerticalPart.QA, null);
        }

        return "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}, \"surface\": \"floor\"}";
    }

    // A path in the folder of the files of the runs where no file is yet.
    private static string NewLevelFilePath()
    {
        Directory.CreateDirectory(s_files);

        return Path.Combine(s_files, Guid.NewGuid().ToString("N") + ".prj2");
    }

    private static string WriteOldLevelFile()
    {
        string path = Path.ChangeExtension(NewLevelFilePath(), ".prj");

        OldLevelFile.Write(path);

        return path;
    }

    // A level file of one room for the runs of level.open.
    private static string WriteLevelFile()
    {
        string path = NewLevelFilePath();

        Prj2Writer.SaveToPrj2(path, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        return path;
    }
}
