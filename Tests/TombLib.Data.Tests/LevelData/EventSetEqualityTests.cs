using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Two event sets are the same only when they do the same. A pasted volume takes the set of the level that is the same as its own, and a compiled volume names its set by the first one
/// that is the same.
/// </summary>
[TestClass]
public sealed class EventSetEqualityTests
{
    private static readonly Dictionary<string, Action<VolumeEventSet>> s_changes = new()
    {
        ["name of the set"] = static set => set.Name = "Other",
        ["activators"] = static set => set.Activators = VolumeActivators.NPCs,
        ["call counter"] = static set => Enter(set).CallCounter = 3,
        ["order of the arguments"] = static set => First(set).Arguments.Reverse(),
        ["name of an argument"] = static set => First(set).Arguments[0] = new TriggerNodeArgument { Name = "other", Value = "1" },
        ["the same value twice"] = static set => First(set).Arguments[1] = new TriggerNodeArgument { Name = "second", Value = "1" },
        ["lock"] = static set => First(set).Locked = true,
        ["size"] = static set => First(set).Size++,
        ["color"] = static set => First(set).Color = Vector3.One,
        ["next node"] = static set => First(set).Next.Function = "Other",
        ["no next node"] = static set => First(set).Next = null!,
        ["else node"] = static set => ((TriggerNodeCondition)First(set)).Else.Function = "Other",
        ["no else node"] = static set => ((TriggerNodeCondition)First(set)).Else = null!,
        ["swapped functions"] = static set => (First(set).Name, First(set).Function) = (First(set).Function, First(set).Name),
        ["order of the nodes"] = static set => Enter(set).Nodes.Reverse(),
        ["kind of a node"] = static set => Enter(set).Nodes[1] = new TriggerNodeCondition { Name = "Second", Function = "DoThat" }
    };

    public static IEnumerable<object[]> Changes
        => s_changes.Keys.Select(static name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Changes))]
    public void AnyDifferenceMakesAnotherSet(string change)
    {
        VolumeEventSet first = Create();
        VolumeEventSet second = Create();
        List<EventSet> sets = [first, second];

        Assert.IsTrue(first.Equals(second));
        Assert.AreEqual(0, sets.IndexOf(second), "Sets that do the same are one set.");

        s_changes[change](second);

        Assert.IsFalse(first.Equals(second));
        Assert.IsFalse(second.Equals(first));
        Assert.AreEqual(1, sets.IndexOf(second));
    }

    [TestMethod]
    public void ACopyIsTheSame_AndAMissingTextIsAnEmptyOne()
    {
        VolumeEventSet set = Create();
        First(set).Arguments.Add(new TriggerNodeArgument { Name = "third", Value = null });
        EventSet copy = set.Clone();
        ((VolumeEventSet)copy).Events[EventType.OnVolumeEnter].Nodes[0].Arguments[2] = new TriggerNodeArgument { Name = "third", Value = string.Empty };

        Assert.IsTrue(set.Equals(copy));
        Assert.IsFalse(set.Equals((EventSet?)null));
        Assert.IsFalse(new GlobalEventSet().Equals(new VolumeEventSet()));
    }

    private static Event Enter(VolumeEventSet set)
        => set.Events[EventType.OnVolumeEnter];

    private static TriggerNode First(VolumeEventSet set)
        => Enter(set).Nodes[0];

    private static VolumeEventSet Create()
    {
        var set = new VolumeEventSet { Name = "Door" };
        var condition = new TriggerNodeCondition
        {
            Name = "First",
            Function = "IsThis",
            Next = new TriggerNodeAction { Name = "Next", Function = "DoThis" },
            Else = new TriggerNodeAction { Name = "Else", Function = "DoThat" }
        };

        condition.Arguments.Add(new TriggerNodeArgument { Name = "first", Value = "1" });
        condition.Arguments.Add(new TriggerNodeArgument { Name = "second", Value = "2" });
        Enter(set).Nodes.Add(condition);
        Enter(set).Nodes.Add(new TriggerNodeAction { Name = "Second", Function = "DoThat" });

        return set;
    }
}
