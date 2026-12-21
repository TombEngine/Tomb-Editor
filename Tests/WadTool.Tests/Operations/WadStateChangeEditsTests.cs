using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using TestSupport;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The limits of the state changes editor, which the option to clamp the state change values turns on, hold for the state change commands too.</summary>
[TestClass]
public class WadStateChangeEditsTests
{
    [TestMethod]
    public void TheFramesAreHeldToTheAnimationsOnlyWithTheClampOption()
    {
        var moveable = WadFixture.Create().Moveables[new WadMoveableId(35)];

        // Walk has 6 game frames; a high frame of 100 is past them.
        DispatchValues[] rows = [new(2, 0, 100, 2, 0)];

        Assert.ThrowsException<ArgumentException>(() => WadStateChangeEdits.WithStateChanges(moveable, 1, rows, isTombEngine: false, clamp: true));

        var copy = WadStateChangeEdits.WithStateChanges(moveable, 1, rows, isTombEngine: false, clamp: false) ?? throw new AssertFailedException("The state changes did not change.");

        Assert.AreEqual(100, copy.Animations[1].StateChanges[0].Dispatches[0].OutFrame);
        Assert.AreEqual(3, moveable.Animations[1].StateChanges[0].Dispatches[0].OutFrame, "The moveable in the wad stays as it was.");

        // The next animation names an animation of the moveable whatever the option says.
        Assert.ThrowsException<ArgumentException>(() => WadStateChangeEdits.WithStateChanges(moveable, 1, [new(2, 0, 1, 3, 0)], isTombEngine: false, clamp: false));
    }

    [TestMethod]
    public void TheRowsOfOneStateBecomeOneStateChange_InTheOrderTheStatesFirstAppear()
    {
        var changes = WadStateChangeEdits.Group([(5, new WadAnimDispatch(0, 1, 0, 0)), (2, new WadAnimDispatch(1, 2, 0, 0)), (5, new WadAnimDispatch(2, 3, 0, 0))]);

        Assert.AreEqual(2, changes.Count);
        Assert.AreEqual(5, changes[0].StateId);
        Assert.AreEqual(2, changes[0].Dispatches.Count);
        Assert.AreEqual(2, changes[0].Dispatches[1].InFrame);
        Assert.AreEqual(2, changes[1].StateId);
    }
}
