using TombEditor.FlybyCameras;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.FlybyCameras;

/// <summary>
/// The dialog of a flyby camera steps through the cameras of its sequence. It counts the cameras that really changed, writes the edits only when they are accepted, and keeps the
/// order of the start while numbers and sequences change.
/// </summary>
[TestClass]
public sealed class FlybyCameraEditSessionTests
{
    private static readonly FlybyCameraValues s_edited = new(4, 5, -6, 0x8001, 7.5f, 30.0f, 20.0f, -10.0f, 300.0f, DofMode.Back, 1000.0f, 2000.0f, 0.5f);

    [TestMethod]
    public void ItStepsThroughTheSequenceInTheOrderOfTheNumbers()
    {
        (Level level, FlybyCameraInstance[] cameras) = CreateSequence();
        var session = new FlybyCameraEditSession(level, cameras[1]);

        CollectionAssert.AreEqual(cameras, session.Cameras.ToArray(), "The cameras of the other sequence are not among them.");
        Assert.AreSame(cameras[1], session.Current);

        session.MovePrevious();
        Assert.AreSame(cameras[0], session.Current);
        Assert.IsFalse(session.HasPrevious);

        session.MovePrevious();
        Assert.AreSame(cameras[0], session.Current, "There is nothing before the first camera.");

        session.MoveNext();
        session.MoveNext();
        Assert.AreSame(cameras[2], session.Current);
        Assert.IsFalse(session.HasNext);

        session.MoveNext();
        Assert.AreSame(cameras[2], session.Current, "There is nothing after the last camera.");
    }

    [TestMethod]
    public void ACameraThatGetsAnotherNumberAndSequenceKeepsItsPlace()
    {
        (Level level, FlybyCameraInstance[] cameras) = CreateSequence();
        var session = new FlybyCameraEditSession(level, cameras[0]);

        session.Edit(FlybyCameraValues.Of(cameras[0]) with { Number = 200, Sequence = 9 });
        session.MoveNext();
        Assert.AreSame(cameras[1], session.Current);

        session.MovePrevious();
        Assert.AreSame(cameras[0], session.Current);
        CollectionAssert.AreEqual(new[] { cameras[0] }, session.ChangedCameras.ToArray());
    }

    [TestMethod]
    public void TheEditsReachTheCamerasWhenTheyAreAccepted()
    {
        (Level level, FlybyCameraInstance[] cameras) = CreateSequence();
        FlybyCameraValues[] before = ReadValues(cameras);
        FlybyCameraEditSession session = EditTheFirstAndTheLast(level, cameras);

        CollectionAssert.AreEqual(before, ReadValues(cameras), "The level has the old values until then.");

        session.MovePrevious();
        session.MovePrevious();
        Assert.AreEqual(s_edited, session.CurrentValues, "The edits are there when the dialog comes back to the camera.");

        session.Accept();

        CollectionAssert.AreEqual(new[] { s_edited, before[1], s_edited }, ReadValues(cameras));
        CollectionAssert.AreEqual(new[] { cameras[0], cameras[2] }, session.ChangedCameras.ToArray(), "A camera that was only passed is not changed.");
    }

    [TestMethod]
    public void OnlyTheCurrentCameraShowsItsEditedView_UntilTheDialogLeavesIt()
    {
        (Level level, FlybyCameraInstance[] cameras) = CreateSequence();
        FlybyCameraValues[] before = ReadValues(cameras);
        var session = new FlybyCameraEditSession(level, cameras[0]);

        session.Edit(s_edited);
        session.ShowEditedView();

        FlybyCameraValues shown = s_edited with { Sequence = before[0].Sequence, Number = before[0].Number, Timer = before[0].Timer, Flags = before[0].Flags, Speed = before[0].Speed };
        Assert.AreEqual(shown, FlybyCameraValues.Of(cameras[0]), "The preview does not move the camera in the sequence.");

        session.MoveNext();
        CollectionAssert.AreEqual(before, ReadValues(cameras));

        session.MovePrevious();
        session.ShowEditedView();
        Assert.AreEqual(shown, FlybyCameraValues.Of(cameras[0]));

        session.Restore();
        CollectionAssert.AreEqual(before, ReadValues(cameras));
    }

    [TestMethod]
    public void TheRoundingOfTheNumberBoxesIsNoChange_AndLeavesTheCameraExactlyAsItWas()
    {
        (Level level, FlybyCameraInstance[] cameras) = CreateSequence();
        FlybyCameraInstance camera = cameras[0];
        camera.DofDistance = 123456.79f;
        camera.RotationY = 359.99997f;
        FlybyCameraValues before = FlybyCameraValues.Of(camera);
        var session = new FlybyCameraEditSession(level, camera);

        session.Edit(before with { DofDistance = (float)(decimal)before.DofDistance, RotationY = (float)(decimal)before.RotationY });

        Assert.AreNotEqual(before.DofDistance, (float)(decimal)before.DofDistance, "The value is one that a number box rounds.");
        session.Accept();

        Assert.AreEqual(0, session.ChangedCameras.Count);
        Assert.AreEqual(before, FlybyCameraValues.Of(camera));
    }

    [TestMethod]
    public void ACameraThatIsInNoRoomIsEditedAlone()
    {
        (Level level, _) = CreateSequence();
        var camera = new FlybyCameraInstance { Sequence = 1 };
        var session = new FlybyCameraEditSession(level, camera);

        Assert.AreSame(camera, session.Current);
        Assert.AreEqual(1, session.Cameras.Count);
    }

    private static FlybyCameraEditSession EditTheFirstAndTheLast(Level level, FlybyCameraInstance[] cameras)
    {
        var session = new FlybyCameraEditSession(level, cameras[0]);

        session.Edit(s_edited);
        session.MoveNext();
        session.MoveNext();
        session.Edit(s_edited);

        return session;
    }

    private static FlybyCameraValues[] ReadValues(FlybyCameraInstance[] cameras)
        => [.. cameras.Select(FlybyCameraValues.Of)];

    // Three cameras of sequence 1 over two rooms, placed out of order, and one of sequence 2.
    private static (Level Level, FlybyCameraInstance[] Cameras) CreateSequence()
    {
        var level = new Level();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        Room first = AddRoom(level, 0);
        Room second = AddRoom(level, 1);

        FlybyCameraInstance[] cameras = [.. Enumerable.Range(0, 3).Select(number => new FlybyCameraInstance { Sequence = 1, Number = (ushort)(number * 2), Speed = 1.0f + number })];

        second.AddObject(level, cameras[0]);
        first.AddObject(level, cameras[2]);
        first.AddObject(level, cameras[1]);
        first.AddObject(level, new FlybyCameraInstance { Sequence = 2, Number = 1 });

        return (level, cameras);
    }

    private static Room AddRoom(Level level, int index)
    {
        var room = new Room(level, 8, 8, level.Settings.DefaultAmbientLight, "Room " + index);
        level.Rooms[index] = room;

        return room;
    }
}
