using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The edits of sectors that the mouse makes in the 3D view: what they record, what they rebuild and what they tell the views.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SectorGesturesTests
{
    private static readonly VectorInt2 s_place = new(4, 4);

    [TestMethod]
    public void ARebuildStopsTheDrawingUntilItToldTheViews()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<RoomRebuild>().RebuildArea(room, new RectangleInt2(s_place, s_place)));

        CollectionAssert.AreEqual(new[] { "SuspendRendering", "HasUnsavedChangesChanged", "RoomGeometryChanged Room 0", "ResumeRendering" }, events, string.Join("\n", events));
    }

    [TestMethod]
    [DataRow(EditorMode.Lighting, false)]
    [DataRow(EditorMode.Geometry, true)]
    public void ARebuildLightsTheRoomOnlyInTheLightingMode(EditorMode mode, bool isPending)
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];

        editor.Mode = mode;
        room.Sectors[s_place.X, s_place.Y].Floor.SetHeight(256);
        editor.Service<RoomRebuild>().RebuildArea(room, new RectangleInt2(s_place, s_place));

        Assert.AreEqual(isPending, room.PendingRelight);
    }

    [TestMethod]
    public void TurningSectorsIsOneStep_AndTellsTheViewsOfTheGeometryTwice()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        Sector sector = room.Sectors[s_place.X, s_place.Y];

        sector.Floor.XnZp = 256;

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().Turn(room, new RectangleInt2(s_place, s_place), true));

        CollectionAssert.AreEqual(
            new[] { "UndoStackChanged", "SuspendRendering", "HasUnsavedChangesChanged", "RoomGeometryChanged Room 0", "ResumeRendering", "RoomGeometryChanged Room 0" },
            events,
            string.Join("\n", events));

        Assert.AreEqual(256, sector.Floor.XpZp, "The corner moves clockwise.");
        Assert.AreEqual(0, sector.Floor.XnZp);

        editor.UndoManager.Undo();

        Assert.AreEqual(256, sector.Floor.XnZp);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void TurningADiagonalWallAlsoTellsTheViewsOfTheSectors()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        Sector sector = room.Sectors[s_place.X, s_place.Y];

        sector.Type = SectorType.Wall;
        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().Turn(room, new RectangleInt2(s_place, s_place), true));

        Assert.AreEqual("RoomSectorPropertiesChanged Room 0", events[^1], string.Join("\n", events));
        Assert.AreEqual(DiagonalSplit.XpZp, sector.Floor.DiagonalSplit);
        Assert.AreEqual(DiagonalSplit.XpZp, sector.Ceiling.DiagonalSplit, "Both halves of a wall turn together.");
    }

    [TestMethod]
    public void TurningTheCeilingLeavesTheFloor_AndBorderWallsAndSectorsOutsideTheRegionStay()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];

        for (int x = 0; x <= 2; x++)
        {
            room.Sectors[x, 4].Floor.XnZp = 256;
            room.Sectors[x, 4].Ceiling.XnZp = 2048;
        }

        int ceiling = room.Sectors[1, 4].Ceiling.XpZp;

        editor.Service<SectorGestures>().Turn(room, new SectorRegion(new RectangleInt2(0, 4, 2, 4)).Without(new VectorInt2(1, 4)), false);

        Assert.AreEqual(2048, room.Sectors[2, 4].Ceiling.XpZp);
        Assert.AreEqual(256, room.Sectors[2, 4].Floor.XnZp);
        Assert.AreEqual(ceiling, room.Sectors[1, 4].Ceiling.XpZp, "The sector between the chosen ones is not in the region.");
        Assert.AreEqual(2048, room.Sectors[0, 4].Ceiling.XnZp, "A border wall does not turn.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SmoothingASectorIsOneStepUnlessTheStrokeHasItsStep(bool isRecorded)
    {
        using Editor editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);
        Room room = editor.Level.Rooms[0];
        Sector sector = room.Sectors[s_place.X, s_place.Y];

        sector.Floor.SetHeight(1024);

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().Smooth(room, s_place.X, s_place.Y, SectorVerticalPart.QA, 256, isRecorded));

        string[] rebuild = ["SuspendRendering", "HasUnsavedChangesChanged", "RoomGeometryChanged Room 0", "ResumeRendering"];
        string[] expected = isRecorded ? ["UndoStackChanged", .. rebuild] : rebuild;

        CollectionAssert.AreEqual(expected, events, string.Join("\n", events));

        for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
            Assert.AreEqual(256, sector.Floor.GetHeight(edge), $"{edge}: the average of one corner at 1024 and three at 0.");

        Assert.AreEqual(256, room.Sectors[s_place.X + 1, s_place.Y + 1].Floor.XnZn, "The corner of the next sector moves with it.");
        Assert.AreEqual(isRecorded, editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void SmoothingASectorThatLeadsToAnotherRoomDoesNothing()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Level level = editor.Level;
        Room room = level.Rooms[0];
        var next = new Room(level, 8, 8, level.Settings.DefaultAmbientLight, "Room 1") { Position = new VectorInt3(room.NumXSectors - 2, 0, 0) };

        level.Rooms[1] = next;
        room.AddObject(level, new PortalInstance(new RectangleInt2(room.NumXSectors - 1, 2, room.NumXSectors - 1, 4), PortalDirection.WallPositiveX, next));
        room.Sectors[room.NumXSectors - 1, 3].Floor.SetHeight(1024);

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().Smooth(room, room.NumXSectors - 1, 3, SectorVerticalPart.QA, 256, record: true));

        Assert.AreEqual(0, events.Count, string.Join("\n", events));
        Assert.AreEqual(1024, room.Sectors[room.NumXSectors - 1, 3].Floor.XnZn);
    }

    [TestMethod]
    public void AShapeRebuildsTheBoundsOfTheRegionOnce_AndRecordsNothing()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        var area = new RectangleInt2(3, 3, 5, 5);
        string[] rebuild = ["SuspendRendering", "HasUnsavedChangesChanged", "RoomGeometryChanged Room 0", "ResumeRendering"];

        List<string> events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().ApplyShape(room, area, ArrowType.EdgeN, EditorToolType.Ramp, SectorVerticalPart.QA, 4, false, false));

        CollectionAssert.AreEqual(rebuild, events, string.Join("\n", events));

        editor.HasUnsavedChanges = false;
        events = RaisedEvents.Of(editor, () => editor.Service<SectorGestures>().ApplyHeightMap(room, area, ArrowType.EdgeN, SectorVerticalPart.QA, new float[5, 5], 4.0f, false, true));

        CollectionAssert.AreEqual(rebuild, events, string.Join("\n", events));
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }
}
