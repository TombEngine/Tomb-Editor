using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Lighting.Objects;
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
        (StaticInstance instance, LitModel mesh) = CreateStatic();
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
        (StaticInstance instance, LitModel mesh) = CreateStatic();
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
        (StaticInstance instance, LitModel mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);

        Frame(objects, instance, mesh);
        instance.Room.Properties.AmbientLight *= 0.5f;

        CollectionAssert.AreEqual(Whole(instance, mesh), Frame(objects, instance, mesh, isUnlimited: true)!.Colors);
        Assert.IsFalse(objects.IsUnfinished);
    }

    [TestMethod]
    public void AnObjectThatIsNotDrawnForLong_IsForgotten()
    {
        (StaticInstance instance, LitModel mesh) = CreateStatic();
        var objects = new RoomLitObjects(TimeSpan.Zero);

        Frame(objects, instance, mesh, isUnlimited: true);

        for (int frame = 0; frame < RoomLitObjects.RememberedFrames; frame++)
            Assert.AreEqual(0, objects.BeginFrame(isUnlimited: false).Count);

        CollectionAssert.AreEqual(new ObjectInstance[] { instance }, objects.BeginFrame(isUnlimited: false).ToArray());
        Assert.AreEqual(0, objects.BeginFrame(isUnlimited: false).Count);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AMoveableIsLitAgain_OnlyWhenSomethingThatLightsItChanges(TRVersion.Game version)
    {
        (StaticInstance merged, LitModel model) = CreateStatic(version);
        Room room = merged.Room;
        Level level = room.Level;
        var moveable = new MoveableInstance { WadObjectId = new WadMoveableId(50), Position = merged.Position };
        var far = new LightInstance(LightType.Point) { Position = new Vector3(12.0f, 1.0f, 12.0f) * Level.SectorSizeUnit, OuterRange = 2.0f };
        var objects = new RoomLitObjects(TimeSpan.Zero);

        room.AddObject(level, moveable);
        room.AddObject(level, far);

        RoomLitObjects.ObjectColors first = Light();
        Assert.AreSame(first, Light(), "Nothing changed.");

        far.Position += Vector3.UnitX;
        Assert.AreSame(first, Light(), "The light is too far away.");

        room.Objects.OfType<LightInstance>().First().Position += Vector3.UnitX;
        RoomLitObjects.ObjectColors second = Light();
        Assert.AreNotSame(first, second);

        moveable.Position += Vector3.UnitX;
        RoomLitObjects.ObjectColors third = Light();
        Assert.AreNotSame(second, third);

        room.Properties.AmbientLight *= 0.5f;
        Assert.AreNotSame(third, Light());

        RoomLitObjects.ObjectColors Light()
        {
            objects.BeginFrame(isUnlimited: true);
            return objects.Get(moveable, model)!;
        }
    }

    [TestMethod]
    public void TheLightsOfOtherRooms_ReachObjectsOfTombEngine_ThroughTwoPortals()
    {
        Assert.IsTrue(IsLitFrom(TRVersion.Game.TombEngine, rooms: 1));
        Assert.IsTrue(IsLitFrom(TRVersion.Game.TombEngine, rooms: 2));
        Assert.IsFalse(IsLitFrom(TRVersion.Game.TombEngine, rooms: 3));
        Assert.IsFalse(IsLitFrom(TRVersion.Game.TR4, rooms: 1));

        static bool IsLitFrom(TRVersion.Game version, int rooms)
        {
            Level level = Level.CreateSimpleLevel(version);
            Room room = level.Rooms[0];
            Room last = room;

            for (int i = 1; i <= rooms; i++)
            {
                var next = new Room(level, 20, 20, Vector3.One) { Position = new VectorInt3(18 * i, 0, 0) };

                level.Rooms[i] = next;
                last.AddObject(level, new PortalInstance(new RectangleInt2(last.NumXSectors - 1, 5, last.NumXSectors - 1, 6), PortalDirection.WallPositiveX, next));
                last = next;
            }

            var light = new LightInstance(LightType.Point) { OuterRange = 2.0f };

            last.AddObject(level, light);
            light.Position = room.WorldPos - last.WorldPos;

            var lights = new GameLightCollector();

            lights.BeginFrame();
            RoomGameLights found = lights.Of(room);
            Assert.AreSame(found, lights.Of(room));
            Assert.IsTrue(found.Lights.All(static known => known.IsOfNeighbor));
            return found.Lights.Length > 0;
        }
    }

    private static RoomLitObjects.ObjectColors? Frame(RoomLitObjects objects, StaticInstance instance, LitModel mesh, bool isUnlimited = false)
    {
        objects.BeginFrame(isUnlimited);
        return objects.Get(instance, mesh);
    }

    private static Vector3[] Whole(StaticInstance instance, LitModel mesh)
    {
        ObjectVertexLight light = ObjectVertexLight.OfStatic(instance, mesh.Parts[0].Mesh, new RoomLightState(instance.Room))!;
        var colors = new Vector3[light.VertexCount];

        light.Calculate(0, colors);
        light.Join(colors, earlier: null);
        return colors;
    }

    // A merged static mesh whose vertices take a few steps, with a light that reaches some of them.
    private static (StaticInstance Instance, LitModel Mesh) CreateStatic(TRVersion.Game version = TRVersion.Game.TombEngine)
    {
        Level level = Level.CreateSimpleLevel(version);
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
        return (instance, new LitModel([new LitModel.Part(mesh, Matrix4x4.Identity, true)], Vector3.Zero));
    }
}
