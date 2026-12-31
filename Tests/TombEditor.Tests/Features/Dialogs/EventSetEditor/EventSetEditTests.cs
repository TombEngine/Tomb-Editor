using CommunityToolkit.Mvvm.Messaging;
using System.Windows.Media;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.LevelProblems;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The window of the event sets writes into the level while it is open, so each edit in it is a change of the level at once: it stops a check of the level, and what a check found is older. Looking around is none.</summary>
[TestClass]
[DoNotParallelize]
public sealed class EventSetEditTests
{
    private static readonly Dictionary<string, Action<EventSetEditorWindowViewModel>> s_edits = new()
    {
        ["new set"] = static window => window.NewSetCommand.Execute(null),
        ["clone"] = static window => window.CloneSetCommand.Execute(null),
        ["rename"] = static window => window.Name = "Renamed",
        ["delete"] = static window => window.DeleteSetCommand.Execute(null),
        ["move into a folder"] = static window => window.MoveNode(window.TreeRoots[^1], window.TreeRoots.First(static node => node.IsFolder)),
        ["activator"] = static window => window.ActivatorNpc = !window.ActivatorNpc,
        ["event off"] = static window => window.CurrentEventEnabled = false,
        ["script mode"] = static window => window.IsLevelScriptMode = true,
        ["function"] = static window => window.LevelScript.ShownFunctions.SelectedItem = "Start",
        ["function argument"] = static window => window.LevelScript.Argument = "1",
        ["call count"] = static window => window.LevelScript.CallCounter = 2,
        ["call count of the nodes"] = static window => window.NodeEditor!.CallCounter = 2,
        ["add a node"] = static window => window.NodeEditor!.AddNodeOfKind(false, true, false),
        ["delete the nodes"] = static window => window.NodeEditor!.ClearAllNodes(),
        ["unlink a node"] = static window => window.NodeEditor!.BeginLinkDrag(window.NodeEditor.Nodes[0].Node, NodeConnection.Next),
        ["name of a node"] = static window => window.NodeEditor!.Nodes[0].Title = "Other",
        ["color of a node"] = static window => window.NodeEditor!.Nodes[0].SetColor(Colors.Red),
        ["lock of a node"] = static window => window.NodeEditor!.Nodes[0].IsLocked = true,
        ["place of a node"] = static window => window.NodeEditor!.Nodes[0].CanvasLeft += 64.0,
        ["argument of a node"] = static window => window.NodeEditor!.Nodes[0].Arguments[0].NumValue = 7.0
    };

    public static IEnumerable<object[]> Edits => s_edits.Keys.Select(static name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Edits))]
    public void AnEditStopsTheCheckAndMakesTheListOlder_AndTheWindowGoesOn(string edit)
        => Run((workspace, window, checks, problems) =>
        {
            Task<LevelCheckEnd> run = problems.CheckAsync();
            checks.Last.Find("Found.");
            Assert.AreEqual(LevelCheckEnd.Done, LevelCheckRuns.Await(run));
            run = problems.CheckAsync();
            Assert.IsFalse(workspace.Document.HasUnsavedChanges);

            var log = new MessageLog(workspace);
            s_edits[edit](window);

            Assert.IsTrue(checks.Last.Token.IsCancellationRequested);
            Assert.AreEqual(LevelCheckEnd.Changed, LevelCheckRuns.Await(run));
            Assert.IsTrue(problems.IsOutdated);
            Assert.IsTrue(workspace.Document.HasUnsavedChanges);
            Assert.IsFalse(workspace.Undo.UndoPossible, "The step comes with OK.");
            Assert.AreEqual(0, log.OfType<EventSetsChangedMessage>().Count(), "It would build the lists of the window again.");
        });

    [TestMethod]
    [DynamicData(nameof(Edits))]
    public void OkMakesOneExactUndoStep_AndCancelLeavesTheLevelSaved(string edit)
    {
        foreach (bool accept in new[] { true, false })
        {
            Run((workspace, window, _, _) =>
            {
                string before = EventSetFingerprint.Of(workspace.Level);
                s_edits[edit](window);
                string after = EventSetFingerprint.Of(workspace.Level);
                Assert.AreNotEqual(before, after);

                Close(window, accept);

                Assert.AreEqual(accept ? after : before, EventSetFingerprint.Of(workspace.Level));
                Assert.AreEqual(accept, workspace.Document.HasUnsavedChanges);
                Assert.AreEqual(accept, workspace.Undo.UndoPossible);

                if (!accept)
                    return;

                workspace.Undo.Undo();
                Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
                Assert.IsFalse(workspace.Undo.UndoPossible);

                workspace.Undo.Redo();
                Assert.AreEqual(after, EventSetFingerprint.Of(workspace.Level));
            });
        }
    }

    [TestMethod]
    public void AfterANodeEdit_TheSameSetAndNodesAreShown()
        => Run(static (workspace, window, _, _) =>
        {
            (EventSet set, NodeEditorViewModel nodes, NodeViewModel node) = (window.SelectedSet!, window.NodeEditor!, window.NodeEditor!.Nodes[0]);
            SetTreeNode[] rows = [.. window.TreeRoots];
            nodes.SelectSingle(node);

            node.Title = "Other";
            node.CanvasLeft += 64.0;

            Assert.AreSame(set, window.SelectedSet);
            Assert.AreSame(nodes, window.NodeEditor);
            Assert.AreSame(node, nodes.SelectedNode);
            CollectionAssert.AreEqual(rows, window.TreeRoots);
        });

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LookingAround_AndEditsThatTookEachOtherBack_LeaveTheLevelSaved(bool isEdited)
        => Run((workspace, window, checks, problems) =>
        {
            Task<LevelCheckEnd> run = problems.CheckAsync();
            EventSet first = window.SelectedSet!;

            window.SelectedNode = window.TreeRoots.First(static node => node.IsFolder);
            window.SelectedSet = first;
            window.Name = first.Name;
            window.SelectedEventType = EventType.OnVolumeLeave;
            window.SelectedEventType = EventType.OnVolumeEnter;
            window.NodeEditor!.SelectAll();
            window.NodeEditor.BeginLinkDrag(window.NodeEditor.Nodes[1].Node, NodeConnection.Next);
            window.NodeEditor.SavedViewPosition = new(3.0f, 4.0f);

            if (isEdited)
            {
                window.Name = "Renamed";
                window.Name = "First";
            }

            Assert.AreEqual(isEdited, workspace.Document.HasUnsavedChanges);
            Close(window, accept: true);

            Assert.IsFalse(workspace.Document.HasUnsavedChanges);
            Assert.IsFalse(workspace.Undo.UndoPossible);
            Assert.AreEqual(isEdited, checks.Last.Token.IsCancellationRequested);

            if (isEdited)
                return;

            checks.Last.Find("Found.");
            Assert.AreEqual(LevelCheckEnd.Done, LevelCheckRuns.Await(run));
            Assert.IsFalse(problems.IsOutdated);
        });

    private static void Close(EventSetEditorWindowViewModel window, bool accept)
    {
        (accept ? window.OkCommand : window.CancelCommand).Execute(null);
        window.OnWindowClosed();
    }

    // A saved level with two sets, the second one in a folder. The first one is shown and has two linked nodes.
    private static void Run(Action<Workspace, EventSetEditorWindowViewModel, HeldChecks, LevelProblemList> body)
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = new VolumeEventSet { Name = "First" };
        var second = new TriggerNodeAction { Name = "Second" };
        NodeFunction function = ScriptingUtils.NodeFunctions.First(static function => !function.Conditional && function.Arguments is [{ Type: ArgumentType.Numerical }]);
        var node = new TriggerNodeAction { Name = "Node", Function = function.Signature, Next = second };

        // Showing a node gives an argument without a value its default one.
        node.Arguments.Add(new TriggerNodeArgument { Name = function.Arguments[0].Name, Value = "0" });
        second.Previous = node;
        first.Events[EventType.OnVolumeEnter].Nodes.Add(node);
        workspace.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "In a folder", Folder = "Folder" });
        workspace.Level.Settings.VolumeEventSets.Add(first);
        workspace.Document.MarkSaved();

        var checks = new HeldChecks("one");
        using var problems = new LevelProblemList(workspace.Get<LevelSession>(), workspace.Document, [checks], workspace.Get<IMessenger>());
        var window = workspace.MakeTool<EventSetEditorWindowViewModel>(false);
        window.SelectedSet = first;

        body(workspace, window, checks, problems);
    }
}
