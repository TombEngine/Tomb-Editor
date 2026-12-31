using System.Numerics;
using TombEditor.Documents;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using static TombEditor.Tests.TriggerLinks.LinkRig;

namespace TombEditor.Tests.TriggerLinks;

/// <summary>Which triggers and volumes act on which objects.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LinkIndexTests
{
    private static readonly RectangleInt2 s_sector = new(1, 1, 1, 1);

    [TestMethod]
    public void ATriggerHasALinkToWhatItActsOn_AndTheObjectOneFromEachOfItsTriggers()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance());
        MoveableInstance other = Place(room, new MoveableInstance(), x: 9728.0f);
        MoveableInstance free = Place(room, new MoveableInstance());
        TriggerInstance first = Trigger(room, new RectangleInt2(1, 1, 2, 3), door);
        TriggerInstance second = Trigger(room, new RectangleInt2(5, 5, 5, 5), door);
        Trigger(room, new RectangleInt2(7, 7, 7, 7), other);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(first), (first, door));
        AssertLinks(rig.Find(door), (first, door), (second, door));
        AssertLinks(rig.Find());
        AssertLinks(rig.Find(free));
    }

    [TestMethod]
    public void EveryKindOfTargetWithAPlaceHasALink_AndTheOthersHaveNone()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        PositionBasedObjectInstance[] placed = [new MoveableInstance(), new StaticInstance(), new CameraInstance(), new SinkInstance(), new SoundSourceInstance()];
        (PositionBasedObjectInstance Target, TriggerInstance Trigger)[] linked = [.. placed.Select((target, number) => (Place(room, target), Trigger(room, new RectangleInt2(number, 1, number, 1), target)))];
        TriggerInstance[] plain = [.. new ITriggerParameter?[] { null, new TriggerParameterUshort(3), new TriggerParameterString("x"), room, new MoveableInstance() }.Select(target => Trigger(room, new RectangleInt2(9, 9, 9, 9), target))];

        using var rig = new LinkRig(level);

        foreach ((PositionBasedObjectInstance target, TriggerInstance trigger) in linked)
        {
            AssertLinks(rig.Find(trigger), (trigger, target));
            AssertLinks(rig.Find(target), (trigger, target));
        }

        foreach (TriggerInstance trigger in plain)
            AssertLinks(rig.Find(trigger));
    }

    [TestMethod]
    public void TheTimerAndTheExtraValueNameObjectsToo_AndTheSameObjectHasOneLink()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance target = Place(room, new MoveableInstance());
        MoveableInstance timer = Place(room, new MoveableInstance(), x: 6000.0f);
        MoveableInstance extra = Place(room, new MoveableInstance(), x: 7000.0f);
        TriggerInstance trigger = Trigger(room, s_sector, target);
        TriggerInstance same = Trigger(room, new RectangleInt2(2, 2, 2, 2), target);

        trigger.TargetType = same.TargetType = TriggerTargetType.ActionNg;
        (trigger.Timer, trigger.Extra) = (timer, extra);
        (same.Timer, same.Extra) = (target, target);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(trigger), (trigger, target), (trigger, timer), (trigger, extra));
        AssertLinks(rig.Find(extra), (trigger, extra));
        AssertLinks(rig.Find(same), (same, target));
    }

    [TestMethod]
    public void AFlybyTriggerHasALinkToTheFirstCameraOfItsSequence()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        FlybyCameraInstance second = Place(room, new FlybyCameraInstance { Sequence = 2, Number = 5 }, x: 5000.0f);
        FlybyCameraInstance first = Place(room, new FlybyCameraInstance { Sequence = 2, Number = 1 }, x: 6000.0f);
        FlybyCameraInstance other = Place(room, new FlybyCameraInstance { Sequence = 3, Number = 0 }, x: 7000.0f);
        TriggerInstance trigger = Trigger(room, s_sector, second);

        trigger.TargetType = TriggerTargetType.FlyByCamera;

        using var rig = new LinkRig(level);

        foreach (ObjectInstance selected in new ObjectInstance[] { trigger, first, second })
            AssertLinks(rig.Find(selected), (trigger, first));

        AssertLinks(rig.Find(other));
    }

    [TestMethod]
    public void TheTriggersOfOtherRoomsAndOfBothVersionsOfAFlippedRoomCount()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance());
        Room far = level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        Room flipped = level.Rooms[2] = new Room(level, 20, 20, Vector3.One, "Flipped") { WorldPos = room.WorldPos };
        (room.AlternateRoom, flipped.AlternateBaseRoom, room.AlternateGroup, flipped.AlternateGroup) = (flipped, room, 1, 1);

        TriggerInstance ofFar = Trigger(far, new RectangleInt2(4, 4, 4, 4), door);
        TriggerInstance near = Trigger(room, s_sector, door);
        Trigger(flipped, s_sector, door);
        TriggerInstance ofFlipped = Trigger(flipped, new RectangleInt2(3, 3, 3, 3), door);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(door), (near, door), (ofFar, door), (ofFlipped, door));
    }

    [TestMethod]
    public void AnEventActsOnTheObjectsThatItsNodesName()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance { LuaName = "door_1" });
        MoveableInstance lamp = Place(room, new MoveableInstance { LuaName = "lamp_1" }, x: 7000.0f);
        MoveableInstance last = Place(room, new MoveableInstance { LuaName = "last_1" }, x: 8000.0f);

        using var functions = new KnownFunctions(
            Function("Test"),
            Function("Any", ArgumentType.Moveables, ArgumentType.Statics, ArgumentType.Moveables));

        var set = new VolumeEventSet { Name = "Set" };
        var condition = new TriggerNodeCondition { Function = "Test", Else = Node("\"lamp_1\"") };
        condition.Next = Node("5", "\"door_1\"");
        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeEnter].Nodes = [condition];
        set.Events[EventType.OnVolumeLeave].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeLeave].Nodes = [Node("\"last_1\"", "door_1", "\"nobody\"")];
        level.Settings.VolumeEventSets.Add(set);

        BoxVolumeInstance volume = Place(room, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);
        TriggerInstance trigger = Trigger(room, s_sector, new TriggerParameterString("Set"));
        (trigger.TargetType, trigger.Timer) = (TriggerTargetType.VolumeEvent, new TriggerParameterUshort((ushort)EventType.OnVolumeEnter));

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(volume), (volume, door), (volume, lamp), (volume, last));
        AssertLinks(rig.Find(trigger), (trigger, door), (trigger, lamp));
        AssertLinks(rig.Find(door), (volume, door), (trigger, door));
        AssertLinks(rig.Find(last), (volume, last));

        // What a script does is not known.
        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.LevelScript;
        rig.Document.Announce(new EventSetsChangedMessage());
        AssertLinks(rig.Find(trigger));
        AssertLinks(rig.Find(volume), (volume, last));
    }

    [TestMethod]
    public void AGlobalEventOfEachKindIsFoundByItsNumber()
    {
        using var functions = new KnownFunctions(Function("Any", ArgumentType.Moveables));

        foreach (EventType type in Enum.GetValues<EventType>())
        {
            bool isOfVolumes = type <= EventType.OnVolumeLeave;
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
            Room room = level.Rooms[0];
            MoveableInstance door = Place(room, new MoveableInstance { LuaName = "door_1" });
            EventSet set = isOfVolumes ? new VolumeEventSet { Name = "Set" } : new GlobalEventSet { Name = "Set" };

            set.Events[type].Mode = EventSetMode.NodeEditor;
            set.Events[type].Nodes = [Node("\"door_1\"")];

            if (set is VolumeEventSet ofVolumes)
                level.Settings.VolumeEventSets.Add(ofVolumes);
            else
                level.Settings.GlobalEventSets.Add((GlobalEventSet)set);

            TriggerInstance trigger = Trigger(room, s_sector, new TriggerParameterString("Set"));
            (trigger.TargetType, trigger.Timer) = (isOfVolumes ? TriggerTargetType.VolumeEvent : TriggerTargetType.GlobalEvent, new TriggerParameterUshort((ushort)type));

            using var rig = new LinkRig(level);
            AssertLinks(rig.Find(trigger), (trigger, door));
        }
    }

    [TestMethod]
    [DataRow(ArgumentType.Moveables, 1)]
    [DataRow(ArgumentType.Statics, 1)]
    [DataRow(ArgumentType.Cameras, 1)]
    [DataRow(ArgumentType.Sinks, 1)]
    [DataRow(ArgumentType.FlybyCameras, 1)]
    [DataRow(ArgumentType.Volumes, 1)]
    [DataRow(ArgumentType.VolumeEventSets, 0)]
    [DataRow(ArgumentType.String, 0)]
    [DataRow(ArgumentType.LuaScript, 0)]
    [DataRow(null, 0, DisplayName = "A function that is not in the catalog")]
    public void OnlyAnArgumentThatNamesAnObjectHasALink(ArgumentType? type, int expected)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance { LuaName = "door_1" });
        var set = new VolumeEventSet { Name = "door_1" };

        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeEnter].Nodes = [Node("1", "\"door_1\"", "\"door_1\"")];
        level.Settings.VolumeEventSets.Add(set);

        BoxVolumeInstance volume = Place(room, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);

        // The third argument of the node is one more than the function has.
        using var functions = new KnownFunctions(type is { } known ? [Function("Any", ArgumentType.Numerical, known)] : []);
        using var rig = new LinkRig(level);

        Assert.AreEqual(expected, rig.Find(volume).Length);
        Assert.AreEqual(expected, rig.Find(door).Length);
    }

    [TestMethod]
    public void AVolumeThatAnEventNamesHasALink_ButNoneToItself()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        BoxVolumeInstance named = Place(room, new BoxVolumeInstance { LuaName = "volume_1", Size = new Vector3(1024.0f) });
        var set = new VolumeEventSet { Name = "Set" };

        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeEnter].Nodes = [Node("\"volume_1\"")];
        level.Settings.VolumeEventSets.Add(set);
        named.EventSet = set;

        BoxVolumeInstance volume = Place(room, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);
        using var functions = new KnownFunctions(Function("Any", ArgumentType.Volumes));
        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(named), (volume, named));
    }

    internal static void AssertLinks((ObjectInstance From, ObjectInstance To)[] links, params (ObjectInstance From, ObjectInstance To)[] expected)
        => CollectionAssert.AreEquivalent(expected, links);

    private static NodeFunction Function(string signature, params ArgumentType[] arguments)
    {
        var function = new NodeFunction { Signature = signature };

        function.Arguments.AddRange(arguments.Select(static type => new ArgumentLayout { Type = type }));

        return function;
    }

    private static TriggerNodeAction Node(params string[] arguments)
    {
        var node = new TriggerNodeAction { Function = "Any" };
        node.Arguments.AddRange(arguments.Select(static (value, index) => new TriggerNodeArgument { Name = $"a{index}", Value = value }));
        return node;
    }

    // The catalog of the nodes holds these functions until the end of a test.
    private sealed class KnownFunctions : IDisposable
    {
        private readonly NodeFunction[] _functions;

        public KnownFunctions(params NodeFunction[] functions)
        {
            _functions = functions;
            ScriptingUtils.NodeFunctions.AddRange(functions);
        }

        public void Dispose()
            => ScriptingUtils.NodeFunctions.RemoveAll(_functions.Contains);
    }
}
