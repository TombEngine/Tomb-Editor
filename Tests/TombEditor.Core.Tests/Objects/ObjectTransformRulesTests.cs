using System.Numerics;
using TombEditor.Lighting;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Objects;

/// <summary>The rules for the position, the angle and the size of a dragged object, and the rooms that its lighting reaches.</summary>
[TestClass]
public sealed class ObjectTransformRulesTests
{
    [TestMethod]
    public void APositionIsRounded_OnTheAxesOnWhichTheObjectMoves()
        => Assert.AreEqual(new Vector3(1024.0f, 5.0f, 300.0f), ObjectMovement.Snap(new Vector3(900.0f, 5.0f, 300.0f), new Vector3(7.0f, 5.0f, 9.0f), new Vector3(512.0f, 128.0f, 0.0f)));

    [TestMethod]
    [DataRow(1024.0f, 1024.0f, true)]
    [DataRow(1023.0f, 1024.0f, false, DisplayName = "On the border wall")]
    [DataRow(-1.0f, 1024.0f, false, DisplayName = "Before the room")]
    [DataRow(1024.0f, 5120.0f, false, DisplayName = "Behind the room")]
    [DataRow(2048.0f, 2048.0f, false, DisplayName = "On an inner wall")]
    public void AnObjectStandsOnTheSectorsThatAreNoWalls(float x, float z, bool isInside)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var room = new Room(level, 5, 5, Vector3.Zero);

        room.Sectors[2, 2].Type = SectorType.Wall;

        Assert.AreEqual(isInside, ObjectMovement.IsInside(room, new Vector3(x, 0.0f, z)));
    }

    [TestMethod]
    public void AnObjectTurnsAroundTheAxesThatItHas()
    {
        var light = new LightInstance(LightType.Spot);

        ObjectAngles.Set(light, RotationAxis.X, 10.0f);
        ObjectAngles.Set(light, RotationAxis.Y, 20.0f);
        ObjectAngles.Set(light, RotationAxis.Roll, 30.0f);

        Assert.AreEqual(10.0f, ObjectAngles.Get(light, RotationAxis.X));
        Assert.AreEqual(20.0f, ObjectAngles.Get(light, RotationAxis.Y));
        Assert.IsNull(ObjectAngles.Get(light, RotationAxis.Roll));

        var geometry = new ImportedGeometryInstance();

        ObjectAngles.Set(geometry, RotationAxis.Roll, 30.0f);

        Assert.AreEqual(30.0f, ObjectAngles.Get(geometry, RotationAxis.Roll));
        Assert.AreEqual(0.0f, ObjectAngles.Get(geometry, RotationAxis.Y));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheObjectsOfAGroup_TurnWhereTheyAre_OrAroundTheGroup(bool aroundGroup)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var room = new Room(level, 8, 8, Vector3.Zero);
        var first = new ImportedGeometryInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f) };
        var second = new ImportedGeometryInstance { Position = new Vector3(4096.0f, 0.0f, 2048.0f) };

        room.AddObject(level, first);
        room.AddObject(level, second);

        ObjectAngles.Set(new ObjectGroup([first, second]), RotationAxis.Y, 180.0f, aroundGroup);

        Assert.AreEqual(180.0f, second.RotationY);
        Assert.AreEqual(aroundGroup ? 0.0f : 4096.0f, second.Position.X, 0.01f);
    }

    [TestMethod]
    [DataRow(1.7f, 0.0, 1.7f)]
    [DataRow(1.7f, 1.5, 1.5f)]
    [DataRow(3.1f, 2.0, 4.0f)]
    [DataRow(0.0001f, 0.0, 1 / 64.0f)]
    [DataRow(200.0f, 2.0, 128.0f)]
    public void AScaleIsRoundedToAPower_AndLimited(float scale, double powersOf, float expected)
        => Assert.AreEqual(expected, ObjectSizes.LimitScale(scale, powersOf), 0.0001f);

    [TestMethod]
    [DataRow(1024.0f, 1100.0f, 512.0f, 2048.0f, DisplayName = "Longer")]
    [DataRow(1024.0f, -500.0f, 512.0f, 512.0f, DisplayName = "Shorter")]
    [DataRow(700.0f, 200.0f, 512.0f, 700.0f, DisplayName = "Less than half a step changes nothing")]
    [DataRow(700.0f, 300.0f, 512.0f, 1024.0f, DisplayName = "An edge off the grid goes to it")]
    [DataRow(700.0f, 10.4f, 1.0f, 710.0f, DisplayName = "The smallest step")]
    [DataRow(1024.0f, -9000.0f, 512.0f, 512.0f, DisplayName = "One step stays")]
    [DataRow(100.0f, -9000.0f, 512.0f, 100.0f, DisplayName = "An edge below one step does not get shorter")]
    public void AnEdgeOfABoxChangesInSteps(float edge, float distance, float step, float expected)
        => Assert.AreEqual(expected, ObjectSizes.ChangeEdge(edge, distance, step));

    [TestMethod]
    public void TheRoomsOfTheLightsAreLit_EachOnce()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var room = new Room(level, 5, 5, Vector3.Zero);
        var other = new Room(level, 5, 5, Vector3.Zero);
        LightInstance[] lights = [new(LightType.Point), new(LightType.Point), new(LightType.Point)];
        var camera = new CameraInstance();

        room.AddObject(level, lights[0]);
        room.AddObject(level, lights[1]);
        other.AddObject(level, lights[2]);
        room.AddObject(level, camera);

        CollectionAssert.AreEqual(new[] { room }, LitRooms.Of(lights[0]).ToArray());
        CollectionAssert.AreEqual(new[] { room, other }, LitRooms.Of(new ObjectGroup([camera, .. lights])).ToArray());
        Assert.IsFalse(LitRooms.Of(camera).Any());
    }
}
