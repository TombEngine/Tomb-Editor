#nullable enable

using System;
using System.Drawing;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// The stroke of a tool of an extension that works on patches of sectors. The patches are counted from the pressed sector on, as the blocks of the grid paint tool, and the one under the pointer is
/// highlighted.
/// </summary>
/// <param name="strokes">Runs the strokes.</param>
/// <param name="tool">The tool.</param>
/// <param name="patch">The size of a patch.</param>
/// <param name="press">What was pressed.</param>
/// <param name="point">Finds what is under the pointer, or nothing that the tool works on.</param>
/// <param name="isChosen">Tells whether the tool is still chosen and its room selected.</param>
/// <param name="selection">The selection of the open level.</param>
/// <param name="room">The room of the stroke.</param>
internal sealed class SectorPatchGesture(
    ToolStrokes strokes,
    ExtensionTool tool,
    SectorPatch patch,
    ToolPoint press,
    Func<Point, ToolPoint?> point,
    Func<bool> isChosen,
    ICurrent<ISelectionService> selection,
    Room room) : ExtensionToolGesture(strokes, tool, patch, press with { Area = GetArea(GetBlock(patch, GetSector(press), GetSector(press)), room) }, point, isChosen)
{
    private readonly VectorInt2 _press = GetSector(press);
    private readonly bool _keepsPress = tool.Tool.KeepsPress;

    /// <summary>Gets the sectors of a patch, which can reach out of the room.</summary>
    /// <param name="patch">The size of the patch.</param>
    /// <param name="press">The sector that was pressed, from where the patches are counted.</param>
    /// <param name="pointed">The sector that the pointer is over.</param>
    /// <returns>The sectors.</returns>
    public static SectorSelection GetBlock(SectorPatch patch, VectorInt2 press, VectorInt2 pointed)
    {
        var start = new VectorInt2(
            press.X + (FloorDivide(pointed.X - press.X, patch.Width) * patch.Width),
            press.Y + (FloorDivide(pointed.Y - press.Y, patch.Length) * patch.Length));

        return new SectorSelection { Start = start, End = start + new VectorInt2(patch.Width - 1, patch.Length - 1) };
    }

    /// <inheritdoc/>
    public override void Begin()
    {
        selection.Value.HighlightSectors(GetBlock(patch, _press, _press));
        base.Begin();
    }

    /// <inheritdoc/>
    public override void End()
    {
        base.End();
        selection.Value.HighlightSectors(SectorSelection.None);
    }

    /// <inheritdoc/>
    public override void Cancel()
    {
        base.Cancel();
        selection.Value.HighlightSectors(SectorSelection.None);
    }

    /// <inheritdoc/>
    protected override ToolPoint? Find(Point location)
    {
        if (base.Find(location) is not { } next)
            return null;

        SectorSelection block = GetBlock(patch, _press, GetSector(next));

        if (!_keepsPress && selection.Value.HighlightedSectors == block)
            return null;

        selection.Value.HighlightSectors(block);

        return next with { Area = GetArea(block, room) };
    }

    private static VectorInt2 GetSector(ToolPoint point)
        => new(point.SectorX, point.SectorZ);

    private static int FloorDivide(int sectors, int size)
        => (int)Math.Floor((double)sectors / size);

    // What reaches out of the room is no part of the patch.
    private static SectorArea GetArea(SectorSelection block, Room room)
    {
        RectangleInt2 area = block.Bounds.Intersect(room.LocalArea);

        return new SectorArea(area.X0, area.Y0, area.X1 - area.X0 + 1, area.Y1 - area.Y0 + 1);
    }
}
