#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>What a drag over sectors selects.</summary>
internal enum SectorSelectionKind
{
    /// <summary>The sectors, in place of the ones that are selected.</summary>
    Sectors,

    /// <summary>The sectors are added to the selected ones or taken out of them.</summary>
    AddedOrRemovedSectors,

    /// <summary>The objects in the sectors, which are highlighted meanwhile.</summary>
    Objects
}

/// <summary>Selects sectors, or the objects in them, from the pressed sector to the one under the pointer. The rules are those of <see cref="SectorClick"/> and <see cref="SectorRegionDrag"/>.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="modes">The tool of the editor.</param>
/// <param name="edits">What selects the objects.</param>
/// <param name="pointedSector">Finds the sector under the pointer.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="press">The press on the first sector.</param>
/// <param name="kind">What the drag selects.</param>
internal sealed class SectorSelectionGesture(
    ICurrent<ISelectionService> selection,
    IModeService modes,
    ViewportEdits edits,
    Func<Point, PointedSector?> pointedSector,
    Action<Room?> redrawRoom,
    SectorClick press,
    SectorSelectionKind kind) : IViewportGesture
{
    // Where the highlight of the objects began; null while the drag selects sectors.
    private Room? _highlightedRoom;
    // The press on a sector, which selects the picked half of a split sector until it turns into a drag; null for a drag that takes every sector at once.
    private SectorClick? _press;
    private SectorRegionDrag? _addedOrRemoved;

    /// <inheritdoc/>
    public void Begin()
    {
        ISelectionService current = selection.Value;

        switch (kind)
        {
            case SectorSelectionKind.Objects:
                _highlightedRoom = current.Room;
                current.HighlightSectors(new SectorSelection { Start = press.Sector, End = press.Sector });
                break;

            case SectorSelectionKind.AddedOrRemovedSectors:
                var drag = SectorRegionDrag.BeginAddOrRemove(current.Sectors, press.Sector, press.Picked);

                _press = press;
                _addedOrRemoved = drag;
                current.SelectSectors(drag.SelectionAt(press.Sector));
                break;

            default:
                _press = press;
                current.SelectSectors(press.Selection());
                break;
        }
    }

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (pointedSector(location) is not { } pointed)
            return false;

        ISelectionService current = selection.Value;

        // A press turns into a drag once it leaves its sector or moves far enough; from then on it selects whole sectors.
        _press = _press?.MovedTo(new Vector2(location.X, location.Y), pointed.Position);

        if (_addedOrRemoved is { } drag)
        {
            if (_press is { Dragged: true })
                _addedOrRemoved = drag = drag.Widened();

            return Select(current, drag.SelectionAt(pointed.Position));
        }

        // A click keeps the part of the sector that it picked.
        if (_press is { Dragged: false } || modes.Tool.Tool is not (EditorToolType.Selection or EditorToolType.Group or >= EditorToolType.Drag))
            return false;

        if (_highlightedRoom is null)
            return Select(current, new SectorSelection { Start = current.Sectors.Start, End = pointed.Position });

        var highlight = new SectorSelection { Start = current.HighlightedSectors.Start, End = pointed.Position };

        if (current.HighlightedSectors == highlight)
            return false;

        current.HighlightSectors(highlight);
        return true;
    }

    /// <inheritdoc/>
    public void End()
    {
        if (_highlightedRoom is not null && KeyboardState.ModifierKeys.HasFlag(EditorKey.Control))
            edits.Objects.SelectInArea(selection.Value.HighlightedSectors, false);

        EndHighlight();
    }

    /// <inheritdoc/>
    public void Cancel()
        => EndHighlight();

    /// <summary>Another tool, another mode or another room was selected. The drag goes on; one that selected objects selects sectors from then on.</summary>
    /// <returns><see langword="true"/>.</returns>
    public bool ChangeTool()
    {
        EndHighlight();
        return true;
    }

    private static bool Select(ISelectionService current, SectorSelection sectors)
    {
        if (current.Sectors == sectors)
            return false;

        current.SelectSectors(sectors);
        return true;
    }

    private void EndHighlight()
    {
        if (_highlightedRoom is not { } room)
            return;

        _highlightedRoom = null;
        selection.Value.HighlightSectors(SectorSelection.None);
        redrawRoom(room);
    }
}
