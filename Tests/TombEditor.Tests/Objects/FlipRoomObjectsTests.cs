using System.Numerics;
using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Objects;

/// <summary>
/// A flip room takes no moveables, because the engines keep the moveables of the base room when a room flips: no way of moving or placing one gets it there,
/// and each says why.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FlipRoomObjectsTests
{
    private const float RoomCenter = Room.DefaultRoomDimensions * Level.SectorSizeUnit * 0.5f;

    private static readonly VectorInt2 s_sector = new(3, 3);

    [TestMethod]
    public void AMoveableIsNotMovedIntoAFlipRoom()
    {
        using Editor editor = CreateEditor(out Room room, out Room flipRoom);
        var key = new MoveableInstance { WadObjectId = new WadMoveableId(200) };

        room.AddObject(editor.Level, key);

        AssertRefused(editor, () => editor.Service<ObjectInteractiveCommands>().MoveToRoom(key, flipRoom));
        AssertRefused(editor, () => editor.Service<ObjectInteractiveCommands>().MoveToSector(key, flipRoom, s_sector));

        Assert.AreSame(room, key.Room);
    }

    [TestMethod]
    public void LaraIsNotMovedIntoAFlipRoom()
    {
        using Editor editor = CreateEditor(out Room room, out Room flipRoom);
        var lara = new MoveableInstance { WadObjectId = WadMoveableId.Lara };

        room.AddObject(editor.Level, lara);

        AssertRefused(editor, () => editor.Service<ObjectPlacementCommands>().MoveLara(flipRoom, s_sector));

        Assert.AreSame(room, lara.Room);
    }

    [TestMethod]
    public void AStaticMeshIsMovedIntoAFlipRoom()
    {
        using Editor editor = CreateEditor(out Room room, out Room flipRoom);
        var tree = new StaticInstance { WadObjectId = new WadStaticId(0) };

        room.AddObject(editor.Level, tree);
        editor.Service<ObjectInteractiveCommands>().MoveToSector(tree, flipRoom, s_sector);

        Assert.AreSame(flipRoom, tree.Room);
    }

    [TestMethod]
    [DataRow(EditorToolType.Brush)]
    [DataRow(EditorToolType.Pencil)]
    [DataRow(EditorToolType.Fill)]
    public void TheObjectBrushLeavesMoveablesOutOfAFlipRoom(EditorToolType tool)
    {
        using Editor editor = CreateEditor(out Room room, out Room flipRoom);

        editor.ChosenItems = [new WadMoveable(new WadMoveableId(200))];

        AssertRefused(editor, () => Paint(editor, flipRoom, tool));
        Assert.IsFalse(flipRoom.Objects.OfType<MoveableInstance>().Any());

        Paint(editor, room, tool);
        Assert.IsTrue(room.Objects.OfType<MoveableInstance>().Any(), "The base room takes them.");

        editor.ChosenItems = [new WadStatic(new WadStaticId(0))];
        Paint(editor, flipRoom, tool);
        Assert.IsTrue(flipRoom.Objects.OfType<StaticInstance>().Any(), "Static meshes belong to a version of the room.");
    }

    private static void Paint(Editor editor, Room room, EditorToolType tool)
    {
        editor.SelectedRoom = room;
        editor.Tool = new EditorTool { Tool = tool };

        if (tool == EditorToolType.Fill)
        {
            editor.Service<Actions>().ExecuteFill(room);
            return;
        }

        editor.Service<Actions>().BeginBrushStroke(room, room.WorldPos + new Vector3(RoomCenter, 0.0f, RoomCenter));
        editor.Service<Actions>().EndBrushStroke();
    }

    // The level stays as it is, there is nothing to undo, and the user reads one message.
    private static void AssertRefused(Editor editor, Action action)
    {
        var events = new EditorEventLog();

        editor.UndoManager.ClearAll();
        editor.EditorEventRaised += events.Add;
        action();
        editor.EditorEventRaised -= events.Add;

        Assert.AreEqual(FlipRoomObjects.Refusal, events.OfType<Editor.MessageEvent>().Single().Message);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static Editor CreateEditor(out Room room, out Room flipRoom)
    {
        CatalogSetup.EnsureLoaded();

        Editor editor = UndoTestSupport.CreateEditor();

        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 2048.0f).Result;
        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushDensity, 1.0f).Result;

        room = editor.Level.Rooms[0];
        editor.Service<FlipRooms>().Make(room, 0);
        flipRoom = room.AlternateRoom;

        return editor;
    }
}
