#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The arguments that the interactive commands of the Geometry and Sectors groups give a core from the selection of the editor: the slot of the selected room, the bounds of the selected sectors, and
/// the cells when the selection is not a whole rectangle. A selection that a core cannot take is refused with the toast of the old commands.
/// </summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="services">The cores of the sectors.</param>
internal sealed class SectorSelectionArguments(ISelectionService selection, INotificationService notifications, UserSectorServices services)
{
    /// <summary>
    /// Runs a core on the selected room and sectors and shows its refusal as a toast; with no selection that a core takes, it shows the toast that asks for one and runs nothing.
    /// </summary>
    /// <param name="core">Runs the core with the arguments of the selection.</param>
    public void Run(Func<SectorServices, SelectedSectors, SectorEditResult> core)
    {
        if (Read() is not { } selected)
            return;

        CommandRefusedException.ReportOn(notifications, () => core(services, selected));
    }

    /// <summary>Reads the selected room and sectors, or shows the toast that asks for them.</summary>
    /// <returns>The slot, the bounds and the cells, or <see langword="null"/> when there is no selection that a core takes.</returns>
    public SelectedSectors? Read()
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return null;

        SectorSelection sectors = selection.Sectors;

        if (!TryGetCells(sectors, out IReadOnlyList<SectorRect>? cells))
            return null;

        return new SelectedSectors(services.GetSlot(room), SectorRect.From(sectors.Bounds), cells);
    }

    /// <summary>Gives the cells argument of a selection, or shows the toast that refuses a shape that splits into more rectangles than a sector command takes.</summary>
    /// <param name="sectors">The selection.</param>
    /// <param name="cells">The rectangles of the selection, or <see langword="null"/> for a whole rectangle.</param>
    /// <returns><see langword="false"/> when the shape has too many rectangles.</returns>
    public bool TryGetCells(SectorSelection sectors, out IReadOnlyList<SectorRect>? cells)
    {
        cells = SectorRect.CellsOf(sectors.Region);

        if (cells is null || cells.Count <= SectorRect.MaxCells)
            return true;

        notifications.NotifyOrClear($"The selection splits into {cells.Count} rectangles, and the sector commands take at most {SectorRect.MaxCells}. Select a simpler shape, or change it in parts.", PopupType.Info);
        return false;
    }
}

/// <summary>The arguments of a sector core that the selection gives.</summary>
/// <param name="Room">The slot of the selected room.</param>
/// <param name="Area">The bounds of the selected sectors.</param>
/// <param name="Cells">The rectangles of the selected sectors, or <see langword="null"/> when they are a whole rectangle.</param>
internal readonly record struct SelectedSectors(int Room, SectorRect Area, IReadOnlyList<SectorRect>? Cells);
