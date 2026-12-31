using System.Linq;
using TombEditor.Triggers;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Tests.Triggers;

/// <summary>The names of event sets in the nodes of other event sets.</summary>
[TestClass]
[DoNotParallelize]
public sealed class EventSetNamesTests
{
    [TestMethod]
    public void TheNodesOfOtherSetsFollowTheNewName()
    {
        NodeFunction[] functions =
        [
            Function("RunVolumeSet", ArgumentType.Numerical, ArgumentType.VolumeEventSets), Function("RunGlobalSet", ArgumentType.GlobalEventSets),
            Function("RunBoth", ArgumentType.GlobalEventSets, ArgumentType.VolumeEventSets), Function("PrintText", ArgumentType.String)
        ];

        ScriptingUtils.NodeFunctions.AddRange(functions);

        try
        {
            var next = Node("RunBoth", "\"Old\"", "\"Old\"");
            TriggerNode first = Node("RunVolumeSet", "\"Old\"", "\"Old\"");
            TriggerNode other = Node("PrintText", "\"Old\"");
            TriggerNode few = Node("RunVolumeSet", "\"Old\"");
            TriggerNode different = Node("RunGlobalSet", "\"Older\"");

            first.Next = next;

            var set = new VolumeEventSet { Name = "Any" };

            set.Events[EventType.OnVolumeEnter].Nodes = [first, other, few, different];

            EventSetNames.Replace([set], "Old", "New");

            Assert.AreEqual("a0=\"Old\" a1=\"New\"", Describe(first));
            Assert.AreEqual("a0=\"New\" a1=\"New\"", Describe(next));
            Assert.AreEqual("a0=\"Old\"", Describe(other));
            Assert.AreEqual("a0=\"Old\"", Describe(few));
            Assert.AreEqual("a0=\"Older\"", Describe(different));
        }
        finally
        {
            ScriptingUtils.NodeFunctions.RemoveAll(functions.Contains);
        }
    }

    private static NodeFunction Function(string signature, params ArgumentType[] arguments)
    {
        var function = new NodeFunction { Signature = signature };

        function.Arguments.AddRange(arguments.Select(static type => new ArgumentLayout { Type = type }));

        return function;
    }

    private static TriggerNode Node(string function, params string[] arguments)
    {
        var node = new TriggerNodeAction { Function = function };

        node.Arguments.AddRange(arguments.Select(static (value, index) => new TriggerNodeArgument { Name = $"a{index}", Value = value }));

        return node;
    }

    private static string Describe(TriggerNode node)
        => string.Join(" ", node.Arguments.Select(static argument => $"{argument.Name}={argument.Value}"));
}
