using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombEditor.Tests.Triggers;

/// <summary>The actions that add triggers and that delete and rename event sets: what each tells and in which order, and which leave an undo step.</summary>
/// <remarks>The goldens are the files of <c>Triggers/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TriggerActionsTests
{
    [TestMethod]
    public void NewTriggers()
    {
        var log = new ActionLog("Triggers");
        var area = new RectangleInt2(2, 3, 4, 5);

        log.Write("one trigger", static s => { }, s => EditorActions.AddTrigger(s.Room3, area, new TriggerInstance(new RectangleInt2(1, 1, 1, 1))));
        log.Write("two triggers", static s => s.Editor.SelectedObject = s.Camera, s => EditorActions.AddTriggers(s.Room3, area,
        [
            new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = s.Camera },
            new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = s.FarCamera, TriggerType = TriggerType.Pad }
        ]));

        log.Verify();
    }

    [TestMethod]
    public void DeletedEventSets()
    {
        var log = new ActionLog("Triggers");

        foreach (bool recordUndo in new[] { true, false })
        {
            log.Write($"of volumes, undo {recordUndo}", static s =>
            {
                var set = new VolumeEventSet { Name = "Door" };

                s.Level.Settings.VolumeEventSets.Add(set);
                s.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "Other" });
                s.Room1.AddObject(s.Level, new BoxVolumeInstance { EventSet = set });
                s.Room2.AddObject(s.Level, new SphereVolumeInstance { EventSet = s.Level.Settings.VolumeEventSets[1] });
                s.Room3.AddObject(s.Level, new SphereVolumeInstance { EventSet = set });
            }, s =>
            {
                EditorActions.DeleteEventSet(s.Level.Settings.VolumeEventSets[0], recordUndo);

                return string.Join(", ", s.Level.GetAllObjects().OfType<VolumeInstance>().Select(static volume => volume.EventSet?.Name ?? "none"))
                    + "; " + string.Join(", ", s.Level.Settings.VolumeEventSets.Select(static set => set.Name));
            }, TRVersion.Game.TombEngine);
            log.Write($"global, undo {recordUndo}", static s => s.Level.Settings.GlobalEventSets.Add(new GlobalEventSet { Name = "Start" }), s =>
            {
                EditorActions.DeleteEventSet(s.Level.Settings.GlobalEventSets[0], recordUndo);
                return s.Level.Settings.GlobalEventSets.Count;
            }, TRVersion.Game.TombEngine);
        }

        log.Write("that the level does not have", static s => { }, static s => EditorActions.DeleteEventSet(new GlobalEventSet { Name = "Stranger" }), TRVersion.Game.TombEngine);
        log.Write("nothing", static s => { }, static s => EditorActions.DeleteEventSet(null), TRVersion.Game.TombEngine);

        log.Verify();
    }

    [TestMethod]
    public void ReplacedNamesOfEventSets()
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

            EditorActions.ReplaceEventSetNames([set], "Old", "New");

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
