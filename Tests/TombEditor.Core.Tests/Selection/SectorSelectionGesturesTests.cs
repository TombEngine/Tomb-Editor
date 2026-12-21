using TombEditor.Selection;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Selection;

/// <summary>
/// Which clicks of the 3D view add sectors to the selection or take them out: exactly Ctrl+Shift with a tool that selects sectors, except where the group texturing tool or the
/// portal digger keeps Ctrl+Shift for itself.
/// </summary>
[TestClass]
public sealed class SectorSelectionGesturesTests
{
    private const EditorKey CtrlShift = EditorKey.Control | EditorKey.Shift;

    [TestMethod]
    public void OnlyExactlyCtrlShiftChangesTheSelectionPieceByPiece()
    {
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Selection, CtrlShift, false));
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Selection, CtrlShift, true));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Selection, EditorKey.Control, false));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Selection, EditorKey.Shift, false));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Selection, CtrlShift | EditorKey.Alt, false));
    }

    [TestMethod]
    public void ToolsThatDoNotSelectSectorsKeepCtrlShift()
    {
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Brush, CtrlShift, false));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.FaceEdit, EditorToolType.Pencil, CtrlShift, false));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.FaceEdit, EditorToolType.GridPaint, CtrlShift, false));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Eraser, CtrlShift, false));
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Terrain, CtrlShift, true));
    }

    [TestMethod]
    public void GroupTexturingKeepsCtrlShiftInsideTheSelection_AndAddsOutsideIt()
    {
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.FaceEdit, EditorToolType.Group, CtrlShift, true));
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Lighting, EditorToolType.Group, CtrlShift, true));
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.FaceEdit, EditorToolType.Group, CtrlShift, false));
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.Group, CtrlShift, true));
    }

    [TestMethod]
    public void PortalDiggerKeepsCtrlShiftInsideTheSelection_AndAddsOutsideIt()
    {
        Assert.IsFalse(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.PortalDigger, CtrlShift, true));
        Assert.IsTrue(SectorSelectionGestures.StartsMultiSelect(EditorMode.Geometry, EditorToolType.PortalDigger, CtrlShift, false));
    }

    [TestMethod]
    public void ObjectPlacementSelectsSectorsOnlyWithTheSelectionTool()
    {
        Assert.IsTrue(SectorSelectionGestures.ToolSelectsSectors(EditorMode.ObjectPlacement, EditorToolType.Selection));
        Assert.IsFalse(SectorSelectionGestures.ToolSelectsSectors(EditorMode.ObjectPlacement, EditorToolType.Drag));
        Assert.IsTrue(SectorSelectionGestures.ToolSelectsSectors(EditorMode.Geometry, EditorToolType.Drag));
    }

    [TestMethod]
    public void AHalfIsSelectedWhenItsSectorIsSelectedWholeOrThatHalfIs()
    {
        var sector = new VectorInt2(2, 2);
        SectorPart floorNorthWest = SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA);
        SectorRegion whole = new RectangleInt2(sector, sector);
        SectorRegion half = whole.WithPart(sector, floorNorthWest);

        Assert.IsTrue(SectorSelectionGestures.IsSelected(whole, sector, floorNorthWest), "A whole sector covers both halves.");
        Assert.IsTrue(SectorSelectionGestures.IsSelected(half, sector, floorNorthWest));
        Assert.IsFalse(SectorSelectionGestures.IsSelected(half, sector, floorNorthWest.OtherHalf), "The other half is a new selection.");
        Assert.IsFalse(SectorSelectionGestures.IsSelected(half, sector, SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.WS)), "So is a half of the ceiling.");
        Assert.IsTrue(SectorSelectionGestures.IsSelected(half, sector, SectorPart.Whole), "A part picked whole is inside any part of its sector.");
        Assert.IsFalse(SectorSelectionGestures.IsSelected(half, new VectorInt2(3, 2), SectorPart.Whole));
    }
}
