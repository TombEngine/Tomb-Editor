using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using System.Numerics;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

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

        EditorActions.DeleteEventSet(second);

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

        EditorActions.DeleteEventSet(second);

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
        var events = new List<IEditorEvent>();

        EditorActions.DeleteEventSet(set);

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

        EditorActions.DeleteEventSet(new GlobalEventSet { Name = "Stranger" });

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void EditorSessionUndoesAndRedoesEverythingAsOneStep()
    {
        using var scope = new ServiceScope();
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

        var viewModel = new EventSetEditorWindowViewModel(editor, false, selected);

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
        using var scope = new ServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var sets = editor.Level.Settings.GlobalEventSets;
        var first = AddGlobalSet(editor, "First");
        var second = AddGlobalSet(editor, "Second");
        var viewModel = new EventSetEditorWindowViewModel(editor, true);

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
        using var scope = new ServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var volume = AddVolume(editor, second);
        var viewModel = new EventSetEditorWindowViewModel(editor, false);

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
    public void ASessionWithoutChangesPushesNothing()
    {
        using var scope = new ServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");

        AddVolumeSet(editor, "Second");
        AddVolume(editor, first);

        var viewModel = new EventSetEditorWindowViewModel(editor, false);

        // Looking around and renaming a set to its own name changes nothing.
        viewModel.SelectedSet = first;
        viewModel.Name = "First";

        Close(viewModel, accept: true);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void OlderEntriesThatHoldAVolumeStayValid()
    {
        using var scope = new ServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var set = AddVolumeSet(editor, "Only");
        var volume = AddVolume(editor, set);
        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        // An older step holds the volume itself.
        var oldPosition = volume.Position;

        editor.UndoManager.PushObjectTransformed(volume);
        volume.Position += new Vector3(512.0f, 0.0f, 0.0f);

        var viewModel = new EventSetEditorWindowViewModel(editor, false);

        viewModel.SelectedSet = set;
        viewModel.Name = "Renamed";
        viewModel.DeleteSetCommand.Execute(null);
        Close(viewModel, accept: true);

        // A delete through the action is a third step.
        var other = AddVolumeSet(editor, "Other");

        volume.EventSet = other;
        EditorActions.DeleteEventSet(other);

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
        using var scope = new ServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var first = AddVolumeSet(editor, "First");
        var second = AddVolumeSet(editor, "Second");
        var volume = AddVolume(editor, second);

        string before = EventSetFingerprint.Of(editor.Level);

        EditorActions.DeleteEventSet(second);

        // Cancel replaces the lists with copies, so the instances of the older entry are no longer the live ones.
        var viewModel = new EventSetEditorWindowViewModel(editor, false);

        viewModel.SelectedSet = first;
        viewModel.Name = "Renamed";
        Close(viewModel, accept: false);

        editor.UndoManager.Undo();

        // Cancel replaced the list, so read it again.
        Assert.AreEqual(before, EventSetFingerprint.Of(editor.Level));
        CollectionAssert.AreEqual(new[] { first, second }, editor.Level.Settings.VolumeEventSets, ReferenceComparer.Instance);
        Assert.AreSame(second, volume.EventSet);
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

    /// <summary>
    /// Gives the editor dialog its services and puts the previous provider back afterwards.
    /// </summary>
    private sealed class ServiceScope : IDisposable
    {
        private readonly IServiceProvider? _previous = ServiceLocator.Current;

        public ServiceScope()
            => ServiceLocator.Configure(new ServiceCollection()
                .AddSingleton<ILocalizationService>(_ => new LocalizationService())
                .AddSingleton(new Mock<IMessageService>().Object)
                .AddSingleton(new Mock<IDialogService>().Object)
                .AddSingleton(new Mock<IColorPickerService>().Object)
                .BuildServiceProvider());

        public void Dispose()
        {
            if (_previous is not null)
                ServiceLocator.Configure(_previous);
        }
    }
}
