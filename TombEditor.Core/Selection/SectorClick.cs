using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// A press of the 3D view on a sector that selects it, until it turns into a drag. A click selects the part of the sector that was picked (a half of a split sector, when the setting asks
/// for halves); a drag always selects whole sectors. The press is a drag once the pointer is over another sector or has moved more than <see cref="DragDistance"/> pixels, so a whole split
/// sector can still be selected alone: press, move a little inside the sector, release.
/// </summary>
/// <param name="Location">Where the press was, in pixels of the view.</param>
/// <param name="Sector">The sector that was pressed.</param>
/// <param name="Picked">The part of the sector that the press picked: <see cref="SectorPart.Whole"/> or a half.</param>
/// <param name="Dragged">Whether the press has turned into a drag.</param>
public readonly record struct SectorClick(Vector2 Location, VectorInt2 Sector, SectorPart Picked, bool Dragged)
{
    /// <summary>The distance in pixels that the pointer moves before a press is a drag, the same as for a click in the void that clears the selection.</summary>
    public const float DragDistance = 8.0f;

    /// <summary>Gets the part of the pressed sector that the press selects: the picked part for a click, the whole sector for a drag.</summary>
    public SectorPart Part => Dragged ? SectorPart.Whole : Picked;

    /// <summary>
    /// Begins a press.
    /// </summary>
    /// <param name="location">Where the press is, in pixels of the view.</param>
    /// <param name="sector">The pressed sector.</param>
    /// <param name="picked">The picked part of the sector.</param>
    /// <returns>The press, not dragged yet.</returns>
    public static SectorClick Begin(Vector2 location, VectorInt2 sector, SectorPart picked)
        => new(location, sector, picked, false);

    /// <summary>
    /// Gives the press after the pointer has moved. Once a drag, it stays one.
    /// </summary>
    /// <param name="location">Where the pointer is, in pixels of the view.</param>
    /// <param name="hovered">The sector under the pointer.</param>
    /// <returns>The press.</returns>
    public SectorClick MovedTo(Vector2 location, VectorInt2 hovered)
    {
        if (Dragged || (hovered == Sector && Vector2.Distance(location, Location) <= DragDistance))
            return this;

        return this with { Dragged = true };
    }

    /// <summary>
    /// Gives the selection of the pressed sector alone, as the click selects it.
    /// </summary>
    /// <returns>The selection: the part of the sector that <see cref="Part"/> gives.</returns>
    public SectorSelection Selection()
        => new() { Region = new SectorRegion(new RectangleInt2(Sector, Sector)).WithPart(Sector, Part) };
}
