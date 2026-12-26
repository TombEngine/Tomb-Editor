using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class UndoStackEventTests
{
    [TestMethod]
    public void StackEventReportsTheRedoStackForRedoReversible()
    {
        using var workspace = Workspace.Create();
        var events = new List<UndoStackChangedMessage>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is UndoStackChangedMessage stackEvent)
                events.Add(stackEvent);
        });

        workspace.Get<RoomNames>().Rename(workspace.Room, "Entrance");

        // The undo stack holds a reversible step, the redo stack is empty.
        Assert.IsTrue(events[^1].UndoPossible);
        Assert.IsTrue(events[^1].UndoReversible);
        Assert.IsFalse(events[^1].RedoPossible);
        Assert.IsFalse(events[^1].RedoReversible);

        workspace.Undo.Undo();

        // Now the redo stack holds the reversible step and the undo stack is empty.
        Assert.IsFalse(events[^1].UndoPossible);
        Assert.IsFalse(events[^1].UndoReversible);
        Assert.IsTrue(events[^1].RedoPossible);
        Assert.IsTrue(events[^1].RedoReversible);
    }
}
