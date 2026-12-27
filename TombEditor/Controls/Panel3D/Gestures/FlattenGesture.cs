#nullable enable

using System;
using System.Drawing;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>The stroke of the flatten tool, which resets sectors: their floor or ceiling gets the height of the pressed sector in every corner, and its extra splits are gone.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="undo">The undo history of the open level.</param>
/// <param name="edits">What builds the geometry again.</param>
/// <param name="pointedSector">Finds the sector under the pointer.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room of the stroke.</param>
/// <param name="pressed">The sector that was pressed.</param>
/// <param name="startsOnFloor">Whether the stroke changes floors instead of ceilings.</param>
internal sealed class FlattenGesture(
    ICurrent<ISelectionService> selection,
    ICurrent<EditorUndoManager> undo,
    ViewportEdits edits,
    Func<Point, PointedSector?> pointedSector,
    Action<Room?> redrawRoom,
    Room room,
    PointedSector pressed,
    bool startsOnFloor) : SectorStrokeGesture(selection, pointedSector, redrawRoom, room, pressed, startsOnFloor)
{
    /// <inheritdoc/>
    protected override void RecordUndo()
        => undo.Value.PushGeometryChanged(Room);

    /// <inheritdoc/>
    protected override void Change(VectorInt2 position, bool floor, bool isPressed)
    {
        var area = new RectangleInt2(position, position);

        if (floor == StartsOnFloor)
        {
            Sector sector = Room.Sectors[position.X, position.Y];
            Sector start = Room.Sectors[Start.X, Start.Y];

            (floor ? sector.ExtraFloorSplits : sector.ExtraCeilingSplits).Clear();
            SurfaceHeightEdits.Flatten(Room, area, floor ? start.Floor.Min : start.Ceiling.Min, ceiling: !floor, includeWalls: true);
        }

        edits.Rebuild.RebuildArea(Room, area);
    }
}
