using System.Linq;
using TombEditor.Triggers;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Tests.Triggers;

/// <summary>The event sets of pasted volumes in the level that gets them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class PastedEventSetsTests
{
    [TestMethod]
    public void ASetThatTheLevelHasIsShared()
    {
        VolumeEventSet present = Set("Door", "open");
        VolumeInstance[] pasted = Volumes(Set("Door", "open"));

        PastedEventSets.Fit([present], pasted);

        Assert.AreSame(present, pasted[0].EventSet);
    }

    [TestMethod]
    public void ASetWithAFreeNameKeepsIt()
    {
        VolumeEventSet own = Set("Gate", "open");
        VolumeInstance[] pasted = Volumes(own, own);

        PastedEventSets.Fit([Set("Door", "open")], pasted);

        Assert.AreEqual("Gate", own.Name);
        Assert.IsTrue(pasted.All(volume => volume.EventSet == own));
    }

    [TestMethod]
    public void ADifferentSetWithATakenNameGetsTheNameOfACopy()
    {
        VolumeEventSet present = Set("Door", "open");
        VolumeEventSet other = Set("Door (copy)", "other");
        VolumeInstance[] pasted = Volumes(Set("Door", "close"));

        PastedEventSets.Fit([present, other], pasted);

        Assert.AreEqual("Door (copy 2)", pasted[0].EventSet?.Name);
        Assert.AreEqual("Door", present.Name);
        Assert.AreEqual("Door (copy)", other.Name);
    }

    [TestMethod]
    public void TheSecondPasteFindsTheCopyOfTheFirst()
    {
        VolumeEventSet present = Set("Door", "open");
        VolumeInstance[] first = Volumes(Set("Door", "close"));
        PastedEventSets.Fit([present], first);
        EventSet copy = first[0].EventSet!;
        VolumeInstance[] second = Volumes(Set("Door", "close"));

        PastedEventSets.Fit([present, copy], second);

        Assert.AreSame(copy, second[0].EventSet);
    }

    [TestMethod]
    public void TwoPastedSetsOfOneNameGetDifferentNames()
    {
        VolumeInstance[] pasted = Volumes(Set("Door", "close"), Set("Door", "lock"), null);

        PastedEventSets.Fit([], pasted);

        CollectionAssert.AreEqual(new[] { "Door", "Door (copy)", null }, pasted.Select(static volume => volume.EventSet?.Name).ToArray());
    }

    [TestMethod]
    public void TheNodesOfThePastedSetsFollowTheNewName()
    {
        var function = new NodeFunction { Signature = "RunVolumeSet" };
        function.Arguments.Add(new ArgumentLayout { Type = ArgumentType.VolumeEventSets });
        ScriptingUtils.NodeFunctions.Add(function);

        try
        {
            VolumeEventSet present = Set("Door", "open");
            VolumeEventSet caller = Set("Caller", "call");
            var node = new TriggerNodeAction { Function = function.Signature };
            node.Arguments.Add(new TriggerNodeArgument { Name = "set", Value = TextExtensions.Quote("Door") });
            caller.Events[EventType.OnVolumeEnter].Nodes = [node];

            PastedEventSets.Fit([present], Volumes(Set("Door", "close"), caller));

            Assert.AreEqual(TextExtensions.Quote("Door (copy)"), node.Arguments[0].Value);
        }
        finally
        {
            ScriptingUtils.NodeFunctions.Remove(function);
        }
    }

    private static VolumeEventSet Set(string name, string function)
    {
        var set = new VolumeEventSet { Name = name };
        set.Events[EventType.OnVolumeEnter].Function = function;

        return set;
    }

    private static VolumeInstance[] Volumes(params EventSet?[] sets)
        => [.. sets.Select(static set => new BoxVolumeInstance { EventSet = set })];
}
