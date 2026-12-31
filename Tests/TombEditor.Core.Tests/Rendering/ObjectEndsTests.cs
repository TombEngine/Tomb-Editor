using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Rendering;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

/// <summary>Where a line begins and ends that leads from one object to another.</summary>
[TestClass]
public sealed class ObjectEndsTests
{
    private static readonly Vector3 s_place = new(4608.0f, 256.0f, 2560.0f);

    [TestMethod]
    public void ATriggerIsLeftAtTheBorderOfItsSectors_ALittleAboveTheFloor()
    {
        Level level = Level.CreateSimpleLevel();
        Room far = level.Rooms[1] = new Room(level, 20, 20, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        var trigger = new TriggerInstance(new RectangleInt2(4, 4, 5, 4));
        SinkInstance sink = Place(far, new SinkInstance(), new Vector3(11.0f, 0.5f, 4.5f) * 1024.0f);

        far.Sectors[5, 4].Floor = new SectorSurface { XnZp = 512, XpZp = 512, XpZn = 0, XnZn = 0 };
        far.AddObject(level, trigger);

        // The middle is 6 sectors from the sink, and the border is 1 sector from the middle.
        Vector3 middle = far.WorldPos + new Vector3(5.0f * 1024.0f, 256.0f + 32.0f, 4.5f * 1024.0f);
        AssertEnds(Vector3.Lerp(middle, sink.WorldPosition, 1.0f / 6.0f), sink.WorldPosition, far, trigger, sink);

        // Above the sectors there is no border.
        sink.Position = new Vector3(5.5f, 3.0f, 4.5f) * 1024.0f;
        AssertEnds(middle, sink.WorldPosition, far, trigger, sink);
    }

    [TestMethod]
    public void AModelIsReachedAtItsBox_HoweverItIsTurned()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var model = new WadStatic(new WadStaticId(1)) { Mesh = new WadMesh { BoundingBox = new BoundingBox(Vector3.Zero, new Vector3(100.0f)) }, CollisionBox = new BoundingBox(new Vector3(-100.0f, 0.0f, -300.0f), new Vector3(100.0f, 800.0f, 300.0f)) };
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        wad.Statics.Add(model.Id, model);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));

        StaticInstance box = Place(room, new StaticInstance { WadObjectId = model.Id }, s_place);
        SinkInstance sink = Place(room, new SinkInstance(), s_place + new Vector3(2000.0f, 400.0f, 0.0f));
        Vector3 middle = box.WorldPosition + new Vector3(0.0f, 400.0f, 0.0f);

        AssertEnds(sink.WorldPosition, middle + new Vector3(100.0f, 0.0f, 0.0f), room, sink, box);
        box.RotationY = 90.0f;
        AssertEnds(sink.WorldPosition, middle + new Vector3(300.0f, 0.0f, 0.0f), room, sink, box);
        AssertEnds(middle + new Vector3(300.0f, 0.0f, 0.0f), sink.WorldPosition, room, box, sink);

        // Two that are in each other: from middle to middle.
        sink.Position = s_place + new Vector3(50.0f, 400.0f, 0.0f);
        AssertEnds(sink.WorldPosition, middle, room, sink, box);

        box.RotationY = 0.0f;

        StaticInstance second = Place(room, new StaticInstance { WadObjectId = model.Id }, s_place + new Vector3(150.0f, 0.0f, 0.0f));
        AssertEnds(middle, middle + new Vector3(150.0f, 0.0f, 0.0f), room, box, second);
    }

    [TestMethod]
    public void OneEndCanBeAPlace_AndWithoutTheObjectThereIsNoLine()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        SinkInstance sink = Place(room, new SinkInstance(), s_place);
        var line = new MarkLine(new Vector3(1.0f, 2.0f, 3.0f), new Vector3(4.0f, 5.0f, 6.0f), Vector4.One) { ToObject = sink };

        room.WorldPos = new VectorInt3(1024, 0, 0);
        Assert.IsTrue(line.TryGetEnds(room, out Vector3 from, out Vector3 to));
        Assert.AreEqual((new Vector3(1025.0f, 2.0f, 3.0f), sink.WorldPosition), (from, to));

        Assert.IsFalse((line with { FromObject = sink }).TryGetEnds(room, out _, out _), "An object and itself.");
        Assert.IsTrue((line with { ToObject = null }).TryGetEnds(room, out _, out to));
        Assert.AreEqual(new Vector3(1028.0f, 5.0f, 6.0f), to);

        room.RemoveObject(level, sink);
        Assert.IsFalse(line.TryGetEnds(room, out _, out _));
    }

    private static void AssertEnds(Vector3 from, Vector3 to, Room room, ObjectInstance fromObject, ObjectInstance toObject)
    {
        var line = new MarkLine(default, default, Vector4.One) { FromObject = fromObject, ToObject = toObject, Style = new LevelLineStyle() };

        Assert.IsTrue(line.TryGetEnds(room, out Vector3 start, out Vector3 end));
        Assert.IsTrue(Vector3.Distance(from, start) < 0.1f, $"{start} instead of {from}.");
        Assert.IsTrue(Vector3.Distance(to, end) < 0.1f, $"{end} instead of {to}.");
    }

    private static T Place<T>(Room room, T instance, Vector3 position) where T : PositionBasedObjectInstance
    {
        instance.Position = position;
        room.AddObject(room.Level, instance);

        return instance;
    }
}
