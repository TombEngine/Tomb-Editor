using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>
/// A step that is still being made by work that the user can cancel as a whole: the history does not know it before it ends.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class HeldUndoStepTests
{
    [TestMethod]
    public void ItsChanges_AreOneStepWhenItEnds()
        => Run(static (undo, cell) =>
        {
            var step = new HeldUndoStep("Paint");

            Change(undo, cell, 1, step);
            Change(undo, cell, 2, step);
            Assert.IsFalse(undo.UndoPossible, "The history does not know it yet.");
            undo.Undo();
            Assert.AreEqual(2, cell.Value, "Nothing is undone meanwhile.");

            undo.Bridge.Release(step);
            undo.Bridge.Release(step);
            Assert.AreEqual("Paint", undo.Bridge.NextUndoDescription);

            undo.Undo();
            Assert.AreEqual(0, cell.Value);
            Assert.IsFalse(undo.UndoPossible);
            undo.Redo();
            Assert.AreEqual(2, cell.Value);
        });

    [TestMethod]
    public void TakenBack_ItLeavesTheHistoryAsItWas_WithWhatCanBeRedone()
        => Run(static (undo, cell) =>
        {
            Change(undo, cell, 1);
            Change(undo, cell, 2);
            undo.Undo();

            var step = new HeldUndoStep("Paint");

            Change(undo, cell, 7, step);
            Change(undo, cell, 8, step);

            Assert.IsTrue(undo.Bridge.TakeBack(step));
            Assert.AreEqual(1, cell.Value);
            Assert.IsFalse(undo.Bridge.TakeBack(step), "It has ended.");

            undo.Redo();
            Assert.AreEqual(2, cell.Value);
            undo.Undo();
            undo.Undo();
            Assert.AreEqual(0, cell.Value);
        });

    [TestMethod]
    public void AChangeByTheUser_EndsItBefore()
        => Run(static (undo, cell) =>
        {
            var step = new HeldUndoStep("Paint");

            Change(undo, cell, 1, step);

            using (undo.Bridge.BeginRun("Nothing"))
                Assert.IsTrue(step.IsOpen, "A command that changes nothing does not end it.");

            Assert.IsTrue(step.IsOpen);

            using (undo.Bridge.BeginRun("By hand"))
                Set(undo, cell, 2);

            Assert.IsFalse(step.IsOpen);
            Assert.ThrowsException<InvalidOperationException>(() => Change(undo, cell, 3, step));
            Assert.AreEqual(2, cell.Value);
            Assert.IsFalse(undo.Bridge.TakeBack(step), "What the user did depends on it.");

            CollectionAssert.AreEqual(new[] { "By hand", "Paint" }, undo.Bridge.History.UndoDescriptions.ToArray());
            undo.Undo();
            Assert.AreEqual(1, cell.Value);
            undo.Undo();
            Assert.AreEqual(0, cell.Value);
        });

    [TestMethod]
    public void AChangeThatFails_IsTakenBackAlone()
        => Run(static (undo, cell) =>
        {
            var step = new HeldUndoStep("Paint");

            Change(undo, cell, 1, step);

            Assert.ThrowsException<NotSupportedException>(() => undo.RunWhole("Paint", () =>
            {
                Set(undo, cell, 2);
                throw new NotSupportedException();
            }, step));

            Assert.AreEqual(1, cell.Value);
            Assert.IsTrue(step.IsOpen);
            undo.Bridge.Release(step);
            undo.Undo();
            Assert.AreEqual(0, cell.Value);
        });

    [TestMethod]
    public void WithoutAChange_ItIsNoStepAndHoldsNothingUp()
        => Run(static (undo, cell) =>
        {
            Change(undo, cell, 1);

            var step = new HeldUndoStep("Paint");

            undo.RunWhole("Paint", static () => { }, step);
            undo.Undo();
            Assert.AreEqual(0, cell.Value);

            undo.Bridge.Release(step);
            Assert.IsFalse(undo.UndoPossible);
            Assert.IsTrue(undo.RedoPossible);
        });

    [TestMethod]
    public void ItGoesWithTheLevel()
    {
        using var workspace = Workspace.Create();
        EditorUndoManager undo = workspace.Undo;
        var cell = new Cell();
        var step = new HeldUndoStep("Paint");

        Change(undo, cell, 1, step);
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        Assert.IsFalse(undo.Bridge.TakeBack(step));
        Assert.AreEqual(1, cell.Value);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void Run(Action<EditorUndoManager, Cell> test)
    {
        using var workspace = Workspace.Create();

        test(workspace.Undo, new Cell());
    }

    private static void Change(EditorUndoManager undo, Cell cell, int value, HeldUndoStep? step = null)
        => undo.RunWhole("Change", () => Set(undo, cell, value), step);

    private static void Set(EditorUndoManager undo, Cell cell, int value)
    {
        undo.Push(cell.Instance(cell.Value));
        cell.Set(value);
    }
}
