using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The list of the commands of Tomb Editor that an agent can reach (<see cref="TombEditorAgentRules"/>): pinned by a golden with the kinds and the shapes of the arguments and answers,
/// every id a core of the real host, every Action run with strict dialogs, and no Interactive command, undo or selection command on it. The list is data; no bridge consumes it yet.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentRulesTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Composition", "Goldens");

    // The cores that stay off the list on purpose, each with the reason (see the remarks of TombEditorAgentRules).
    private static readonly Dictionary<string, string> s_withheld = new(StringComparer.Ordinal)
    {
        [TombEditorUndoContributor.UndoId] = "an agent would take back the work of the user",
        [TombEditorUndoContributor.RedoId] = "an agent that redid would change what the user can redo",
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
        [RoomCommandIds.Transform] = "the transformed rooms are replaced by new rooms, so a selected one is replaced in the selection (the camera stays)",
        [ObjectsCommandIds.Delete] = "the selected object is deleted, so it leaves the selection",
        [ObjectsCommandIds.SplitSectorObject] = "the selected object is replaced by its piece, which takes its place in the selection"
    };

    // The cores that have a room of the island or of the annex in their arguments, so the unrelated selection of the test sits on the other one of the two.
    private static readonly HashSet<string> s_touchesIsland = new(StringComparer.Ordinal) { RoomCommandIds.Delete, RoomCommandIds.Move, RoomCommandIds.Crop };

    [TestMethod]
    public void TheListOfTheCommandsOfAnAgentIsPinned_WithTheKindsAndTheShapesOfTheirArgumentsAndAnswers()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            var text = new StringBuilder();

            foreach (string id in TombEditorAgentRules.CommandIds)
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
    public void TheBridgeNameIsTombEditor_AndTheRuleHoldsTheListAndNothingElse()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            AgentAllowRule rule = TombEditorAgentRules.Create();

            Assert.AreEqual("tombeditor", TombEditorAgentRules.BridgeName);
            Assert.AreEqual(TombEditorAgentRules.CommandIds.Count, TombEditorAgentRules.CommandIds.Distinct(StringComparer.Ordinal).Count(), "No id is on the list twice.");
            Assert.AreEqual(TombEditorAgentRules.CommandIds.Count, rule.CommandIds.Count);

            foreach (CommandDescriptor descriptor in rig.Host.Catalog.Descriptors)
                Assert.AreEqual(TombEditorAgentRules.CommandIds.Contains(descriptor.Id), rule.Allows(descriptor), descriptor.Id);
        });
    }

    [TestMethod]
    public void EveryIdOnTheListIsRegisteredInTheRealHost_AsAnActionOrAQuery()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            foreach (string id in TombEditorAgentRules.CommandIds)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id + " is registered once.");
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.IsTrue(descriptor.Kind is CommandKind.Action or CommandKind.Query, id + " is an Action or a Query, not " + descriptor.Kind + ".");
            }
        });
    }

    [TestMethod]
    public void NoInteractiveCommandAndNoWithheldCoreIsOnTheList()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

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
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            string[] claimed = [.. rig.Services.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds)];
            string[] cores = [.. rig.Host.Catalog.Descriptors
                .Where(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query)
                .Select(static descriptor => descriptor.Id)
                .Where(id => !claimed.Contains(id))];

            foreach (string id in cores)
                Assert.IsTrue(TombEditorAgentRules.CommandIds.Contains(id) || s_withheld.ContainsKey(id), id + " is neither on the list nor withheld on purpose.");
        });
    }

    [TestMethod]
    public void EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing()
    {
        Dictionary<string, (Selection Selection, Func<Editor, FixtureHandles, string?> Arguments)> runs = Runs();

        foreach (string id in TombEditorAgentRules.CommandIds)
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
        Dictionary<string, (Selection Selection, Func<Editor, FixtureHandles, string?> Arguments)> runs = Runs();
        string[] actions = [.. TombEditorAgentRules.CommandIds.Where(id => id is not (RoomCommandIds.List or SectorCommandIds.Get or ObjectsCommandIds.List))];

        Assert.AreEqual(TombEditorAgentRules.CommandIds.Count - 3, actions.Length, "The three queries are the commands that are not Actions.");

        foreach (string id in actions)
        {
            // 1. The selection of the user is on a room and an object that the core does not touch, with a tool action started: nothing changes.
            Selection unrelated = new("unrelated", EditorMode.Geometry, [s_touchesIsland.Contains(id) ? FixtureLevel.AnnexSlot : FixtureLevel.IslandSlot], new RectangleInt2(1, 1, 2, 2), s_touchesIsland.Contains(id) ? "AnnexStatic" : "IslandStatic");
            (SelectionState before, SelectionState after, CommandRunResult result, int cameraResets) = RunOnSelection(id, unrelated, runs[id].Arguments, startAction: true);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
            Assert.AreEqual(before, after, id + " changed the selection or the tool action of the user, which is not on the list of the fix-ups.");
            Assert.AreEqual(0, cameraResets, id + " reset the camera of the user.");

            // 2. The selection of the user is on the thing that the core changes: only the named fix-ups may move it.
            (before, after, result, cameraResets) = RunOnSelection(id, Affected(id, runs[id].Selection), runs[id].Arguments, startAction: false);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

            if (!s_selectionFixUps.ContainsKey(id))
            {
                Assert.AreEqual(before, after, id + " changed the selection of the user, which is not on the list of the fix-ups.");
                Assert.AreEqual(0, cameraResets, id + " reset the camera of the user.");
            }

            // A fix-up may move the selection, but no run of an agent moves the view of the user. The transform swaps a selected room for its new room and nothing else.
            if (id == RoomCommandIds.Transform)
            {
                Assert.AreNotEqual(before, after, id + " replaced the rooms, so a selected one is swapped for its new room.");
                Assert.AreEqual(0, cameraResets, id + " reset the camera of the user.");
            }
        }

        foreach (string id in s_selectionFixUps.Keys)
            Assert.IsTrue(actions.Contains(id), id + " is a fix-up of the list, so it is on the list.");
    }

    // The selection of the user on the thing that a core changes: the rooms that its arguments name, the object that it works on, or the sectors of its area.
    private static Selection Affected(string id, Selection fromTable)
    {
        var area = new RectangleInt2(1, 1, 2, 2);

        return id switch
        {
            RoomCommandIds.Delete or RoomCommandIds.Move or RoomCommandIds.Crop => new("affected", EditorMode.Geometry, [FixtureLevel.IslandSlot], area, "IslandStatic"),
            RoomCommandIds.Merge => new("affected", EditorMode.Geometry, [FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot], area, null),
            RoomCommandIds.Transform => new("affected", EditorMode.Map2D, [FixtureLevel.HallSlot, FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot, FixtureLevel.FlippedSlot], null, null),
            ObjectsCommandIds.SplitSectorObject => Selection.ObjectAndSectors("SwitchTrigger", new RectangleInt2(6, 2, 6, 2)),
            ObjectsCommandIds.AssignScriptId => Selection.Object("Sink"),
            ObjectsCommandIds.ColorStaticMeshes => Selection.Object("Statue"),
            _ when id.StartsWith("objects.", StringComparison.Ordinal) => Selection.Object("Door"),
            _ => fromTable
        };
    }

    // The state of the editor that an agent must leave alone: the references that the user's next command acts on.
    private sealed record SelectionState(Room? Room, string Rooms, string Sectors, ObjectInstance? Object, object? Action)
    {
        public static SelectionState Of(Editor editor)
            => new(
                editor.SelectedRoom,
                string.Join(",", editor.SelectedRooms.Select(static room => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(room))),
                editor.SelectedSectors.Valid ? editor.SelectedSectors.Area.ToString() : "none",
                editor.SelectedObject,
                editor.Action);
    }

    private static (SelectionState Before, SelectionState After, CommandRunResult Result, int CameraResets) RunOnSelection(string id, Selection selection, Func<Editor, FixtureHandles, string?> arguments, bool startAction)
    {
        using var strict = new DialogServiceScope(strict: true);

        SelectionState? before = null;
        SelectionState? after = null;
        CommandRunResult? result = null;
        int cameraResets = 0;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, selection, Action: (editor, handles) =>
        {
            if (startAction)
                editor.Action = new EditorActionPlace(false, static (_, _) => new SinkInstance());

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.ResetCameraEvent)
                    cameraResets++;
            };

            before = SelectionState.Of(editor);
            result = HostRuns.Run(editor, id, arguments(editor, handles), null, strict.Messages, asAgent: true);
            after = SelectionState.Of(editor);
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, id + ": " + failure);

        return (before!, after!, result!, cameraResets);
    }

    // One run of each core of the list that completes on the fixture, from the tables that the groups run their cores by.
    private static Dictionary<string, (Selection Selection, Func<Editor, FixtureHandles, string?> Arguments)> Runs()
    {
        var runs = new Dictionary<string, (Selection, Func<Editor, FixtureHandles, string?>)>(StringComparer.Ordinal);

        foreach (object[] row in RoomGroupTests.Cores)
        {
            string json = (string)row[1];
            Selection selection = (string)row[2] == "previous" ? CommandCases.Find("SelectPreviousRoom").Selection : Selection.InRoom;

            runs.TryAdd((string)row[0], (selection, (_, _) => json.Length == 0 ? null : json));
        }

        foreach (object[] row in SectorGroupTests.Cores)
        {
            string json = (string)row[1];

            runs.TryAdd((string)row[0], (Selection.InSectors, (_, _) => json));
        }

        foreach ((string id, CommandRunOutcome outcome, Func<Editor, FixtureHandles, string?> arguments) in ObjectsCommandTests.StrictCases())
        {
            if (outcome == CommandRunOutcome.Completed)
                runs.TryAdd(id, (Selection.InSectors, arguments));
        }

        runs.TryAdd(RoomCommandIds.List, (Selection.InRoom, (_, _) => null));
        runs.TryAdd(SectorCommandIds.Get, (Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}"));
        runs.TryAdd(SectorCommandIds.Randomize, (Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}, \"surface\": \"floor\", \"direction\": \"up\", \"seed\": 12345}"));
        runs.TryAdd(SectorCommandIds.AddPortal, (CommandCases.Find("AddPortal").Selection, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}}"));

        return runs;
    }
}
