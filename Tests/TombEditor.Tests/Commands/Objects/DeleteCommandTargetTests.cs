using System.Numerics;
using TombEditor.Commands.Objects;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>
/// What the Delete command deletes (<see cref="DeleteCommandTarget"/>): in the 2D map an object that the user picks in the selected room, not the selected rooms.
/// </summary>
[TestClass]
public class DeleteCommandTargetTests
{
    [TestMethod]
    public void InTheMap_AnObjectOfTheSelectedRoomIsDeleted_NotTheRoom()
    {
        (Room hall, _, LightInstance light, _) = CreateLevel();

        Assert.IsTrue(DeleteCommandTarget.IsSelectedObject(EditorMode.Map2D, light, hall));
    }

    [TestMethod]
    public void InTheMap_AnObjectLeftSelectedInAnotherRoom_LeavesTheSelectedRoomsToDelete()
    {
        (_, Room annex, LightInstance light, _) = CreateLevel();

        Assert.IsFalse(DeleteCommandTarget.IsSelectedObject(EditorMode.Map2D, light, annex));
        Assert.IsFalse(DeleteCommandTarget.IsSelectedObject(EditorMode.Map2D, null, annex));
    }

    [TestMethod]
    public void InTheMap_APortalOrATriggerIsDeleted_WhicheverRoomIsSelected()
    {
        (_, Room annex, _, TriggerInstance trigger) = CreateLevel();

        Assert.IsTrue(DeleteCommandTarget.IsSelectedObject(EditorMode.Map2D, trigger, annex));
    }

    [TestMethod]
    public void OutsideTheMap_TheSelectedObjectIsDeleted_WhicheverRoomIsSelected()
    {
        (_, Room annex, LightInstance light, _) = CreateLevel();

        Assert.IsTrue(DeleteCommandTarget.IsSelectedObject(EditorMode.Geometry, light, annex));
        Assert.IsFalse(DeleteCommandTarget.IsSelectedObject(EditorMode.Geometry, null, annex));
    }

    // A hall with a light and a trigger, and an annex.
    private static (Room Hall, Room Annex, LightInstance Light, TriggerInstance Trigger) CreateLevel()
    {
        Level level = Level.CreateSimpleLevel();
        Room hall = level.Rooms[0];
        var annex = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Annex");

        level.AssignRoomToFree(annex);

        var light = new LightInstance(LightType.Point) { Position = new Vector3(2048.0f, 512.0f, 2048.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2));

        hall.AddObject(level, light);
        hall.AddObject(level, trigger);

        return (hall, annex, light, trigger);
    }
}
