using System.Linq;
using System.Numerics;
using TestSupport;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Triggers;

/// <summary>Which links the selected objects have, and where they start and end.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TriggerLinkFinderTests
{
    private static readonly Vector3 s_place = new(4608.0f, 256.0f, 2560.0f);

    [TestMethod]
    public void ATriggerHasALinkToWhatItActsOn_AndTheObjectOneFromEachOfItsTriggers()
    {
        Level level = Level.CreateSimpleLevel();
        MoveableInstance door = Place(level, new MoveableInstance());
        MoveableInstance other = Place(level, new MoveableInstance(), x: 9728.0f);
        TriggerInstance first = Trigger(level, new RectangleInt2(1, 1, 2, 3), door);
        Trigger(level, new RectangleInt2(5, 5, 5, 5), door);
        Trigger(level, new RectangleInt2(7, 7, 7, 7), other);

        TriggerLink link = TriggerLinkFinder.Find(level, [first]).Single();
        Assert.AreEqual(new Vector3(2.0f * 1024.0f, 32.0f, 2.5f * 1024.0f), link.From, "The middle of the area, a little above the floor.");
        Assert.AreEqual(door.WorldPosition, link.To);

        TriggerLink[] links = [.. TriggerLinkFinder.Find(level, [door])];
        Assert.AreEqual(2, links.Length);
        CollectionAssert.Contains(links, link);
        Assert.IsTrue(links.All(found => found.To == door.WorldPosition));

        Assert.AreEqual(0, TriggerLinkFinder.Find(level, []).Count);
        Assert.AreEqual(0, TriggerLinkFinder.Find(level, [Place(level, new MoveableInstance())]).Count, "An object without a trigger.");
    }

    [TestMethod]
    public void EveryKindOfTargetWithAPlaceHasALink_AndTheOthersHaveNone()
    {
        Level level = Level.CreateSimpleLevel();
        PositionBasedObjectInstance[] placed = [new MoveableInstance(), new StaticInstance(), new CameraInstance(), new SinkInstance(), new SoundSourceInstance()];

        foreach (PositionBasedObjectInstance instance in placed)
        {
            Place(level, instance);
            TriggerInstance trigger = Trigger(level, new RectangleInt2(1, 1, 1, 1), instance);

            Assert.AreEqual(1, TriggerLinkFinder.Find(level, [trigger]).Count, $"{instance.GetType()}");
            Assert.AreEqual(1, TriggerLinkFinder.Find(level, [instance]).Count, $"{instance.GetType()}");
            trigger.Room.RemoveObject(level, trigger);
        }

        foreach (ITriggerParameter? parameter in new ITriggerParameter?[] { null, new TriggerParameterUshort(3), new TriggerParameterString("x"), level.Rooms[0], new MoveableInstance() })
            Assert.AreEqual(0, TriggerLinkFinder.Find(level, [Trigger(level, new RectangleInt2(1, 1, 1, 1), parameter)]).Count, $"{parameter}");
    }

    [TestMethod]
    public void TheTimerAndTheExtraValueNameObjectsToo_AndTheSameObjectHasOneLink()
    {
        Level level = Level.CreateSimpleLevel();
        MoveableInstance target = Place(level, new MoveableInstance());
        MoveableInstance timer = Place(level, new MoveableInstance(), x: 6000.0f);
        MoveableInstance extra = Place(level, new MoveableInstance(), x: 7000.0f);
        TriggerInstance trigger = Trigger(level, new RectangleInt2(1, 1, 1, 1), target);

        trigger.TargetType = TriggerTargetType.ActionNg;
        (trigger.Timer, trigger.Extra) = (timer, extra);

        CollectionAssert.AreEquivalent(new[] { target.WorldPosition, timer.WorldPosition, extra.WorldPosition }, TriggerLinkFinder.Find(level, [trigger]).Select(static link => link.To).ToArray());
        Assert.AreEqual(extra.WorldPosition, TriggerLinkFinder.Find(level, [extra]).Single().To, "Only the selected one of the three.");

        (trigger.Timer, trigger.Extra) = (target, target);
        Trigger(level, new RectangleInt2(1, 1, 1, 1), target);

        Assert.AreEqual(1, TriggerLinkFinder.Find(level, [trigger]).Count);
        Assert.AreEqual(1, TriggerLinkFinder.Find(level, [target]).Count, "Two triggers of the same sectors.");
        Assert.AreEqual(1, TriggerLinkFinder.Find(level, [target, trigger]).Count, "Both ends are selected.");
    }

    [TestMethod]
    public void AFlybyTriggerHasALinkToTheFirstCameraOfItsSequence()
    {
        Level level = Level.CreateSimpleLevel();
        FlybyCameraInstance second = Place(level, new FlybyCameraInstance { Sequence = 2, Number = 5 }, x: 5000.0f);
        FlybyCameraInstance first = Place(level, new FlybyCameraInstance { Sequence = 2, Number = 1 }, x: 6000.0f);
        FlybyCameraInstance other = Place(level, new FlybyCameraInstance { Sequence = 3, Number = 0 }, x: 7000.0f);
        TriggerInstance trigger = Trigger(level, new RectangleInt2(1, 1, 1, 1), second);

        trigger.TargetType = TriggerTargetType.FlyByCamera;

        foreach (ObjectInstance selected in new ObjectInstance[] { trigger, first, second })
            Assert.AreEqual(first.WorldPosition, TriggerLinkFinder.Find(level, [selected]).Single().To, $"{selected}");

        Assert.AreEqual(0, TriggerLinkFinder.Find(level, [other]).Count);
    }

    [TestMethod]
    public void AGroupHasTheLinksOfItsObjects()
    {
        Level level = Level.CreateSimpleLevel();
        MoveableInstance first = Place(level, new MoveableInstance());
        MoveableInstance second = Place(level, new MoveableInstance(), x: 7000.0f);
        Trigger(level, new RectangleInt2(1, 1, 1, 1), first);
        Trigger(level, new RectangleInt2(1, 1, 1, 1), second);

        Assert.AreEqual(2, TriggerLinkFinder.Find(level, [new ObjectGroup([first, second])]).Count);
    }

    [TestMethod]
    public void TheTriggersOfOtherRoomsAndOfBothVersionsOfAFlippedRoomCount()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(level, new MoveableInstance());

        Room far = level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        far.Sectors[4, 4].Floor = new SectorSurface { XnZp = 512, XpZp = 512, XpZn = 0, XnZn = 0 };
        far.AddObject(level, new TriggerInstance(new RectangleInt2(4, 4, 4, 4)) { Target = door });

        Room flipped = level.Rooms[2] = new Room(level, 20, 20, Vector3.One, "Flipped") { WorldPos = room.WorldPos };
        (room.AlternateRoom, flipped.AlternateBaseRoom, room.AlternateGroup, flipped.AlternateGroup) = (flipped, room, 1, 1);

        Trigger(level, new RectangleInt2(1, 1, 1, 1), door);
        flipped.AddObject(level, new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = door });

        TriggerLink[] links = [.. TriggerLinkFinder.Find(level, [door])];
        Assert.AreEqual(2, links.Length, "The two versions have the same trigger at the same place.");
        Assert.AreEqual(1, links.Count(static link => link.From == new Vector3(20480.0f + 4608.0f, 1024.0f + 256.0f + 32.0f, 4608.0f)));
    }

    [TestMethod]
    public void ALinkEndsAtTheMiddleOfTheModel()
    {
        Level level = Level.CreateSimpleLevel();
        var model = new WadStatic(new WadStaticId(1)) { Mesh = new WadMesh { BoundingBox = new BoundingBox(Vector3.Zero, new Vector3(100.0f)) }, CollisionBox = new BoundingBox(Vector3.Zero, new Vector3(0.0f, 800.0f, 0.0f)) };
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Statics.Add(model.Id, model);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));

        StaticInstance instance = Place(level, new StaticInstance { WadObjectId = model.Id });
        Trigger(level, new RectangleInt2(1, 1, 1, 1), instance);

        Assert.AreEqual(instance.WorldPosition + new Vector3(0.0f, 400.0f, 0.0f), TriggerLinkFinder.Find(level, [instance]).Single().To);
    }

    [TestMethod]
    public void AnEventActsOnTheObjectsThatItsNodesName()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        MoveableInstance door = Place(level, new MoveableInstance { LuaName = "door_1" });
        MoveableInstance lamp = Place(level, new MoveableInstance { LuaName = "lamp_1" }, x: 7000.0f);
        MoveableInstance last = Place(level, new MoveableInstance { LuaName = "last_1" }, x: 8000.0f);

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

        BoxVolumeInstance volume = Place(level, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);
        TriggerInstance trigger = Trigger(level, new RectangleInt2(1, 1, 1, 1), new TriggerParameterString("Set"));
        (trigger.TargetType, trigger.Timer) = (TriggerTargetType.VolumeEvent, new TriggerParameterUshort((ushort)EventType.OnVolumeEnter));

        AssertEnds(TriggerLinkFinder.Find(level, [volume]), volume.WorldPosition, door, lamp, last);
        AssertEnds(TriggerLinkFinder.Find(level, [trigger]), new Vector3(1536.0f, 32.0f, 1536.0f), door, lamp);
        Assert.AreEqual(2, TriggerLinkFinder.Find(level, [door]).Count, "From the volume and from the trigger.");
        Assert.AreEqual(1, TriggerLinkFinder.Find(level, [last]).Count, "The trigger runs another event.");

        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.LevelScript;
        Assert.AreEqual(0, TriggerLinkFinder.Find(level, [trigger]).Count, "What a script does is not known.");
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
        MoveableInstance door = Place(level, new MoveableInstance { LuaName = "door_1" });
        var set = new VolumeEventSet { Name = "door_1" };

        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeEnter].Nodes = [Node("1", "\"door_1\"", "\"door_1\"")];
        level.Settings.VolumeEventSets.Add(set);

        BoxVolumeInstance volume = Place(level, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);

        // The third argument of the node is one more than the function has.
        using var functions = new KnownFunctions(type is { } known ? [Function("Any", ArgumentType.Numerical, known)] : []);

        Assert.AreEqual(expected, TriggerLinkFinder.Find(level, [volume]).Count);
        Assert.AreEqual(expected, TriggerLinkFinder.Find(level, [door]).Count);
    }

    [TestMethod]
    public void AVolumeThatAnEventNamesHasALink()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        BoxVolumeInstance named = Place(level, new BoxVolumeInstance { LuaName = "volume_1", Size = new Vector3(1024.0f) });
        var set = new VolumeEventSet { Name = "Set" };

        set.Events[EventType.OnVolumeEnter].Mode = EventSetMode.NodeEditor;
        set.Events[EventType.OnVolumeEnter].Nodes = [Node("\"volume_1\"")];
        level.Settings.VolumeEventSets.Add(set);

        BoxVolumeInstance volume = Place(level, new BoxVolumeInstance { EventSet = set, Size = new Vector3(1024.0f) }, x: 3000.0f);
        using var functions = new KnownFunctions(Function("Any", ArgumentType.Volumes));

        AssertEnds(TriggerLinkFinder.Find(level, [named]), volume.WorldPosition, named);
    }

    [TestMethod]
    public void TheRoomsAreNotSearchedForALight()
    {
        Level level = Level.CreateSimpleLevel();
        LightInstance light = Place(level, new LightInstance(LightType.Point));

        // The editor makes no trigger with such a target. A search of the rooms would find it.
        TriggerInstance trigger = Trigger(level, new RectangleInt2(1, 1, 1, 1), light);

        Assert.AreEqual(0, TriggerLinkFinder.Find(level, [light]).Count);
        Assert.AreEqual(1, TriggerLinkFinder.Find(level, [light, trigger]).Count, "The trigger itself is selected.");
    }

    private static void AssertEnds(IReadOnlyList<TriggerLink> links, Vector3 from, params PositionBasedObjectInstance[] targets)
    {
        Assert.IsTrue(links.All(link => link.From == from));
        CollectionAssert.AreEquivalent(targets.Select(static target => target.WorldPosition).ToArray(), links.Select(static link => link.To).ToArray());
    }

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

    private static T Place<T>(Level level, T instance, float x = 4608.0f) where T : PositionBasedObjectInstance
    {
        instance.Position = s_place with { X = x };
        level.Rooms[0].AddObject(level, instance);
        return instance;
    }

    private static TriggerInstance Trigger(Level level, RectangleInt2 area, ITriggerParameter? target)
    {
        var trigger = new TriggerInstance(area) { Target = target };
        level.Rooms[0].AddObject(level, trigger);
        return trigger;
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
