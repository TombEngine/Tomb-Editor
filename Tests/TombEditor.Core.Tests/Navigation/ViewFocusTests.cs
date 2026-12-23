using System.Numerics;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Navigation;

/// <summary>
/// Where the camera of the editor looks to show a part of the level: the middle of an area between its lowest floor and its highest ceiling (walls left out), the point of an object, the
/// sectors of a trigger, in world units with the position of the room added.
/// </summary>
[TestClass]
public sealed class ViewFocusTests
{
    [TestMethod]
    public void AnAreaIsLookedAtInItsMiddle_BetweenItsLowestFloorAndHighestCeiling_LeavingWallsOut_AndFromCloserThanTheRoom()
    {
        Room room = CreateRoom();

        room.Sectors[3, 3].Floor.SetHeight(-512);
        room.Sectors[4, 3].Ceiling.SetHeight(4096);
        room.Sectors[2, 3].Type = SectorType.Wall;
        room.Sectors[2, 3].Floor.SetHeight(-2048);

        ViewFocus focus = ViewFocus.OfArea(room, new RectangleInt2(2, 3, 4, 3));

        // The room is at sector (2, 3) and 512 units up; the area spans x 2 to 4 and z 3, so its middle is 3.5 sectors and 3.5 sectors into the room.
        Assert.AreEqual(new Vector3(2048.0f + 3.5f * 1024.0f, 512.0f + (-512.0f + 4096.0f) / 2.0f, 3072.0f + 3.5f * 1024.0f), focus.Target);
        Assert.IsTrue(focus.Distance < ViewFocus.OfRoom(room).Distance, "Three sectors are shown from closer than a room of ten by ten.");
    }

    [TestMethod]
    public void AnObjectWithAPositionIsLookedAtFromThreeSectors_AndATriggerIsFramedByItsSectors()
    {
        var level = Level.CreateSimpleLevel();
        Room room = CreateRoom(level);
        var sink = new SinkInstance { Position = new Vector3(1536.0f, 256.0f, 2560.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(5, 6, 7, 8));

        room.AddObject(level, sink);
        room.AddObject(level, trigger);

        ViewFocus onSink = ViewFocus.OfObject(sink, room);

        Assert.AreEqual(new Vector3(2048.0f + 1536.0f, 512.0f + 256.0f, 3072.0f + 2560.0f), onSink.Target);
        Assert.AreEqual(3.0f * Level.SectorSizeUnit, onSink.Distance);
        Assert.AreEqual(ViewFocus.OfArea(room, trigger.Area), ViewFocus.OfObject(trigger, room));
    }

    private static Room CreateRoom(Level? level = null)
    {
        level ??= Level.CreateSimpleLevel();

        var room = new Room(level, 10, 10, Vector3.One) { Position = new VectorInt3(2, 512, 3) };

        level.Rooms[0] = room;

        return room;
    }
}
