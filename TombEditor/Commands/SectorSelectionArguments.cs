#nullable enable

using System;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The room and the sectors that the interactive commands of the Geometry and Sectors groups give a core from the selection of the editor. A selection that a core cannot take is refused with a
/// toast.
/// </summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="services">The cores of the sectors.</param>
internal sealed class SectorSelectionArguments(ISelectionService selection, INotificationService notifications, SectorServices services)
{
    /// <summary>The most rectangles that a selection may split into, and the most diagonal halves that a raise takes.</summary>
    public const int MaxCells = 256;

    /// <summary>
    /// Runs a core on the selected room and sectors and shows its refusal as a toast; with no selection that a core takes, it shows the toast that asks for one and runs nothing.
    /// </summary>
    /// <param name="core">Runs the core with the selection.</param>
    public void Run(Action<SectorServices, SelectedSectors> core)
    {
        if (Read() is { } selected)
            CommandRefusedException.ReportOn(notifications, () => core(services, selected));
    }

    /// <summary>Reads the selected room and sectors, or shows the toast that asks for them.</summary>
    /// <returns>The room and the sectors, or <see langword="null"/> when there is no selection that a core takes.</returns>
    public SelectedSectors? Read()
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return null;

        return TryGetRegion(selection.Sectors, out SectorRegion region) ? new SelectedSectors(room, region) : null;
    }

    /// <summary>Gives the whole sectors of a selection, or shows the toast that refuses a shape that splits into more rectangles than a sector command takes.</summary>
    /// <param name="sectors">The selection.</param>
    /// <param name="region">The sectors, each one whole.</param>
    /// <returns><see langword="false"/> when the shape has too many rectangles.</returns>
    public bool TryGetRegion(SectorSelection sectors, out SectorRegion region)
    {
        region = sectors.Region.Widened();

        if (region.IsWholeRectangle || region.ToRectangles().Count is var count && count <= MaxCells)
            return true;

        notifications.NotifyOrClear($"The selection splits into {count} rectangles, and the sector commands take at most {MaxCells}. Select a simpler shape, or change it in parts.", PopupType.Info);
        return false;
    }
}

/// <summary>What the selection gives a sector core.</summary>
/// <param name="Room">The selected room.</param>
/// <param name="Region">The selected sectors, each one whole.</param>
internal readonly record struct SelectedSectors(Room Room, SectorRegion Region);
