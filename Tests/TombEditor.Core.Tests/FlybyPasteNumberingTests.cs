using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>
/// Pasted flyby cameras join a sequence of the level and continue its numbers in the order that they were copied in, wherever the cameras of the sequence are, and their cuts to one
/// another follow the new numbers.
/// </summary>
[TestClass]
public sealed class FlybyPasteNumberingTests
{
    [TestMethod]
    public void PastedCamerasContinueTheNumbersOfTheSequence()
    {
        Level level = Level.CreateSimpleLevel();
        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, default, "Other");
        level.Rooms[0].AddObject(level, Camera(3, 0));
        level.Rooms[1].AddObject(level, Camera(3, 6));
        level.Rooms[0].AddObject(level, Camera(4, 20));

        FlybyCameraInstance later = Camera(3, 9);
        FlybyCameraInstance earlier = Camera(1, 2);

        FlybyPasteNumbering.ContinueSequence(level, 3, [later, earlier]);

        Assert.AreEqual((3, 7), (earlier.Sequence, earlier.Number));
        Assert.AreEqual((3, 8), (later.Sequence, later.Number));
    }

    [TestMethod]
    public void ASequenceWithoutCamerasStartsAtZero()
    {
        Level level = Level.CreateSimpleLevel();
        FlybyCameraInstance camera = Camera(5, 12);

        FlybyPasteNumbering.ContinueSequence(level, 5, [camera]);

        Assert.AreEqual((5, 0), (camera.Sequence, camera.Number));
    }

    [TestMethod]
    public void ACutToAPastedCameraFollowsItsNewNumber_AndAnotherCutKeepsItsTarget()
    {
        Level level = Level.CreateSimpleLevel();
        level.Rooms[0].AddObject(level, Camera(0, 3));

        FlybyCameraInstance cut = Camera(0, 0, cutTarget: 2);
        FlybyCameraInstance target = Camera(0, 2);
        FlybyCameraInstance cutElsewhere = Camera(0, 4, cutTarget: 1);

        FlybyPasteNumbering.ContinueSequence(level, 0, [cut, target, cutElsewhere]);

        Assert.AreEqual((int)target.Number, (int)cut.Timer);
        Assert.AreEqual(1, (int)cutElsewhere.Timer);
    }

    private static FlybyCameraInstance Camera(ushort sequence, ushort number, short? cutTarget = null)
        => new() { Sequence = sequence, Number = number, Timer = cutTarget ?? 0, Flags = (ushort)(cutTarget is null ? 0 : FlybyPath.FlagCameraCut) };
}
