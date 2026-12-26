using System.Numerics;
using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

/// <summary>How the light of objects is made over several frames.</summary>
[TestClass]
public sealed class RoomLitObjectsTests
{
    private const int StepsPerObject = 3;

    [TestMethod]
    public void ALightIsMadeInSteps_AndTheOldOneIsShownMeanwhile()
    {
        (StaticInstance instance, WadMesh mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);

        for (int frame = 1; frame < StepsPerObject; frame++)
        {
            Assert.IsNull(Frame(objects, instance, mesh));
            Assert.IsTrue(objects.IsUnfinished);
        }

        RoomLitObjects.ObjectColors? first = Frame(objects, instance, mesh);

        Assert.IsFalse(objects.IsUnfinished);
        CollectionAssert.AreEqual(Whole(instance, mesh), first!.Colors);
        Assert.AreSame(first, Frame(objects, instance, mesh), "Nothing changed.");

        instance.Room.Properties.AmbientLight *= 0.5f;

        for (int frame = 1; frame < StepsPerObject; frame++)
        {
            Assert.AreSame(first, Frame(objects, instance, mesh));
            Assert.IsTrue(objects.IsUnfinished);
        }

        CollectionAssert.AreEqual(Whole(instance, mesh), Frame(objects, instance, mesh)!.Colors);
        Assert.IsFalse(objects.IsUnfinished);
    }

    [TestMethod]
    public void ALightThatChangesInEachFrame_StillMovesOn_AndEndsRight()
    {
        (StaticInstance instance, WadMesh mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);
        var shown = new HashSet<RoomLitObjects.ObjectColors>(ReferenceEqualityComparer.Instance);

        for (int frame = 0; frame < 4 * StepsPerObject; frame++)
        {
            instance.Room.Properties.AmbientLight += new Vector3(0.01f);

            if (Frame(objects, instance, mesh) is { } colors)
                shown.Add(colors);

            Assert.IsTrue(objects.IsUnfinished);
        }

        Assert.AreEqual(4, shown.Count);

        RoomLitObjects.ObjectColors? last = null;

        for (int frame = 0; frame < 2 * StepsPerObject && objects.IsUnfinished; frame++)
            last = Frame(objects, instance, mesh);

        Assert.IsFalse(objects.IsUnfinished);
        CollectionAssert.AreEqual(Whole(instance, mesh), last!.Colors);
    }

    [TestMethod]
    public void AnUnlimitedFrame_HasTheRightLightAtOnce_AlsoInTheMiddleOfAnotherOne()
    {
        (StaticInstance instance, WadMesh mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);

        Frame(objects, instance, mesh);
        instance.Room.Properties.AmbientLight *= 0.5f;

        CollectionAssert.AreEqual(Whole(instance, mesh), Frame(objects, instance, mesh, isUnlimited: true)!.Colors);
        Assert.IsFalse(objects.IsUnfinished);
    }

    [TestMethod]
    public void AnObjectThatIsNotDrawnForLong_IsForgotten()
    {
        (StaticInstance instance, WadMesh mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);

        Frame(objects, instance, mesh, isUnlimited: true);

        for (int frame = 0; frame < RoomLitObjects.RememberedFrames; frame++)
            Assert.AreEqual(0, objects.BeginFrame(isUnlimited: false).Count);

        CollectionAssert.AreEqual(new ObjectInstance[] { instance }, objects.BeginFrame(isUnlimited: false).ToArray());
        Assert.AreEqual(0, objects.BeginFrame(isUnlimited: false).Count);
    }

    private static RoomLitObjects.ObjectColors? Frame(RoomLitObjects objects, StaticInstance instance, WadMesh mesh, bool isUnlimited = false)
    {
        objects.BeginFrame(isUnlimited);
        return objects.Get(instance, mesh);
    }

    private static Vector3[] Whole(StaticInstance instance, WadMesh mesh)
    {
        ObjectVertexLight light = ObjectVertexLight.OfStatic(instance, mesh, new RoomLightState(instance.Room))!;
        var colors = new Vector3[light.VertexCount];

        light.Calculate(0, colors);
        light.Join(colors, earlier: null);
        return colors;
    }

    // A merged static mesh whose vertices take a few steps, with a light that reaches some of them.
    private static (StaticInstance Instance, WadMesh Mesh) CreateStatic()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];
        var mesh = new WadMesh();

        for (int i = 0; i < ((StepsPerObject - 1) * RoomLitObjects.VerticesPerStep) + 10; i++)
        {
            mesh.VertexPositions.Add(new Vector3(i % 64 * 16.0f, 0.0f, i / 64 * 16.0f));
            mesh.VertexNormals.Add(Vector3.UnitY);
        }

        var instance = new StaticInstance { WadObjectId = new WadStaticId(1), Position = new Vector3(1.0f, 0.5f, 1.0f) * Level.SectorSizeUnit };

        level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(1, true, false, false, false, level.Settings));
        room.Properties.AmbientLight = new Vector3(0.4f);
        room.AddObject(level, instance);
        room.AddObject(level, new LightInstance(LightType.Point) { Position = new Vector3(1.5f, 1.0f, 1.5f) * Level.SectorSizeUnit, OuterRange = 2.0f });
        return (instance, mesh);
    }
}
