using System.Numerics;
using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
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
        using Workspace workspace = CreateWorkspace(out Room room, out Room flipRoom);
        var key = new MoveableInstance { WadObjectId = new WadMoveableId(200) };

        room.AddObject(workspace.Level, key);

        AssertRefused(workspace, () => workspace.Get<ObjectInteractiveCommands>().MoveToRoom(key, flipRoom));
        AssertRefused(workspace, () => workspace.Get<ObjectInteractiveCommands>().MoveToSector(key, flipRoom, s_sector));

        Assert.AreSame(room, key.Room);
    }

    [TestMethod]
    public void LaraIsNotMovedIntoAFlipRoom()
    {
        using Workspace workspace = CreateWorkspace(out Room room, out Room flipRoom);
        var lara = new MoveableInstance { WadObjectId = WadMoveableId.Lara };

        room.AddObject(workspace.Level, lara);

        AssertRefused(workspace, () => workspace.Get<ObjectPlacementCommands>().MoveLara(flipRoom, s_sector));

        Assert.AreSame(room, lara.Room);
    }

    [TestMethod]
    public void AStaticMeshIsMovedIntoAFlipRoom()
    {
        using Workspace workspace = CreateWorkspace(out Room room, out Room flipRoom);
        var tree = new StaticInstance { WadObjectId = new WadStaticId(0) };

        room.AddObject(workspace.Level, tree);
        workspace.Get<ObjectInteractiveCommands>().MoveToSector(tree, flipRoom, s_sector);

        Assert.AreSame(flipRoom, tree.Room);
    }

    [TestMethod]
    [DataRow(EditorToolType.Brush)]
    [DataRow(EditorToolType.Pencil)]
    [DataRow(EditorToolType.Fill)]
    public void TheObjectBrushLeavesMoveablesOutOfAFlipRoom(EditorToolType tool)
    {
        using Workspace workspace = CreateWorkspace(out Room room, out Room flipRoom);

        workspace.Picks.ChooseItems([new WadMoveable(new WadMoveableId(200))]);

        AssertRefused(workspace, () => Paint(workspace, flipRoom, tool));
        Assert.IsFalse(flipRoom.Objects.OfType<MoveableInstance>().Any());

        Paint(workspace, room, tool);
        Assert.IsTrue(room.Objects.OfType<MoveableInstance>().Any(), "The base room takes them.");

        workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(0))]);
        Paint(workspace, flipRoom, tool);
        Assert.IsTrue(flipRoom.Objects.OfType<StaticInstance>().Any(), "Static meshes belong to a version of the room.");
    }

    private static void Paint(Workspace workspace, Room room, EditorToolType tool)
    {
        workspace.Selection.SelectRooms([room]);
        workspace.Modes.SelectTool(new EditorTool { Tool = tool });

        if (tool == EditorToolType.Fill)
        {
            workspace.Get<ObjectBrushEdits>().Fill(room, new BrushDirection());
            return;
        }

        ObjectBrushStroke stroke = workspace.Get<ObjectBrushEdits>().CreateStroke(new BrushDirection());

        stroke.Begin(room, room.WorldPos + new Vector3(RoomCenter, 0.0f, RoomCenter));
        stroke.End();
    }

    // The level stays as it is, there is nothing to undo, and the user reads one message.
    private static void AssertRefused(Workspace workspace, Action action)
    {
        workspace.Undo.ClearAll();
        var events = new MessageLog(workspace);
        action();

        Assert.AreEqual(FlipRoomObjects.Refusal, events.OfType<NotificationPostedMessage>().Single().Text);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static Workspace CreateWorkspace(out Room room, out Room flipRoom)
    {
        CatalogSetup.EnsureLoaded();

        Workspace workspace = Workspace.Create();

        _ = workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, 2048.0f).Result;
        _ = workspace.Settings.SetAsync(UiStateSettings.ObjectBrushDensity, 1.0f).Result;

        room = workspace.Level.Rooms[0];
        workspace.Get<FlipRooms>().Make(room, 0);
        flipRoom = room.AlternateRoom;

        return workspace;
    }
}
