using System.Numerics;
using System.Reflection;
using TombLib.LevelData;

namespace TombLib.Tests;

/// <summary>
/// A trigger keeps the object or the room that it points to when that object is deleted. The deletion removes the triggers of a deleted object explicitly
/// (<see cref="Level.DeleteTriggersForObject"/>) and the undo restores them as they were, so deleting an object must not change their parameters.
/// </summary>
[TestClass]
public class TriggerParameterTests
{
    [TestMethod]
    public void ParametersKeepAnObjectThatIsRemovedAndDeleted()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) };
        var timerObject = new CameraInstance { Position = new Vector3(2560.0f, 0.0f, 1536.0f) };
        var extraObject = new CameraInstance { Position = new Vector3(3584.0f, 0.0f, 1536.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
        {
            TargetType = TriggerTargetType.Camera,
            Target = camera,
            Timer = timerObject,
            Extra = extraObject
        };

        room.AddObject(level, camera);
        room.AddObject(level, timerObject);
        room.AddObject(level, extraObject);
        room.AddObject(level, trigger);

        // RemoveObject also calls Delete() on the removed instance.
        foreach (var instance in new[] { camera, timerObject, extraObject })
            room.RemoveObject(level, instance);

        Assert.AreSame(camera, trigger.Target);
        Assert.AreSame(timerObject, trigger.Timer);
        Assert.AreSame(extraObject, trigger.Extra);
        Assert.IsTrue(trigger.IsPointingTo(camera));
    }

    [TestMethod]
    public void ParametersKeepARoomThatIsDeleted()
    {
        var level = Level.CreateSimpleLevel();
        var targetRoom = new Room(level, 4, 4, Vector3.Zero);
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
        {
            TargetType = TriggerTargetType.FlipMap,
            Target = targetRoom,
            Timer = targetRoom,
            Extra = targetRoom
        };

        level.Rooms[0].AddObject(level, trigger);
        targetRoom.Delete(level);

        Assert.AreSame(targetRoom, trigger.Target);
        Assert.AreSame(targetRoom, trigger.Timer);
        Assert.AreSame(targetRoom, trigger.Extra);
    }

    [TestMethod]
    public void TriggerIsNotRegisteredOnTheDeletedEventOfItsParameters()
    {
        var level = Level.CreateSimpleLevel();
        var firstCamera = new CameraInstance();
        var secondCamera = new CameraInstance();
        var firstRoom = new Room(level, 4, 4, Vector3.Zero);
        var secondRoom = new Room(level, 4, 4, Vector3.Zero);
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1));

        trigger.Target = firstCamera;
        trigger.Timer = firstRoom;
        trigger.Extra = firstCamera;
        trigger.Plugin = secondCamera;

        AssertNoHandlers(firstCamera, secondCamera, firstRoom, secondRoom);

        trigger.Target = secondCamera;
        trigger.Timer = secondRoom;
        trigger.Extra = null;
        trigger.Plugin = firstRoom;

        AssertNoHandlers(firstCamera, secondCamera, firstRoom, secondRoom);
    }

    private static void AssertNoHandlers(CameraInstance firstCamera, CameraInstance secondCamera, Room firstRoom, Room secondRoom)
    {
        foreach (var instance in new object[] { firstCamera, secondCamera })
            Assert.AreEqual(0, CountDeletedHandlers(instance, typeof(ObjectInstance)), instance.GetType().Name);

        foreach (var instance in new object[] { firstRoom, secondRoom })
            Assert.AreEqual(0, CountDeletedHandlers(instance, typeof(Room)), instance.GetType().Name);
    }

    // DeletedEvent is a field-like event, so the field of the same name holds the invocation list.
    private static int CountDeletedHandlers(object instance, Type declaringType)
    {
        var field = declaringType.GetField("DeletedEvent", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{declaringType.Name}.DeletedEvent has no backing field; the test has to follow the change.");

        return (field.GetValue(instance) as Delegate)?.GetInvocationList().Length ?? 0;
    }
}
