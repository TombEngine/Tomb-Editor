#nullable enable

using System;
using System.Drawing;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Workbench.Settings;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// The grid paint tool: it stretches the picked texture over a square block of sectors, first over the highlighted one and then over each block that the pointer reaches. The blocks are counted from the
/// pressed sector on, and the pressed face decides which faces they paint.
/// </summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="modes">The size of the blocks.</param>
/// <param name="picks">The picked texture.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="edits">What puts the texture on the faces.</param>
/// <param name="paintedSector">Finds the sector under the pointer, or none while the pointer paints nothing.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room of the stroke.</param>
/// <param name="pressed">The face that was pressed.</param>
internal sealed class GridPaintGesture(
    ICurrent<ISelectionService> selection,
    IModeService modes,
    ICurrent<IPickService> picks,
    ISettings settings,
    ViewportEdits edits,
    Func<Point, PointedSector?> paintedSector,
    Action<Room?> redrawRoom,
    Room room,
    PointedSector pressed) : RoomEditGesture(selection, redrawRoom, room)
{
    /// <summary>Gets the sectors along one side of a block, which are also the rows of its texture.</summary>
    /// <param name="size">The size that the user chose.</param>
    /// <returns>The number of sectors.</returns>
    public static int GetBlockSize(PaintGridSize size) => size switch
    {
        PaintGridSize.Grid3x3 => 3,
        PaintGridSize.Grid4x4 => 4,
        _ => 2
    };

    /// <inheritdoc/>
    public override void Begin()
    {
        EditorKey keys = KeyboardState.ModifierKeys;

        Paint(subdivideWalls: keys.HasFlag(EditorKey.Control), unifyHeight: !keys.HasFlag(EditorKey.Shift), disableUndo: false);
    }

    /// <inheritdoc/>
    public override bool Move(Point location)
    {
        if (paintedSector(location) is not { } pointed)
            return false;

        int size = GetBlockSize(modes.Tool.GridSize);
        VectorInt2 way = pointed.Position - pressed.Position;
        VectorInt2 start = pressed.Position + new VectorInt2(FloorToBlock(way.X, size), FloorToBlock(way.Y, size));
        var block = new SectorSelection { Start = start, End = start + VectorInt2.One * (size - 1) };

        if (Selection.HighlightedSectors == block)
            return false;

        Selection.HighlightSectors(block);
        Paint(subdivideWalls: false, unifyHeight: true, disableUndo: true);
        return true;
    }

    private static int FloorToBlock(int sectors, int size)
        => (int)MathF.Floor((float)sectors / size) * size;

    private void Paint(bool subdivideWalls, bool unifyHeight, bool disableUndo)
        => edits.Texturing.TexturizeGroup(Room, Selection.HighlightedSectors, Selection.Sectors, picks.Value.Texture, pressed.Face, subdivideWalls, unifyHeight, disableUndo, GetRows());

    // The rows that the pieces of the walls take from the pressed one on, or null when the texture is stretched over the walls.
    private WallPieceRows? GetRows()
        => pressed.Face.IsWall() && settings.Get(UiStateSettings.GridPaintCountsWallPieces)
            ? WallPieceRows.From(Room, pressed.Position, pressed.Face, GetBlockSize(modes.Tool.GridSize))
            : null;
}
