using TombEditor.Rooms;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class UndoStackEventTests
{
    [TestMethod]
    public void StackEventReportsTheRedoStackForRedoReversible()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var events = new List<Editor.UndoStackChangedEvent>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.UndoStackChangedEvent stackEvent)
                events.Add(stackEvent);
        };

        editor.Service<RoomNames>().Rename(editor.SelectedRoom, "Entrance");

        // The undo stack holds a reversible step, the redo stack is empty.
        Assert.IsTrue(events[^1].UndoPossible);
        Assert.IsTrue(events[^1].UndoReversible);
        Assert.IsFalse(events[^1].RedoPossible);
        Assert.IsFalse(events[^1].RedoReversible);

        editor.UndoManager.Undo();

        // Now the redo stack holds the reversible step and the undo stack is empty.
        Assert.IsFalse(events[^1].UndoPossible);
        Assert.IsFalse(events[^1].UndoReversible);
        Assert.IsTrue(events[^1].RedoPossible);
        Assert.IsTrue(events[^1].RedoReversible);
    }
}
