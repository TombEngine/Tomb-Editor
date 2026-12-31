using CommunityToolkit.Mvvm.Messaging;
using TombEditor.Documents;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombEditor.Tests.ExtensionHosting;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Tests.Pathfinding;

/// <summary>
/// The pathfinding boxes that the 3D view and the extensions share.
/// </summary>
[TestClass]
public sealed class PathfindingBoxesTests
{
    [TestMethod]
    public void WhoAsksMeanwhileWaitsForTheSameWork_AndOneThatLeavesDoesNotEndIt()
    {
        using var rig = new WaysRig();
        using var leaves = new CancellationTokenSource();
        rig.Sessions.Open(Level.CreateSimpleLevel());

        PathfindingBoxesAnswer first = rig.Boxes.Ask(leaves.Token);
        PathfindingBoxesAnswer second = rig.Boxes.Ask(CancellationToken.None);
        leaves.Cancel();

        Assert.IsNull(rig.WaitFor(second.Unchanged));
        PathfindingPreview boxes = rig.WaitFor(second.Boxes);

        // The first one can have ended before the cancel.
        if (first.Boxes.IsCompletedSuccessfully)
            Assert.AreSame(boxes, first.Boxes.Result);
        else
            rig.WaitForCancel(first.Boxes);

        rig.Pump();
        Assert.IsTrue(rig.Boxes.IsCurrent(second));
        Assert.AreSame(boxes, rig.Boxes.Ask(CancellationToken.None).Unchanged.Result);
    }

    [TestMethod]
    public void WorkThatNobodyWaitsForIsEnded_AndTheNextQuestionBeginsItAgain()
    {
        using var rig = new WaysRig();
        using var leaves = new CancellationTokenSource();
        rig.Sessions.Open(Level.CreateSimpleLevel());

        PathfindingBoxesAnswer left = rig.Boxes.Ask(leaves.Token);
        leaves.Cancel();
        PathfindingBoxesAnswer next = rig.Boxes.Ask(CancellationToken.None);

        Assert.IsNotNull(rig.WaitFor(next.Boxes));

        if (!left.Boxes.IsCompletedSuccessfully)
            rig.WaitForCancel(left.Boxes);
    }

    [TestMethod]
    public void AChangeThatTheBoxesDoNotDependOnKeepsThem()
    {
        using var rig = new WaysRig();
        Level level = Level.CreateSimpleLevel();
        rig.Sessions.Open(level);
        PathfindingBoxesAnswer first = rig.Boxes.Ask(CancellationToken.None);
        PathfindingPreview boxes = rig.WaitFor(first.Boxes);
        rig.Pump();

        rig.Document.MarkChoiceChanged();
        Assert.IsTrue(rig.Boxes.IsCurrent(first));

        rig.Document.MarkChanged();
        Assert.IsFalse(rig.Boxes.IsCurrent(first));
        PathfindingBoxesAnswer same = rig.Boxes.Ask(CancellationToken.None);
        Assert.AreSame(boxes, rig.WaitFor(same.Unchanged));
        Assert.AreSame(boxes, rig.WaitFor(same.Boxes));

        rig.RaiseFloor(level.Rooms[0], 2, 2, 512);
        PathfindingBoxesAnswer other = rig.Boxes.Ask(CancellationToken.None);
        Assert.IsNull(rig.WaitFor(other.Unchanged));
        Assert.AreNotSame(boxes, rig.WaitFor(other.Boxes));
    }

    [TestMethod]
    public void TheEndOfTheLevelEndsTheWork()
    {
        using var rig = new WaysRig();
        rig.Sessions.Open(Level.CreateSimpleLevel());
        PathfindingBoxes boxes = rig.Boxes;
        PathfindingBoxesAnswer asked = boxes.Ask(CancellationToken.None);

        rig.Sessions.Open(Level.CreateSimpleLevel());

        if (!asked.Boxes.IsCompletedSuccessfully)
            rig.WaitForCancel(asked.Boxes);

        rig.Pump();
        Assert.ThrowsException<ObjectDisposedException>(() => boxes.Ask(CancellationToken.None));
    }
}
