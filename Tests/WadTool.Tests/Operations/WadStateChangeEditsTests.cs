using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The rows of the state changes editor as the state changes of an animation.</summary>
[TestClass]
public class WadStateChangeEditsTests
{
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
