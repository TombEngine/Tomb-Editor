using TombEditor.Undo;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The blocks of undo and redo: the reason of the newest block is the one shown, a block ends only once, and every block taken or released is announced.
/// </summary>
[TestClass]
public sealed class UndoBlocksTests
{
    [TestMethod]
    public void TheNewestBlockGivesTheReason_AndTheOlderOneTakesOverWhenItEnds()
    {
        var blocks = new UndoBlocks();

        IDisposable editor = blocks.Block("The event set editor is open.");
        IDisposable reload = blocks.Block("A texture is being reloaded.");

        Assert.AreEqual("A texture is being reloaded.", blocks.CurrentReason);

        reload.Dispose();

        Assert.IsTrue(blocks.IsBlocked);
        Assert.AreEqual("The event set editor is open.", blocks.CurrentReason);

        editor.Dispose();

        Assert.IsFalse(blocks.IsBlocked);
        Assert.IsNull(blocks.CurrentReason);
    }

    [TestMethod]
    public void ABlockThatEndsTwiceReleasesOnlyItself()
    {
        var blocks = new UndoBlocks();
        IDisposable first = blocks.Block("Same reason.");

        using IDisposable second = blocks.Block("Same reason.");

        first.Dispose();
        first.Dispose();

        Assert.IsTrue(blocks.IsBlocked, "The second block of the same reason still holds.");
        Assert.AreEqual("Same reason.", blocks.CurrentReason);
    }

    [TestMethod]
    public void EveryBlockTakenOrReleasedIsAnnounced_AndASecondReleaseIsNot()
    {
        var blocks = new UndoBlocks();
        var states = new List<bool>();

        blocks.Changed += (_, _) => states.Add(blocks.IsBlocked);

        IDisposable block = blocks.Block(string.Empty);

        block.Dispose();
        block.Dispose();

        CollectionAssert.AreEqual(new[] { true, false }, states, "Each change is announced after it is made.");
    }
}
