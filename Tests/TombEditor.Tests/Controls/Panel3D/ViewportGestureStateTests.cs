using System.Numerics;
using TestSupport;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Wad;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// Whether the 3D view says that a gesture is running (<see cref="LevelPanel.IsGestureRunning"/>): from the press to the release, and no longer than the tool or the focus stays. And what a stroke does
/// that begins with a key held.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportGestureStateTests
{
    [TestMethod]
    [DataRow(EditorMode.Geometry, EditorToolType.Selection, false, true, DisplayName = "A selection of sectors")]
    [DataRow(EditorMode.Geometry, EditorToolType.Selection, true, true, DisplayName = "A selection of objects")]
    [DataRow(EditorMode.Geometry, EditorToolType.Brush, false, false, DisplayName = "The brush")]
    [DataRow(EditorMode.Geometry, EditorToolType.Smooth, false, false, DisplayName = "The smooth tool")]
    [DataRow(EditorMode.Geometry, EditorToolType.Flatten, false, false, DisplayName = "The flatten tool")]
    [DataRow(EditorMode.Geometry, EditorToolType.Drag, false, true, DisplayName = "A selection with the drag tool")]
    [DataRow(EditorMode.FaceEdit, EditorToolType.Brush, false, false, DisplayName = "The texture brush")]
    [DataRow(EditorMode.FaceEdit, EditorToolType.Pencil, false, false, DisplayName = "The texture pencil")]
    [DataRow(EditorMode.FaceEdit, EditorToolType.GridPaint, false, false, DisplayName = "The grid paint tool")]
    public void AGestureRunsFromThePressToTheRelease(EditorMode mode, EditorToolType tool, bool control, bool outlivesTheTool) => WithView((workspace, panel, keys) =>
    {
        workspace.Modes.SwitchMode(mode);
        workspace.Modes.SelectTool(new EditorTool { Tool = tool });
        keys.Hold(control);
        Assert.IsFalse(panel.IsGestureRunning);

        Press();
        Assert.IsTrue(panel.IsGestureRunning, "after the press");
        Send(panel, MouseMove, 1, At(panel, workspace.Room, 3, 3));
        Assert.IsTrue(panel.IsGestureRunning, "after a move");
        Send(panel, LeftUp, 0, At(panel, workspace.Room, 3, 3));
        Assert.IsFalse(panel.IsGestureRunning, "after the release");

        workspace.Selection.SelectSectors(SectorSelection.None);
        Press();
        Send(panel, KillFocus, 0, 0);
        Assert.IsFalse(panel.IsGestureRunning, "after the focus is lost");

        workspace.Selection.SelectSectors(SectorSelection.None);
        Press();
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Group });
        Assert.AreEqual(outlivesTheTool, panel.IsGestureRunning, "after another tool is chosen");
        Send(panel, LeftUp, 0, At(panel, workspace.Room, 2, 2));
        Assert.IsFalse(panel.IsGestureRunning, "after the last release");

        // The grid paint tool paints the block that the pointer highlights before the press.
        void Press()
        {
            Send(panel, MouseMove, 0, At(panel, workspace.Room, 2, 2));
            Send(panel, LeftDown, 1, At(panel, workspace.Room, 2, 2));
        }
    });

    [TestMethod]
    public void TheDragToolsAndTheObjectBrushRunToo() => WithView(static (workspace, panel, _) =>
    {
        Room room = workspace.Room;

        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Ramp });
        workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(3, 3) });
        Send(panel, LeftDown, 1, At(panel, room, 2, 2));
        Assert.IsTrue(panel.IsGestureRunning, "The drag of a shape.");
        Send(panel, LeftUp, 0, At(panel, room, 2, 2));
        Assert.IsFalse(panel.IsGestureRunning);

        workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Eraser });
        workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);
        Send(panel, MouseMove, 0, At(panel, room, 2, 2));
        Assert.IsFalse(panel.IsGestureRunning, "The pointer only moves over the floor.");
        Send(panel, LeftDown, 1, At(panel, room, 2, 2));
        Assert.IsTrue(panel.IsGestureRunning, "The stroke of the brush.");
        Send(panel, LeftUp, 0, At(panel, room, 2, 2));
        Assert.IsFalse(panel.IsGestureRunning);
    });

    // The press selects the room that it makes, and the drag then changes the size of that room.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheDragOfTheNewRoomOutlivesItsSelection(bool control) => WithView((workspace, panel, keys) =>
    {
        Room hall = workspace.Room;
        HashSet<Room> before = [.. workspace.Level.ExistingRooms];

        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.PortalDigger });
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(5, 5, 6, 6) });
        keys.Hold(control);

        nint pressed = At(panel, hall, 5, 5);

        Send(panel, LeftDown, 1, pressed);

        Room dug = workspace.Level.ExistingRooms.Single(room => !before.Contains(room));
        int height = dug.GetHighestCorner() - dug.GetLowestCorner();

        Assert.AreSame(control ? hall : dug, workspace.Room);
        Assert.IsTrue(panel.IsGestureRunning, "after the press");
        Assert.AreEqual(control ? SectorSelection.None : new SectorSelection { Region = dug.LocalArea }, workspace.Selection.HighlightedSectors);

        AssertHoldsThePointer(panel, "after the press");
        Send(panel, MouseMove, 1, pressed + (60 << 16));
        AssertHoldsThePointer(panel, "after the move");
        Assert.IsTrue(dug.GetHighestCorner() - dug.GetLowestCorner() > height, "The room gets deeper.");
        Assert.AreEqual(hall.WorldPos.Y, dug.WorldPos.Y + dug.GetHighestCorner(), "It stays at the floor of the hall.");

        Send(panel, LeftUp, 0, pressed + (60 << 16));
        Assert.IsFalse(panel.IsGestureRunning, "after the release");
        Assert.AreEqual(SectorSelection.None, workspace.Selection.HighlightedSectors);

        workspace.Undo.Undo();
        Assert.IsFalse(workspace.Level.ExistingRooms.Contains(dug), "The press and the drag are one undo step.");
    });

    // The wheel and the shortcuts work during a stroke, so a stroke does not keep the tool of its press.
    [TestMethod]
    public void AnotherToolGoesOnWithTheStrokeOfTheObjectBrush_WhichStaysOneUndoStep() => WithView(static (workspace, panel, _) =>
    {
        StartPencilStroke(workspace, panel);
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Line });
        Assert.IsTrue(panel.IsGestureRunning);
        Send(panel, MouseMove, 1, At(panel, workspace.Room, 2, 5));
        Send(panel, LeftUp, 0, At(panel, workspace.Room, 2, 5));
        Assert.IsFalse(panel.IsGestureRunning);
        Assert.AreEqual(2, workspace.Room.Objects.Count);

        workspace.Undo.Undo();
        Assert.AreEqual(0, workspace.Room.Objects.Count);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    });

    [TestMethod]
    public void AStrokeOfTheObjectBrushGoesOnInALevelThatOpensInItsMiddle() => WithView(static (workspace, panel, _) =>
    {
        StartPencilStroke(workspace, panel);

        Level old = workspace.Level;
        int inOld = CountObjects(old);

        workspace.Open(FixtureLevel.CreateLevel().Level);

        Assert.AreEqual(0, workspace.Picks.ChosenItems.Count);
        workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);
        workspace.Room.BuildGeometry();
        panel.CollectVisibleRooms();

        int inNew = CountObjects(workspace.Level);

        AssertHoldsThePointer(panel, "after the level opened");
        Send(panel, MouseMove, 1, At(panel, workspace.Room, 2, 5));
        AssertHoldsThePointer(panel, "after the move");
        Send(panel, LeftUp, 0, At(panel, workspace.Room, 2, 5));

        Assert.IsFalse(panel.IsGestureRunning);
        Assert.AreEqual(inOld, CountObjects(old));
        Assert.AreEqual(inNew + 1, CountObjects(workspace.Level));

        workspace.Undo.Undo();
        Assert.AreEqual(inNew, CountObjects(workspace.Level));
        Assert.IsFalse(workspace.Undo.UndoPossible);
    });

    [TestMethod]
    public void OnlyAnObjectThatCanBeDraggedOutStartsAGesture() => WithView(static (workspace, panel, _) =>
    {
        var sink = new SinkInstance { Position = workspace.Room.GetLocalCenter() with { Y = 0.0f } };
        var light = new LightInstance(LightType.Point) { Position = sink.Position + Vector3.UnitX * Level.SectorSizeUnit * 2 };

        workspace.Room.AddObject(workspace.Level, sink);
        workspace.Room.AddObject(workspace.Level, light);

        foreach ((PositionBasedObjectInstance instance, bool runs) in new (PositionBasedObjectInstance, bool)[] { (sink, true), (light, false) })
        {
            Send(panel, LeftDown, 1, At(panel, instance.WorldPosition));
            Assert.AreSame(instance, workspace.Selection.Object);
            Assert.AreEqual(runs, panel.IsGestureRunning, instance.GetType().Name);
            Send(panel, LeftUp, 0, At(panel, instance.WorldPosition));
            Assert.IsFalse(panel.IsGestureRunning);
        }
    });

    [TestMethod]
    public void TheCameraIsNoGesture() => WithView(static (workspace, panel, _) =>
    {
        Send(panel, RightDown, 2, At(panel, workspace.Room, 2, 2));
        Send(panel, MouseMove, 2, At(panel, workspace.Room, 3, 3));
        Assert.IsFalse(panel.IsGestureRunning);
        Send(panel, RightUp, 0, At(panel, workspace.Room, 3, 3));
    });

    // The pressed sector keeps its splits while Shift is held, and still the next one gets none of them.
    [TestMethod]
    public void TheFlattenToolTakesTheExtraSplitsAwayAlsoWhenThePressChangesNothing() => WithView(static (workspace, panel, keys) =>
    {
        Sector pressed = workspace.Room.Sectors[2, 2];
        Sector next = workspace.Room.Sectors[3, 3];

        pressed.ExtraFloorSplits.Add(new SectorSplit(-256));
        next.ExtraFloorSplits.Add(new SectorSplit(-512));
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Flatten });

        keys.Hold(shift: true);
        Send(panel, LeftDown, 1, At(panel, workspace.Room, 2, 2));
        keys.Hold();
        Send(panel, MouseMove, 1, At(panel, workspace.Room, 3, 3));
        Send(panel, LeftUp, 0, At(panel, workspace.Room, 3, 3));

        Assert.AreEqual(1, pressed.ExtraFloorSplits.Count);
        Assert.AreEqual(0, next.ExtraFloorSplits.Count);

        workspace.Undo.Undo();
        Assert.AreEqual(1, workspace.Room.Sectors[3, 3].ExtraFloorSplits.Count);
    });

    // An undo of a crop, for example, makes the room larger while the button is held.
    [TestMethod]
    [DataRow(true, DisplayName = "With selected sectors")]
    [DataRow(false, DisplayName = "Without selected sectors")]
    public void AStrokeLeavesTheSectorsThatTheRoomGotDuringItAlone(bool selects) => WithView((workspace, panel, _) =>
    {
        Room room = workspace.Room;
        int added = room.NumXSectors;

        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });

        if (selects)
            workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(2, 2, 3, 3) });

        Send(panel, LeftDown, 1, At(panel, room, 2, 2));
        workspace.Get<RoomCropping>().Crop(room, new RectangleInt2(0, 0, added + 1, room.NumZSectors - 1), useFloor: true);

        int height = room.Sectors[added, 2].Floor.XnZn;

        Send(panel, MouseMove, 1, At(panel, room, added, 2));
        Assert.AreEqual(height, room.Sectors[added, 2].Floor.XnZn);
        Assert.IsTrue(panel.IsGestureRunning, CaptureLoss);
        Send(panel, LeftUp, 0, At(panel, room, added, 2));
    });

    // Without the focus or the capture of the mouse, the view takes the moves for ones without a button.
    private static void AssertHoldsThePointer(LevelPanel panel, string when)
        => Assert.AreEqual("gesture True, focus True, capture True", $"gesture {panel.IsGestureRunning}, focus {panel.Focused}, capture {panel.Capture}", when + CaptureLoss);

    private static int CountObjects(Level level)
        => level.ExistingRooms.Sum(static room => room.Objects.Count);

    private static void StartPencilStroke(Workspace workspace, LevelPanel panel)
    {
        workspace.Undo.ClearAll();
        workspace.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, Level.SectorSizeUnit).Wait();
        workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Pencil });
        workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);
        Send(panel, LeftDown, 1, At(panel, workspace.Room, 2, 2));
        Assert.AreEqual(1, workspace.Room.Objects.Count);
    }
}
