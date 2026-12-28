#nullable enable

using System;
using System.Drawing;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>The stroke of the brush, the shovel, the pencil or the smooth tool, which raises, lowers or smooths sectors.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="document">The document of the open level, which gives the step height.</param>
/// <param name="undo">The undo history of the open level.</param>
/// <param name="edits">What changes the heights.</param>
/// <param name="pointedSector">Finds the sector under the pointer.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="tool">The tool.</param>
/// <param name="room">The room of the stroke.</param>
/// <param name="pressed">The sector that was pressed.</param>
/// <param name="startsOnFloor">Whether the stroke changes floors instead of ceilings.</param>
internal sealed class GeometryPaintGesture(
    ICurrent<ISelectionService> selection,
    ICurrent<ILevelDocument> document,
    ICurrent<EditorUndoManager> undo,
    ViewportEdits edits,
    Func<Point, PointedSector?> pointedSector,
    Action<Room?> redrawRoom,
    EditorToolType tool,
    Room room,
    PointedSector pressed,
    bool startsOnFloor) : SectorStrokeGesture(selection, pointedSector, redrawRoom, room, pressed, startsOnFloor)
{
    // These two smooth the edges into the sectors around, also into those of the next rooms.
    private bool SmoothsEdges => tool is EditorToolType.Brush or EditorToolType.Shovel;

    /// <inheritdoc/>
    protected override void RecordUndo()
    {
        if (SmoothsEdges)
            undo.Value.PushGeometryChanged(Room.AndAdjoiningRooms);
        else
            undo.Value.PushGeometryChanged(Room);
    }

    /// <inheritdoc/>
    protected override void Change(VectorInt2 position, bool floor, bool isPressed)
    {
        // The press on the middle of a wall changes the ceiling, whichever is nearer.
        if (!isPressed && floor != StartsOnFloor)
            return;

        SectorVerticalPart surface = floor ? SectorVerticalPart.QA : SectorVerticalPart.WS;
        int step = document.Value.IncrementReference;

        if (tool == EditorToolType.Smooth)
        {
            edits.Gestures.Smooth(Room, position.X, position.Y, surface, step, record: isPressed);
            return;
        }

        bool digs = tool == EditorToolType.Shovel || (tool == EditorToolType.Pencil && KeyboardState.ModifierKeys.HasFlag(EditorKey.Control));

        edits.Sectors.EditGeometry(Room, new RectangleInt2(position, position), ArrowType.EntireFace, surface, digs ^ floor ? step : -step, smooth: SmoothsEdges, disableUndo: true);
    }
}
