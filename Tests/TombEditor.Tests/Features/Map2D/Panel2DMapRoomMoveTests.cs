using System.Numerics;
using System.Windows;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Documents;
using TombEditor.Features.Map2D;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>A drag of rooms on the 2D map records how far the rooms moved, which is nothing while the drag copies them. A copy keeps the place under the pointer that was picked.</summary>
[TestClass]
[DoNotParallelize]
public sealed class Panel2DMapRoomMoveTests
{
    [TestMethod]
    public void OnlyTheWayThatTheRoomsWent_IsUndone() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        var room = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

        using Panel2DMap map = CreateMap(workspace, room);

        // A copy is dragged once the way is longer than the scale, and none is here.
        map.ViewScale = 12.0f;

        var start = new Vector2(46.5f, 47.5f);

        // Ctrl is held, so nothing moves, and the way is too short for a drag of a copy.
        map.BeginRoomMove(room, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(1.0f, 0.0f)), copyMode: true);
        map.EndRoomMove();

        Assert.AreEqual(new VectorInt3(43, 0, 44), room.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible, "No room moved.");

        // A drag that moves the room by three, with Ctrl held for the last sector.
        map.BeginRoomMove(room, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(2.0f, 0.0f)), copyMode: false);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(3.0f, 0.0f)), copyMode: false);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(4.0f, 0.0f)), copyMode: true);
        map.EndRoomMove();

        Assert.AreEqual(new VectorInt3(46, 0, 44), room.Position);

        workspace.Undo.Undo();

        Assert.AreEqual(new VectorInt3(43, 0, 44), room.Position);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(new VectorInt3(46, 0, 44), room.Position);
    });

    [TestMethod]
    [DataRow(1.0f, 2, DisplayName = "One room, small map, two steps")]
    [DataRow(1.0f, 20, DisplayName = "One room, small map, many steps")]
    [DataRow(12.0f, 3, DisplayName = "One room, large map, few steps")]
    [DataRow(12.0f, 40, DisplayName = "One room, large map, many steps")]
    public void ACopyOfARoomLandsAsFarFromItAsThePointerWent(float scale, int steps) => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        var room = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

        using Panel2DMap map = CreateMap(workspace, room);

        map.ViewScale = scale;

        AssertCopyFollows(map, workspace, room, [room], new Vector2(20.0f, 10.0f), steps);
        Assert.AreEqual(new VectorInt3(43, 0, 44), room.Position);
    });

    [TestMethod]
    public void ACopyOfSeveralRoomsLandsAsFarFromThemAsThePointerWent_AlsoAfterTheyWereMoved() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        Workspace workspace = rig.Workspace;
        var first = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };
        var second = new Room(workspace.Level, 6, 6, Vector3.One) { Position = new VectorInt3(20, 0, 30) };

        using Panel2DMap map = CreateMap(workspace, first, second);

        workspace.Selection.SelectRooms([first, second]);

        // The rooms go by three sectors before Ctrl is pressed.
        var start = new Vector2(46.5f, 47.5f);

        map.BeginRoomMove(first, start);
        map.MoveRooms(map.ToVisualCoord(start + new Vector2(3.0f, 0.0f)), copyMode: false);

        AssertCopyFollows(map, workspace, first, [first, second], new Vector2(-12.0f, 9.0f), 10, start + new Vector2(3.0f, 0.0f));
        Assert.AreEqual(new VectorInt3(46, 0, 44), first.Position);
    });

    // Drags a copy of the rooms with the pointer, drops it at the end of the way and looks where the copies are.
    private static void AssertCopyFollows(Panel2DMap map, Workspace workspace, Room grabbed, IReadOnlyList<Room> rooms, Vector2 way, int steps, Vector2? pressed = null)
    {
        Vector2 start = pressed ?? new Vector2(46.5f, 47.5f);
        RoomClipboardData? copy = null;

        map.DragCopy = data => copy = data;

        if (pressed is null)
            map.BeginRoomMove(grabbed, start);

        for (int step = 1; step <= steps && copy is null; step++)
            map.MoveRooms(map.ToVisualCoord(start + way * step / steps), copyMode: true);

        Assert.IsNotNull(copy, "The way is long enough for a copy.");

        // As the map does with a drop (GetDragDropOffset).
        workspace.Get<LevelClipboard>().AddRooms(copy, VectorInt2.FromRounded(start + way - copy.DropPosition));

        VectorInt3[] expected = [.. rooms.Select(room => room.Position + new VectorInt3((int)way.X, 0, (int)way.Y))];

        CollectionAssert.AreEquivalent(expected, workspace.Selection.Rooms.Select(static room => room.Position).ToArray());
    }

    private static Panel2DMap CreateMap(Workspace workspace, params Room[] rooms)
    {
        Array.Clear(workspace.Level.Rooms);

        for (int slot = 0; slot < rooms.Length; slot++)
            workspace.Level.Rooms[slot] = rooms[slot];

        workspace.Get<RoomNavigation>().SelectRoom(rooms[0]);

        var map = workspace.Attached(new Panel2DMap { Width = 480.0, Height = 400.0 });

        workspace.Document.AnnounceGameVersionChange();
        map.Measure(new Size(480.0, 400.0));
        map.Arrange(new Rect(0.0, 0.0, 480.0, 400.0));
        map.UpdateLayout();

        return map;
    }
}
