using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombEditor.Undo;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class EventSetUndoTests
{
    [TestMethod]
    public void DeletingAGlobalEventSetUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var sets = workspace.Level.Settings.GlobalEventSets;
        var first = AddGlobalSet(workspace, "First");
        var second = AddGlobalSet(workspace, "Second");
        var third = AddGlobalSet(workspace, "Third");

        string before = EventSetFingerprint.Of(workspace.Level);

        workspace.Get<EventSetDeletion>().Delete(second);

        string after = EventSetFingerprint.Of(workspace.Level);

        CollectionAssert.AreEqual(new[] { first, third }, sets, ReferenceComparer.Instance);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        CollectionAssert.AreEqual(new[] { first, third }, sets, ReferenceComparer.Instance);
        Assert.AreEqual(after, EventSetFingerprint.Of(workspace.Level));
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void DeletingAVolumeEventSetRestoresTheVolumeReferences()
    {
        using var workspace = Workspace.Create();
        var sets = workspace.Level.Settings.VolumeEventSets;
        var first = AddVolumeSet(workspace, "First");
        var second = AddVolumeSet(workspace, "Second");

        workspace.Level.Settings.CollapsedVolumeEventSetFolders.Add("Folder");

        var usesFirst = AddVolume(workspace, first);
        var usesSecond = AddVolume(workspace, second);
        var alsoUsesSecond = AddVolume(workspace, second);

        string before = EventSetFingerprint.Of(workspace.Level);

        workspace.Get<EventSetDeletion>().Delete(second);

        string after = EventSetFingerprint.Of(workspace.Level);

        Assert.IsNull(usesSecond.EventSet);
        Assert.IsNull(alsoUsesSecond.EventSet);
        Assert.AreSame(first, usesFirst.EventSet);

        workspace.Undo.Undo();

        CollectionAssert.AreEqual(new[] { first, second }, sets, ReferenceComparer.Instance);
        Assert.AreSame(first, usesFirst.EventSet);
        Assert.AreSame(second, usesSecond.EventSet);
        Assert.AreSame(second, alsoUsesSecond.EventSet);
        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));

        workspace.Undo.Redo();

        Assert.IsNull(usesSecond.EventSet);
        Assert.IsNull(alsoUsesSecond.EventSet);
        Assert.AreEqual(after, EventSetFingerprint.Of(workspace.Level));
    }

    [TestMethod]
    public void UndoAndRedoRaiseTheEventSetAndVolumeEvents()
    {
        using var workspace = Workspace.Create();
        var set = AddVolumeSet(workspace, "Only");
        var volume = AddVolume(workspace, set);

        workspace.Get<EventSetDeletion>().Delete(set);

        var events = new MessageLog(workspace);
        workspace.Undo.Undo();

        Assert.AreEqual(1, events.OfType<EventSetsChangedMessage>().Count());
        Assert.AreEqual(1, events.OfType<ObjectChangedMessage>().Count(changed => changed.Object == volume));

        events.Clear();
        workspace.Undo.Redo();

        Assert.AreEqual(1, events.OfType<EventSetsChangedMessage>().Count());
        Assert.AreEqual(1, events.OfType<ObjectChangedMessage>().Count(changed => changed.Object == volume));
    }

    [TestMethod]
    public void DeletingAnUnknownEventSetPushesNothing()
    {
        using var workspace = Workspace.Create();

        AddGlobalSet(workspace, "Known");

        workspace.Get<EventSetDeletion>().Delete(new GlobalEventSet { Name = "Stranger" });

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void EditorSessionUndoesAndRedoesEverythingAsOneStep()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var sets = workspace.Level.Settings.VolumeEventSets;
        var first = AddVolumeSet(workspace, "First");
        var second = AddVolumeSet(workspace, "Second");
        var third = AddVolumeSet(workspace, "Third");

        first.Events[EventType.OnVolumeEnter].Nodes.Add(CreateNode("Original", "Argument"));
        first.Folder = "Folder";
        workspace.Level.Settings.CollapsedVolumeEventSetFolders.Add("Folder");

        var volume = AddVolume(workspace, second);
        var selected = AddVolume(workspace, first);

        // Opening the editor on a volume expands the folder of its set, which the undo step restores as well.
        string before = EventSetFingerprint.Of(workspace.Level);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false, selected);

        // Rename, change the nodes and the activators of an existing set.
        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        first.Events[EventType.OnVolumeEnter].Nodes.Clear();
        first.Events[EventType.OnVolumeEnter].Nodes.Add(CreateNode("Changed", "Other"));
        first.Events[EventType.OnVolumeInside].Function = "OnInside";
        ((VolumeEventSet)first).Activators = VolumeActivators.NPCs;

        // Add a new set and a clone, and delete one that a volume uses.
        viewModel.NewSetCommand.Execute(null);

        var added = viewModel.SelectedSet;

        viewModel.SelectedSet = first;
        viewModel.CloneSetCommand.Execute(null);
        viewModel.SelectedSet = second;
        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.Set == second);
        viewModel.DeleteSetCommand.Execute(null);
        workspace.Level.Settings.CollapsedVolumeEventSetFolders.Add("Another");

        Assert.IsNull(volume.EventSet);

        // Closing with OK sorts the sets by their folders, so the state to redo is the one after it.
        Close(viewModel, accept: true);

        string after = EventSetFingerprint.Of(workspace.Level);

        Assert.AreNotEqual(before, after);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
        Assert.AreSame(second, volume.EventSet);
        Assert.AreEqual("First", first.Name);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(after, EventSetFingerprint.Of(workspace.Level));
        Assert.IsNull(volume.EventSet);
        Assert.AreSame(first, sets.Single(set => set.Name == "Renamed"));
        Assert.IsNotNull(added);
        Assert.IsTrue(sets.Contains(added));

        // The state of the redo can be undone again.
        workspace.Undo.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
    }

    [TestMethod]
    public void GlobalEditorSessionUndoesAndRedoes()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var sets = workspace.Level.Settings.GlobalEventSets;
        var first = AddGlobalSet(workspace, "First");
        var second = AddGlobalSet(workspace, "Second");
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        string before = EventSetFingerprint.Of(workspace.Level);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        viewModel.NewSetCommand.Execute(null);
        viewModel.SelectedSet = second;
        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.Set == second);
        viewModel.DeleteSetCommand.Execute(null);

        Close(viewModel, accept: true);

        string after = EventSetFingerprint.Of(workspace.Level);

        workspace.Undo.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        CollectionAssert.AreEqual(new[] { first, second }, sets, ReferenceComparer.Instance);

        workspace.Undo.Redo();

        Assert.AreEqual(after, EventSetFingerprint.Of(workspace.Level));
    }

    [TestMethod]
    public void CancelRestoresTheStateAndPushesNothing()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");
        var second = AddVolumeSet(workspace, "Second");
        var volume = AddVolume(workspace, second);
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        string before = EventSetFingerprint.Of(workspace.Level);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        viewModel.NewSetCommand.Execute(null);
        viewModel.SelectedSet = second;
        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.Set == second);
        viewModel.DeleteSetCommand.Execute(null);

        Assert.IsNull(volume.EventSet);

        Close(viewModel, accept: false);

        Assert.IsTrue(viewModel.Cancelled);
        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        Assert.IsNotNull(volume.EventSet);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AFolderRowLeavesTheSetOfTheVolumeAlone_AndUnassignTakesIt()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var inFolder = AddVolumeSet(workspace, "In folder");
        var used = AddVolumeSet(workspace, "Used");
        var volume = AddVolume(workspace, used);

        inFolder.Folder = "Folder";

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false, volume);

        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.IsFolder);

        Assert.IsNull(viewModel.SelectedSet);
        Assert.AreSame(used, volume.EventSet);

        viewModel.SelectedSet = used;
        Assert.IsTrue(viewModel.UnassignSetCommand.CanExecute(null));
        viewModel.UnassignSetCommand.Execute(null);

        Assert.IsNull(viewModel.SelectedSet);
        Assert.IsNull(volume.EventSet);

        viewModel.SelectedSet = inFolder;

        Assert.AreSame(inFolder, volume.EventSet);
        Close(viewModel, accept: true);
    }

    [TestMethod]
    public void AVolumeThatIsSelectedLaterShowsItsOptions_AndKeepsItsOwnSet()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var set = AddVolumeSet(workspace, "Only");
        var withSet = AddVolume(workspace, set);
        var withoutSet = AddVolume(workspace, null);
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);
        List<string?> changed = [];
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.IsTrue(viewModel.ShowActivators);
        Assert.IsFalse(viewModel.ShowVolumeOptions);

        workspace.Selection.SelectObject(withSet);

        Assert.IsTrue(viewModel.ShowVolumeOptions);
        CollectionAssert.Contains(changed, nameof(viewModel.ShowVolumeOptions));
        Assert.AreSame(set, viewModel.SelectedSet);

        workspace.Selection.SelectObject(withoutSet);

        Assert.IsNull(viewModel.SelectedSet);
        Assert.IsNull(withoutSet.EventSet);

        viewModel.SelectedSet = set;

        Assert.AreSame(set, withoutSet.EventSet);
        Close(viewModel, accept: true);
    }

    [TestMethod]
    public void CancelGivesEveryVolumeItsSetAndItsOptionsBack_AlsoOneThatWasSelectedLater()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var set = AddVolumeSet(workspace, "Only");
        var untouched = AddVolume(workspace, set);
        var edited = AddVolume(workspace, null);

        untouched.DetectInAdjacentRooms = true;

        string before = EventSetFingerprint.Of(workspace.Level);
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        workspace.Selection.SelectObject(edited);
        viewModel.SelectedSet = set;
        viewModel.EnableVolume = false;
        workspace.Selection.SelectObject(untouched);
        Close(viewModel, accept: false);

        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        Assert.IsTrue(untouched.Enabled);
        Assert.IsTrue(untouched.DetectInAdjacentRooms);
        Assert.AreSame(set, untouched.EventSet);
        Assert.IsTrue(edited.Enabled);
        Assert.IsNull(edited.EventSet);
    }

    [TestMethod]
    public void CancelOfTheGlobalEventSetsLeavesTheVolumesAlone()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        AddGlobalSet(workspace, "Global");
        var volume = AddVolume(workspace, null);
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        // The volume event sets are open beside it.
        var set = AddVolumeSet(workspace, "Added meanwhile");
        volume.EventSet = set;
        Close(viewModel, accept: false);

        Assert.AreSame(set, volume.EventSet);
        CollectionAssert.Contains(workspace.Level.Settings.VolumeEventSets, set);
    }

    [TestMethod]
    public void RemovingTheSelectedRowOfTheTreeViewLeavesTheSetOfTheVolumeAlone() => StaUiThread.Run(() =>
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        AddVolumeSet(workspace, "First row");
        var used = AddVolumeSet(workspace, "Used");
        var inFolder = AddVolumeSet(workspace, "In folder");
        var volume = AddVolume(workspace, used);

        inFolder.Folder = "Folder";

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false, volume);
        var tree = CreateTreeView(viewModel);

        workspace.Level.Settings.VolumeEventSets.Remove(inFolder);
        SelectRow(tree, viewModel.TreeRoots.First(node => node.IsFolder));
        viewModel.TreeRoots.First(node => node.IsFolder).Children.Clear();

        // An empty folder is deleted without a question.
        viewModel.DeleteSetCommand.Execute(null);

        Assert.AreSame(used, volume.EventSet);
        Assert.AreSame(used, viewModel.SelectedSet);
        Assert.AreSame(used, ((SetTreeNode)tree.SelectedItem).Set);

        var folder = SetTreeNode.Folder("Target");
        viewModel.TreeRoots.Add(folder);
        tree.UpdateLayout();

        viewModel.MoveNode(viewModel.TreeRoots.First(node => node.Set == used), folder);

        Assert.AreSame(used, volume.EventSet);
        Assert.AreSame(used, viewModel.SelectedSet);
        Assert.AreEqual("Target", used.Folder);

        Close(viewModel, accept: true);
    });

    // The tree view of the window: its first row takes the selection when the selected row goes.
    private static TreeView CreateTreeView(EventSetEditorWindowViewModel viewModel)
    {
        var rowStyle = new Style(typeof(TreeViewItem));
        rowStyle.Setters.Add(new Setter(Control.TemplateProperty, CreateItemsTemplate(typeof(TreeViewItem))));
        rowStyle.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, new Binding(nameof(SetTreeNode.IsExpanded)) { Mode = BindingMode.TwoWay }));
        rowStyle.Setters.Add(new Setter(TreeViewItem.IsSelectedProperty, new Binding(nameof(SetTreeNode.IsSelected)) { Mode = BindingMode.TwoWay }));

        var tree = new TreeView
        {
            Template = CreateItemsTemplate(typeof(TreeView)),
            ItemsSource = viewModel.TreeRoots,
            ItemContainerStyle = rowStyle,
            ItemTemplate = new HierarchicalDataTemplate { ItemsSource = new Binding(nameof(SetTreeNode.Children)) }
        };

        tree.SelectedItemChanged += (_, e) => viewModel.SelectedNode = e.NewValue as SetTreeNode;
        tree.Measure(new Size(300, 300));
        tree.Arrange(new Rect(0, 0, 300, 300));
        tree.UpdateLayout();

        return tree;
    }

    // The test process has no theme, so the controls get a template that only makes the rows.
    private static ControlTemplate CreateItemsTemplate(Type control)
        => new(control) { VisualTree = new FrameworkElementFactory(typeof(ItemsPresenter)) };

    private static void SelectRow(TreeView tree, SetTreeNode node)
    {
        ((TreeViewItem)tree.ItemContainerGenerator.ContainerFromItem(node)).IsSelected = true;
        tree.UpdateLayout();
    }

    [TestMethod]
    public void ASessionWithoutChangesPushesNothing()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");

        AddVolumeSet(workspace, "Second");
        AddVolume(workspace, first);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        // Looking around and renaming a set to its own name changes nothing.
        viewModel.SelectedSet = first;
        viewModel.Name = "First";

        Close(viewModel, accept: true);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACancelOfAllChangesLeavesASavedLevelSaved(bool isEdited)
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");

        AddVolume(workspace, first);
        workspace.Document.MarkSaved();

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeInside;

        if (isEdited)
        {
            viewModel.Name = "Renamed";
            viewModel.NewSetCommand.Execute(null);
            viewModel.DeleteSetCommand.Execute(null);
            viewModel.NewSetCommand.Execute(null);
        }

        Close(viewModel, accept: false);

        Assert.AreEqual("First", first.Name);
        CollectionAssert.AreEqual(new[] { first }, workspace.Level.Settings.VolumeEventSets);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    [DataRow("changed before")]
    [DataRow("changed meanwhile")]
    [DataRow("saved meanwhile")]
    public void ACancelLeavesTheMarkOfOtherChanges(string what)
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();

        AddVolumeSet(workspace, "First");
        workspace.Document.MarkSaved();

        if (what == "changed before")
            workspace.Document.MarkChanged();

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        viewModel.NewSetCommand.Execute(null);

        if (what == "changed meanwhile")
            workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");
        else if (what == "saved meanwhile")
            workspace.Document.MarkSaved();

        Close(viewModel, accept: false);

        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void OlderEntriesThatHoldAVolumeStayValid()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var set = AddVolumeSet(workspace, "Only");
        var volume = AddVolume(workspace, set);
        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        // An older step holds the volume itself.
        var oldPosition = volume.Position;

        workspace.Undo.PushObjectTransformed(volume);
        volume.Position += new Vector3(512.0f, 0.0f, 0.0f);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = set;
        viewModel.Name = "Renamed";
        viewModel.DeleteSetCommand.Execute(null);
        Close(viewModel, accept: true);

        // A delete through the action is a third step.
        var other = AddVolumeSet(workspace, "Other");

        volume.EventSet = other;
        workspace.Get<EventSetDeletion>().Delete(other);

        workspace.Undo.Undo();
        workspace.Undo.Undo();

        Assert.AreSame(set, volume.EventSet);
        Assert.AreEqual("Only", set.Name);

        workspace.Undo.Undo();

        Assert.AreEqual(oldPosition, volume.Position);
        Assert.AreEqual(0, messages.Count);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AnEntryBeforeACancelledSessionStaysUsable()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");
        var second = AddVolumeSet(workspace, "Second");
        var volume = AddVolume(workspace, second);

        string before = EventSetFingerprint.Of(workspace.Level);

        workspace.Get<EventSetDeletion>().Delete(second);

        // Cancel puts the sets of the session back into the same lists, which the older entry refers to.
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        Close(viewModel, accept: false);

        workspace.Undo.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(workspace.Level));
        CollectionAssert.AreEqual(new[] { first, second }, workspace.Level.Settings.VolumeEventSets, ReferenceComparer.Instance);
        Assert.AreSame(second, volume.EventSet);
    }

    [TestMethod]
    public void ViewStateAloneIsNoUndoStepAndKeepsTheRedoStack()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");
        var second = AddVolumeSet(workspace, "Second");
        var third = AddVolumeSet(workspace, "Third");

        first.Folder = "Folder";
        third.Folder = "Folder";

        // An undone step leaves something to redo.
        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");
        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.RedoPossible);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        // Expand the folder, switch the event tab and pan the event. The tree shows the third set before the second one, which stays a matter of the tree.
        var folder = viewModel.TreeRoots.First(node => node.IsFolder);

        folder.IsExpanded = !folder.IsExpanded;
        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeInside;
        first.Events[EventType.OnVolumeEnter].NodePosition = new Vector2(10.0f, 20.0f);
        Close(viewModel, accept: true);

        CollectionAssert.AreEqual(new EventSet[] { first, second, third }, workspace.Level.Settings.VolumeEventSets, ReferenceComparer.Instance);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void ViewStateComesBackWithTheUndoOfARealChange()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var first = AddVolumeSet(workspace, "First");
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeLeave;
        first.Events[EventType.OnVolumeEnter].NodePosition = new Vector2(10.0f, 20.0f);
        viewModel.Name = "Renamed";
        Close(viewModel, accept: true);

        workspace.Undo.Undo();

        Assert.AreEqual("First", first.Name);
        Assert.AreEqual(EventType.OnVolumeEnter, first.LastUsedEvent);
        Assert.AreEqual(new Vector2(float.MaxValue), first.Events[EventType.OnVolumeEnter].NodePosition);
    }

    [TestMethod]
    public void UndoAndRedoWaitWhileTheEditorIsOpen()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage message)
                messages.Enqueue(message.Text);
        });

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        workspace.Undo.Undo();

        Assert.AreEqual("Entrance", workspace.Room.Name);
        Assert.AreEqual(1, messages.Count);

        workspace.Undo.Redo();

        Assert.AreEqual(2, messages.Count);

        Close(viewModel, accept: false);
        workspace.Undo.Undo();

        Assert.AreNotEqual("Entrance", workspace.Room.Name);
        Assert.AreEqual(2, messages.Count);
    }

    [TestMethod]
    public void TheBlockIsReleasedOnEveryCloseAndOnlyOnce()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");

        // Two editors are open: undo works again only when both are closed, and a second close of one changes nothing.
        var first = workspace.MakeTool<EventSetEditorWindowViewModel>(true);
        var second = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

        Close(first, accept: true);
        Close(first, accept: true);
        workspace.Undo.Undo();

        Assert.AreEqual("Entrance", workspace.Room.Name);

        Close(second, accept: false);
        workspace.Undo.Undo();

        Assert.AreNotEqual("Entrance", workspace.Room.Name);
    }

    [TestMethod]
    public void TheBlockIsReleasedWhenShowingTheWindowFails()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");

        Assert.ThrowsException<InvalidOperationException>(() =>
            workspace.Get<EventSetEditorTool>().Show(true, null, _ => throw new InvalidOperationException("The window cannot be shown.")));

        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreNotEqual("Entrance", workspace.Room.Name);
    }

    [TestMethod]
    public void UndoAndRedoReportNothingPossibleWhileBlockedAndTheStackEventFires()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();

        // One step to undo and one to redo.
        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");
        workspace.Get<RoomNames>().Rename(workspace.Room, "Hall");
        workspace.Undo.Undo();

        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        var stackEvents = new MessageLog(workspace);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
        Assert.IsFalse(stackEvents.OfType<UndoStackChangedMessage>().Last().UndoPossible);

        Close(viewModel, accept: false);

        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);
        Assert.IsTrue(stackEvents.OfType<UndoStackChangedMessage>().Last().UndoPossible);
    }

    [TestMethod]
    public void TheBlockIsReleasedWhenTheLevelChanges()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(true);

        // The editor closes itself on a level change, and the view calls OnWindowClosed only later, if at all.
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");
        workspace.Undo.Undo();

        Assert.AreNotEqual("Entrance", workspace.Room.Name);
        GC.KeepAlive(viewModel);
    }

    [TestMethod]
    public void AnotherLevelClosesTheEditorOfAVolume_AndNeitherLevelGetsItsEditsBackOrAStep()
    {
        using var scope = new DialogServiceScope();
        using var workspace = Workspace.Create();
        Level first = workspace.Level;
        VolumeEventSet set = AddVolumeSet(workspace, "First");
        BoxVolumeInstance volume = AddVolume(workspace, set);

        workspace.Selection.SelectObject(volume);

        var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false, volume);

        viewModel.Name = "Renamed";
        Level second = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        // The volume is deselected before the editor hears of the new level, which must leave the set of the volume alone.
        workspace.Open(second);

        Assert.AreEqual(true, viewModel.DialogResult);

        viewModel.OnWindowClosed();

        Assert.AreEqual("Renamed", set.Name);
        Assert.AreSame(set, volume.EventSet);
        CollectionAssert.AreEqual(new[] { set }, first.Settings.VolumeEventSets);
        Assert.AreEqual(0, second.Settings.VolumeEventSets.Count);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges, "The new level is as it was opened.");
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void Close(EventSetEditorWindowViewModel viewModel, bool accept)
    {
        if (accept)
            viewModel.OkCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        viewModel.OnWindowClosed();
    }

    private static GlobalEventSet AddGlobalSet(Workspace workspace, string name)
    {
        var set = new GlobalEventSet { Name = name };

        workspace.Level.Settings.GlobalEventSets.Add(set);
        return set;
    }

    private static VolumeEventSet AddVolumeSet(Workspace workspace, string name)
    {
        var set = new VolumeEventSet { Name = name };

        workspace.Level.Settings.VolumeEventSets.Add(set);
        return set;
    }

    private static BoxVolumeInstance AddVolume(Workspace workspace, EventSet? set)
    {
        var volume = new BoxVolumeInstance { EventSet = set, Position = new Vector3(512.0f * (workspace.Level.GetAllObjects().Count + 1), 0.0f, 0.0f) };

        workspace.Room.AddObject(workspace.Level, volume);
        return volume;
    }

    private static TriggerNodeAction CreateNode(string name, string argument)
    {
        var node = new TriggerNodeAction { Name = name, Function = "Func" };

        node.Arguments.Add(new TriggerNodeArgument { Name = "Arg", Value = argument });
        return node;
    }

    private sealed class ReferenceComparer : System.Collections.IComparer
    {
        public static ReferenceComparer Instance { get; } = new();

        public int Compare(object? x, object? y)
            => ReferenceEquals(x, y) ? 0 : 1;
    }
}
