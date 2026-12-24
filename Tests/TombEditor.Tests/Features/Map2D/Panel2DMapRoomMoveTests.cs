using System.Numerics;
using System.Windows;
using TestSupport;
using TombEditor.Features.Map2D;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>A drag of rooms on the 2D map records how far the rooms moved, which is nothing while the drag copies them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class Panel2DMapRoomMoveTests
{
    [TestMethod]
    public void OnlyTheWayThatTheRoomsWent_IsUndone() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Editor editor = rig.Editor;
        var room = new Room(editor.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

        Array.Clear(editor.Level.Rooms);
        editor.Level.Rooms[0] = room;
        editor.SelectRoom(room);

        using var map = new Panel2DMap { Width = 480.0, Height = 400.0 };

        editor.GameVersionChange();
        map.Measure(new Size(480.0, 400.0));
        map.Arrange(new Rect(0.0, 0.0, 480.0, 400.0));
        map.UpdateLayout();

        // A copy is dragged once the way is longer than the scale, and none is here.
        map.ViewScale = 12.0f;

        var start = new Vector2(46.5f, 47.5f);

        // Ctrl is held, so nothing moves, and the way is too short for a drag of a copy.
        map.BeginRoomMove(room, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(1.0f, 0.0f)), copyMode: true);
        map.EndRoomMove();

        Assert.AreEqual(new VectorInt3(43, 0, 44), room.Position);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "No room moved.");

        // A drag that moves the room by three, with Ctrl held for the last sector.
        map.BeginRoomMove(room, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(2.0f, 0.0f)), copyMode: false);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(3.0f, 0.0f)), copyMode: false);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(4.0f, 0.0f)), copyMode: true);
        map.EndRoomMove();

        Assert.AreEqual(new VectorInt3(46, 0, 44), room.Position);

        editor.UndoManager.Undo();

        Assert.AreEqual(new VectorInt3(43, 0, 44), room.Position);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(new VectorInt3(46, 0, 44), room.Position);
    });
}
