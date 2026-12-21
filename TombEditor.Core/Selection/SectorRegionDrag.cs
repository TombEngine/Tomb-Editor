using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;

namespace TombEditor.Selection;

/// <summary>What a drag that changes the selection does with the rectangle between its anchor and the pointer.</summary>
public enum SectorRegionDragMode
{
    /// <summary>The rectangle is added to the selection.</summary>
    Add,

    /// <summary>The rectangle is taken out of the selection.</summary>
    Remove,

    /// <summary>A click toggles the sector under the pointer; once the pointer leaves that sector, the rectangle is added.</summary>
    ToggleThenAdd
}

/// <summary>
/// A drag that adds sectors to the selection or takes them out of it, so the selection can be any shape. Every step starts again from the selection that the drag began with, so
/// dragging back over sectors gives them back their state.
/// </summary>
/// <param name="Original">The selected sectors when the drag began; <see cref="SectorRegion.Empty"/> when nothing was selected.</param>
/// <param name="Arrow">The arrow of the selection when the drag began, which the drag keeps.</param>
/// <param name="Anchor">The sector where the drag began.</param>
/// <param name="Mode">What the drag does with the rectangle between the anchor and the pointer.</param>
public readonly record struct SectorRegionDrag(SectorRegion Original, ArrowType Arrow, VectorInt2 Anchor, SectorRegionDragMode Mode)
{
    /// <summary>
    /// Begins a drag over a selection.
    /// </summary>
    /// <param name="selection">The selection; a selection that is not valid counts as no sector.</param>
    /// <param name="anchor">The sector under the pointer.</param>
    /// <param name="mode">What the drag does.</param>
    /// <returns>The drag.</returns>
    public static SectorRegionDrag Begin(SectorSelection selection, VectorInt2 anchor, SectorRegionDragMode mode)
        => new(selection.Valid ? selection.Region : SectorRegion.Empty, selection.Arrow, anchor, mode);

    /// <summary>
    /// Begins the drag of the 3D view, which adds sectors when it begins on a sector that is not selected and takes them out when it begins on a selected one. A click therefore
    /// toggles one sector.
    /// </summary>
    /// <param name="selection">The selection; a selection that is not valid counts as no sector.</param>
    /// <param name="anchor">The sector under the pointer.</param>
    /// <returns>The drag.</returns>
    public static SectorRegionDrag BeginAddOrRemove(SectorSelection selection, VectorInt2 anchor)
    {
        bool selected = selection.Valid && selection.Region.Contains(anchor);
        return Begin(selection, anchor, selected ? SectorRegionDragMode.Remove : SectorRegionDragMode.Add);
    }

    /// <summary>
    /// Gives the selected sectors when the pointer is over a sector.
    /// </summary>
    /// <param name="pointer">The sector under the pointer.</param>
    /// <returns>The sectors; <see cref="SectorRegion.Empty"/> when the drag took out the last of them.</returns>
    public SectorRegion RegionAt(VectorInt2 pointer)
    {
        var rectangle = new RectangleInt2(VectorInt2.Min(Anchor, pointer), VectorInt2.Max(Anchor, pointer));

        return Mode switch
        {
            SectorRegionDragMode.Remove => Original.Except(rectangle),
            SectorRegionDragMode.ToggleThenAdd when pointer == Anchor => Original.Contains(Anchor) ? Original.Without(Anchor) : Original.With(Anchor),
            _ => Original.Union(rectangle)
        };
    }

    /// <summary>
    /// Gives the selection when the pointer is over a sector, with the arrow that the selection had when the drag began.
    /// </summary>
    /// <param name="pointer">The sector under the pointer.</param>
    /// <returns>The selection; <see cref="SectorSelection.None"/> when no sector is left.</returns>
    public SectorSelection SelectionAt(VectorInt2 pointer)
    {
        SectorRegion region = RegionAt(pointer);
        return region.IsEmpty ? SectorSelection.None : new SectorSelection { Region = region, Arrow = Arrow };
    }
}
