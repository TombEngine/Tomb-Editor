#nullable enable

using System;
using System.Collections.Generic;
using System.Drawing;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Workbench.Settings;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// The tools that pull the heights of the selected sectors up and down. The drag tool raises or lowers them by one step for each move. The shapes and the terrain start from the heights before the drag
/// every time, so they depend only on where the pointer is.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="modes">The highlighted split, which the drag changes.</param>
/// <param name="document">The step height.</param>
/// <param name="undo">The undo history of the open level.</param>
/// <param name="edits">What changes the heights.</param>
/// <param name="view">The settings of the view.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="tool">The tool, from <see cref="EditorToolType.Drag"/> to <see cref="EditorToolType.Terrain"/>.</param>
/// <param name="room">The room of the selected sectors.</param>
/// <param name="pressed">Where the button was pressed, in pixels of the view.</param>
/// <param name="changesFloor">Whether the drag changes floors instead of ceilings.</param>
/// <param name="isOppositeHalf">Finds out whether the pressed face belongs to the other half of a diagonal step. It is asked for each move, because a drag can swap the halves.</param>
internal sealed class HeightDragGesture(
    ICurrent<ISelectionService> selection,
    IModeService modes,
    ICurrent<ILevelDocument> document,
    ICurrent<EditorUndoManager> undo,
    ViewportEdits edits,
    SettingsSnapshot<Panel3DSettings> view,
    Action<Room?> redrawRoom,
    EditorToolType tool,
    Room room,
    Point pressed,
    bool changesFloor,
    Func<bool> isOppositeHalf) : SteppedDragGesture(selection, view, redrawRoom, room, pressed)
{
    private readonly RoomHeightsSnapshot _before = new(room);
    private readonly float[,]? _hills = tool == EditorToolType.Terrain ? TerrainHeightMap.Create(Math.Max(room.NumXSectors, room.NumZSectors), Random.Shared) : null;

    /// <inheritdoc/>
    protected override void RecordUndo()
    {
        HashSet<Room> rooms = Room.GetAdjoiningRoomsFromArea(Selection.Sectors.Bounds);

        rooms.Add(Room);
        undo.Value.PushGeometryChanged(rooms);
    }

    /// <inheritdoc/>
    protected override bool Drag(Point step, int height)
    {
        SectorSelection sectors = Selection.Sectors;

        Selection.HighlightSectors(sectors);
        RedrawRoom();

        if (!sectors.Valid)
            return true;

        EditorKey keys = KeyboardState.ModifierKeys;
        SectorVerticalPart part = GetDraggedPart(keys);

        if (tool == EditorToolType.Drag)
        {
            edits.Sectors.EditGeometry(Room, sectors.Region, sectors.Arrow, part, step.Y * document.Value.IncrementReference, keys.HasFlag(EditorKey.Alt), isOppositeHalf(), true, true, true,
                grabbedFace: true, raiseConnectedHalves: View.RaiseConnectedDiagonalHalves);

            return true;
        }

        bool precise = keys.HasFlag(EditorKey.Shift);
        bool stepped = keys.HasFlag(EditorKey.Alt);

        _before.Restore();

        if (_hills is not null)
            edits.Gestures.ApplyHeightMap(Room, sectors.Region, sectors.Arrow, part, _hills, height, precise, raw: stepped);
        else
            edits.Gestures.ApplyShape(Room, sectors.Region, sectors.Arrow, tool, part, height, precise, stepped);

        return true;
    }

    // Ctrl drags the second split, and the highlighted split goes before the edge of the surface.
    private SectorVerticalPart GetDraggedPart(EditorKey keys)
    {
        if (keys.HasFlag(EditorKey.Control))
            return changesFloor ? SectorVerticalPart.Floor2 : SectorVerticalPart.Ceiling2;

        if (modes.HighlightedSplit <= 1)
            return changesFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS;

        int extra = modes.HighlightedSplit - 2;

        return changesFloor ? SectorVerticalPartExtensions.GetExtraFloorSplit(extra) : SectorVerticalPartExtensions.GetExtraCeilingSplit(extra);
    }
}
