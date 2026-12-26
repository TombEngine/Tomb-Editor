using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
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
        using var editor = UndoTestSupport.CreateEditor();
        var sets = editor.Level.Settings.GlobalEventSets;
        var first = AddGlobalSet(editor, "First");
        var second = AddGlobalSet(editor, "Second");
        var third = AddGlobalSet(editor, "Third");

        string before = EventSetFingerprint.Of(editor.Level);

        editor.Service<EventSetDeletion>().Delete(second);

        string after = EventSetFingerprint.Of(editor.Level);

        CollectionAssert.AreEqual(new[] { first, third }, sets, ReferenceComparer.Instance);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        CollectionAssert.AreEqual(new[] { first, third }, sets, ReferenceComparer.Instance);
        Assert.AreEqual(after, EventSetFingerprint.Of(editor.Level));
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void DeletingAVolumeEventSetRestoresTheVolumeReferences()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var sets = editor.Level.Settings.VolumeEventSets;
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");

        editor.Level.Settings.CollapsedVolumeEventSetFolders.Add("Folder");

        var usesFirst = AddVolume(editor, first);
        var usesSecond = AddVolume(editor, second);
        var alsoUsesSecond = AddVolume(editor, second);

        string before = EventSetFingerprint.Of(editor.Level);

        editor.Service<EventSetDeletion>().Delete(second);

        string after = EventSetFingerprint.Of(editor.Level);

        Assert.IsNull(usesSecond.EventSet);
        Assert.IsNull(alsoUsesSecond.EventSet);
        Assert.AreSame(first, usesFirst.EventSet);

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(new[] { first, second }, sets, ReferenceComparer.Instance);
        Assert.AreSame(first, usesFirst.EventSet);
        Assert.AreSame(second, usesSecond.EventSet);
        Assert.AreSame(second, alsoUsesSecond.EventSet);
        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));

        editor.UndoManager.Redo();

        Assert.IsNull(usesSecond.EventSet);
        Assert.IsNull(alsoUsesSecond.EventSet);
        Assert.AreEqual(after, EventSetFingerprint.Of(editor.Level));
    }

    [TestMethod]
    public void UndoAndRedoRaiseTheEventSetAndVolumeEvents()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var set = AddVolumeSet(editor, "Only");
        var volume = AddVolume(editor, set);
        var events = new EditorEventLog();

        editor.Service<EventSetDeletion>().Delete(set);

        editor.EditorEventRaised += events.Add;
        editor.UndoManager.Undo();

        Assert.AreEqual(1, events.OfType<Editor.EventSetsChangedEvent>().Count());
        Assert.AreEqual(1, events.OfType<Editor.ObjectChangedEvent>().Count(changed => changed.Object == volume));

        events.Clear();
        editor.UndoManager.Redo();

        Assert.AreEqual(1, events.OfType<Editor.EventSetsChangedEvent>().Count());
        Assert.AreEqual(1, events.OfType<Editor.ObjectChangedEvent>().Count(changed => changed.Object == volume));
    }

    [TestMethod]
    public void DeletingAnUnknownEventSetPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        AddGlobalSet(editor, "Known");

        editor.Service<EventSetDeletion>().Delete(new GlobalEventSet { Name = "Stranger" });

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void EditorSessionUndoesAndRedoesEverythingAsOneStep()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var sets = editor.Level.Settings.VolumeEventSets;
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var third = AddVolumeSet(editor, "Third");

        first.Events[EventType.OnVolumeEnter].Nodes.Add(CreateNode("Original", "Argument"));
        first.Folder = "Folder";
        editor.Level.Settings.CollapsedVolumeEventSetFolders.Add("Folder");

        var volume = AddVolume(editor, second);
        var selected = AddVolume(editor, first);

        // Opening the editor on a volume expands the folder of its set, which the undo step restores as well.
        string before = EventSetFingerprint.Of(editor.Level);

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false, selected);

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
        editor.Level.Settings.CollapsedVolumeEventSetFolders.Add("Another");

        Assert.IsNull(volume.EventSet);

        // Closing with OK sorts the sets by their folders, so the state to redo is the one after it.
        Close(viewModel, accept: true);

        string after = EventSetFingerprint.Of(editor.Level);

        Assert.AreNotEqual(before, after);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
        Assert.AreSame(second, volume.EventSet);
        Assert.AreEqual("First", first.Name);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(after, EventSetFingerprint.Of(editor.Level));
        Assert.IsNull(volume.EventSet);
        Assert.AreSame(first, sets.Single(set => set.Name == "Renamed"));
        Assert.IsNotNull(added);
        Assert.IsTrue(sets.Contains(added));

        // The state of the redo can be undone again.
        editor.UndoManager.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        CollectionAssert.AreEqual(new[] { first, second, third }, sets, ReferenceComparer.Instance);
    }

    [TestMethod]
    public void GlobalEditorSessionUndoesAndRedoes()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var sets = editor.Level.Settings.GlobalEventSets;
        var first = AddGlobalSet(editor, "First");
        var second = AddGlobalSet(editor, "Second");
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(true);

        string before = EventSetFingerprint.Of(editor.Level);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        viewModel.NewSetCommand.Execute(null);
        viewModel.SelectedSet = second;
        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.Set == second);
        viewModel.DeleteSetCommand.Execute(null);

        Close(viewModel, accept: true);

        string after = EventSetFingerprint.Of(editor.Level);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        CollectionAssert.AreEqual(new[] { first, second }, sets, ReferenceComparer.Instance);

        editor.UndoManager.Redo();

        Assert.AreEqual(after, EventSetFingerprint.Of(editor.Level));
    }

    [TestMethod]
    public void CancelRestoresTheStateAndPushesNothing()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var volume = AddVolume(editor, second);
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        string before = EventSetFingerprint.Of(editor.Level);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        viewModel.NewSetCommand.Execute(null);
        viewModel.SelectedSet = second;
        viewModel.SelectedNode = viewModel.TreeRoots.First(node => node.Set == second);
        viewModel.DeleteSetCommand.Execute(null);

        Assert.IsNull(volume.EventSet);

        Close(viewModel, accept: false);

        Assert.IsTrue(viewModel.Cancelled);
        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        Assert.IsNotNull(volume.EventSet);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AFolderRowLeavesTheSetOfTheVolumeAlone_AndUnassignTakesIt()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var inFolder = AddVolumeSet(editor, "In folder");
        var used = AddVolumeSet(editor, "Used");
        var volume = AddVolume(editor, used);

        inFolder.Folder = "Folder";

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false, volume);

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
        using var editor = UndoTestSupport.CreateEditor();
        var set = AddVolumeSet(editor, "Only");
        var withSet = AddVolume(editor, set);
        var withoutSet = AddVolume(editor, null);
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);
        List<string?> changed = [];
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.IsTrue(viewModel.ShowActivators);
        Assert.IsFalse(viewModel.ShowVolumeOptions);

        editor.SelectedObject = withSet;

        Assert.IsTrue(viewModel.ShowVolumeOptions);
        CollectionAssert.Contains(changed, nameof(viewModel.ShowVolumeOptions));
        Assert.AreSame(set, viewModel.SelectedSet);

        editor.SelectedObject = withoutSet;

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
        using var editor = UndoTestSupport.CreateEditor();
        var set = AddVolumeSet(editor, "Only");
        var untouched = AddVolume(editor, set);
        var edited = AddVolume(editor, null);

        untouched.DetectInAdjacentRooms = true;

        string before = EventSetFingerprint.Of(editor.Level);
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        editor.SelectedObject = edited;
        viewModel.SelectedSet = set;
        viewModel.EnableVolume = false;
        editor.SelectedObject = untouched;
        Close(viewModel, accept: false);

        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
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
        using var editor = UndoTestSupport.CreateEditor();
        AddGlobalSet(editor, "Global");
        var volume = AddVolume(editor, null);
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(true);

        // The volume event sets are open beside it.
        var set = AddVolumeSet(editor, "Added meanwhile");
        volume.EventSet = set;
        Close(viewModel, accept: false);

        Assert.AreSame(set, volume.EventSet);
        CollectionAssert.Contains(editor.Level.Settings.VolumeEventSets, set);
    }

    [TestMethod]
    public void RemovingTheSelectedRowOfTheTreeViewLeavesTheSetOfTheVolumeAlone() => StaUiThread.Run(() =>
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        AddVolumeSet(editor, "First row");
        var used = AddVolumeSet(editor, "Used");
        var inFolder = AddVolumeSet(editor, "In folder");
        var volume = AddVolume(editor, used);

        inFolder.Folder = "Folder";

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false, volume);
        var tree = CreateTreeView(viewModel);

        editor.Level.Settings.VolumeEventSets.Remove(inFolder);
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
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");

        AddVolumeSet(editor, "Second");
        AddVolume(editor, first);

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        // Looking around and renaming a set to its own name changes nothing.
        viewModel.SelectedSet = first;
        viewModel.Name = "First";

        Close(viewModel, accept: true);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACancelMarksTheLevelAsChangedOnlyWhenItTookSomethingBack(bool isEdited)
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");

        AddVolume(editor, first);
        editor.HasUnsavedChanges = false;

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeInside;

        if (isEdited)
            viewModel.Name = "Renamed";

        Close(viewModel, accept: false);

        Assert.AreEqual("First", first.Name);
        Assert.AreEqual(isEdited, editor.HasUnsavedChanges);
    }

    [TestMethod]
    public void OlderEntriesThatHoldAVolumeStayValid()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var set = AddVolumeSet(editor, "Only");
        var volume = AddVolume(editor, set);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        // An older step holds the volume itself.
        var oldPosition = volume.Position;

        editor.UndoManager.PushObjectTransformed(volume);
        volume.Position += new Vector3(512.0f, 0.0f, 0.0f);

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = set;
        viewModel.Name = "Renamed";
        viewModel.DeleteSetCommand.Execute(null);
        Close(viewModel, accept: true);

        // A delete through the action is a third step.
        var other = AddVolumeSet(editor, "Other");

        volume.EventSet = other;
        editor.Service<EventSetDeletion>().Delete(other);

        editor.UndoManager.Undo();
        editor.UndoManager.Undo();

        Assert.AreSame(set, volume.EventSet);
        Assert.AreEqual("Only", set.Name);

        editor.UndoManager.Undo();

        Assert.AreEqual(oldPosition, volume.Position);
        Assert.AreEqual(0, messages.Count);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AnEntryBeforeACancelledSessionStaysUsable()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var volume = AddVolume(editor, second);

        string before = EventSetFingerprint.Of(editor.Level);

        editor.Service<EventSetDeletion>().Delete(second);

        // Cancel puts the sets of the session back into the same lists, which the older entry refers to.
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        Close(viewModel, accept: false);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        CollectionAssert.AreEqual(new[] { first, second }, editor.Level.Settings.VolumeEventSets, ReferenceComparer.Instance);
        Assert.AreSame(second, volume.EventSet);
    }

    [TestMethod]
    public void ViewStateAloneIsNoUndoStepAndKeepsTheRedoStack()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var third = AddVolumeSet(editor, "Third");

        first.Folder = "Folder";
        third.Folder = "Folder";

        // An undone step leaves something to redo.
        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");
        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.RedoPossible);

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        // Expand the folder, switch the event tab and pan the event. The tree shows the third set before the second one, which stays a matter of the tree.
        var folder = viewModel.TreeRoots.First(node => node.IsFolder);

        folder.IsExpanded = !folder.IsExpanded;
        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeInside;
        first.Events[EventType.OnVolumeEnter].NodePosition = new Vector2(10.0f, 20.0f);
        Close(viewModel, accept: true);

        CollectionAssert.AreEqual(new EventSet[] { first, second, third }, editor.Level.Settings.VolumeEventSets, ReferenceComparer.Instance);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void ViewStateComesBackWithTheUndoOfARealChange()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        viewModel.SelectedSet = first;
        viewModel.SelectedEventType = EventType.OnVolumeLeave;
        first.Events[EventType.OnVolumeEnter].NodePosition = new Vector2(10.0f, 20.0f);
        viewModel.Name = "Renamed";
        Close(viewModel, accept: true);

        editor.UndoManager.Undo();

        Assert.AreEqual("First", first.Name);
        Assert.AreEqual(EventType.OnVolumeEnter, first.LastUsedEvent);
        Assert.AreEqual(new Vector2(float.MaxValue), first.Events[EventType.OnVolumeEnter].NodePosition);
    }

    [TestMethod]
    public void UndoAndRedoWaitWhileTheEditorIsOpen()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent message)
                messages.Enqueue(message.Message);
        };

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(true);

        editor.UndoManager.Undo();

        Assert.AreEqual("Entrance", editor.SelectedRoom.Name);
        Assert.AreEqual(1, messages.Count);

        editor.UndoManager.Redo();

        Assert.AreEqual(2, messages.Count);

        Close(viewModel, accept: false);
        editor.UndoManager.Undo();

        Assert.AreNotEqual("Entrance", editor.SelectedRoom.Name);
        Assert.AreEqual(2, messages.Count);
    }

    [TestMethod]
    public void TheBlockIsReleasedOnEveryCloseAndOnlyOnce()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");

        // Two editors are open: undo works again only when both are closed, and a second close of one changes nothing.
        var first = editor.MakeTool<EventSetEditorWindowViewModel>(true);
        var second = editor.MakeTool<EventSetEditorWindowViewModel>(false);

        Close(first, accept: true);
        Close(first, accept: true);
        editor.UndoManager.Undo();

        Assert.AreEqual("Entrance", editor.SelectedRoom.Name);

        Close(second, accept: false);
        editor.UndoManager.Undo();

        Assert.AreNotEqual("Entrance", editor.SelectedRoom.Name);
    }

    [TestMethod]
    public void TheBlockIsReleasedWhenShowingTheWindowFails()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");

        Assert.ThrowsException<InvalidOperationException>(() =>
            editor.Service<EventSetEditorTool>().Show(true, null, _ => throw new InvalidOperationException("The window cannot be shown.")));

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreNotEqual("Entrance", editor.SelectedRoom.Name);
    }

    [TestMethod]
    public void UndoAndRedoReportNothingPossibleWhileBlockedAndTheStackEventFires()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var stackEvents = new EditorEventLog();

        // One step to undo and one to redo.
        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");
        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Hall");
        editor.UndoManager.Undo();

        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.EditorEventRaised += stackEvents.Add;

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(true);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
        Assert.IsFalse(stackEvents.OfType<Editor.UndoStackChangedEvent>().Last().UndoPossible);

        Close(viewModel, accept: false);

        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsTrue(stackEvents.OfType<Editor.UndoStackChangedEvent>().Last().UndoPossible);
    }

    [TestMethod]
    public void TheBlockIsReleasedWhenTheLevelChanges()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(true);

        // The editor closes itself on a level change, and the view calls OnWindowClosed only later, if at all.
        editor.Level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");
        editor.UndoManager.Undo();

        Assert.AreNotEqual("Entrance", editor.SelectedRoom.Name);
        GC.KeepAlive(viewModel);
    }

    [TestMethod]
    public void AnotherLevelClosesTheEditorOfAVolume_AndNeitherLevelGetsItsEditsBackOrAStep()
    {
        using var scope = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        Level first = editor.Level;
        VolumeEventSet set = AddVolumeSet(editor, "First");
        BoxVolumeInstance volume = AddVolume(editor, set);

        editor.SelectedObject = volume;

        var viewModel = editor.MakeTool<EventSetEditorWindowViewModel>(false, volume);

        viewModel.Name = "Renamed";
        Level second = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        // The volume is deselected before the editor hears of the new level, which must leave the set of the volume alone.
        editor.Level = second;

        Assert.AreEqual(true, viewModel.DialogResult);

        viewModel.OnWindowClosed();

        Assert.AreEqual("Renamed", set.Name);
        Assert.AreSame(set, volume.EventSet);
        CollectionAssert.AreEqual(new[] { set }, first.Settings.VolumeEventSets);
        Assert.AreEqual(0, second.Settings.VolumeEventSets.Count);
        Assert.IsFalse(editor.HasUnsavedChanges, "The new level is as it was opened.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static void Close(EventSetEditorWindowViewModel viewModel, bool accept)
    {
        if (accept)
            viewModel.OkCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        viewModel.OnWindowClosed();
    }

    private static GlobalEventSet AddGlobalSet(Editor editor, string name)
    {
        var set = new GlobalEventSet { Name = name };

        editor.Level.Settings.GlobalEventSets.Add(set);
        return set;
    }

    private static VolumeEventSet AddVolumeSet(Editor editor, string name)
    {
        var set = new VolumeEventSet { Name = name };

        editor.Level.Settings.VolumeEventSets.Add(set);
        return set;
    }

    private static BoxVolumeInstance AddVolume(Editor editor, EventSet? set)
    {
        var volume = new BoxVolumeInstance { EventSet = set, Position = new Vector3(512.0f * (editor.Level.GetAllObjects().Count + 1), 0.0f, 0.0f) };

        editor.SelectedRoom.AddObject(editor.Level, volume);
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
