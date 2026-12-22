#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The arguments that the interactive commands of the Geometry and Sectors groups give a core from the selection of the editor: the slot of the selected room, the bounds of the selected sectors, and
/// the cells when the selection is not a whole rectangle. A selection that a core cannot take is refused with the toast of the old commands.
/// </summary>
internal static class SectorSelectionArguments
{
    /// <summary>
    /// Runs a core on the selected room and sectors and shows its refusal as a toast; with no selection that a core takes, it shows the toast that asks for one and runs nothing.
    /// </summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="core">Runs the core with the arguments of the selection.</param>
    public static void Run(CommandArgs args, Func<SectorServices, SelectedSectors, SectorEditResult> core)
    {
        SectorServices services = SectorServices.For(args.Editor);

        if (Read(args, services) is not { } selected)
            return;

        CommandRefusedException.ReportOn(args.Editor, () => core(services, selected));
    }

    /// <summary>Reads the selected room and sectors, or shows the toast that asks for them.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="services">Gives the slot of the room.</param>
    /// <returns>The slot, the bounds and the cells, or <see langword="null"/> when there is no selection that a core takes.</returns>
    public static SelectedSectors? Read(CommandArgs args, ISectorServices services)
    {
        if (!EditorActions.CheckForRoomAndSectorSelection(args.Window))
            return null;

        SectorSelection selection = args.Editor.SelectedSectors;

        if (!TryGetCells(args.Editor, selection, out IReadOnlyList<SectorRect>? cells))
            return null;

        return new SelectedSectors(services.GetSlot(args.Editor.SelectedRoom), SectorRect.From(selection.Bounds), cells);
    }

    /// <summary>Gives the cells argument of a selection, or shows the toast that refuses a shape that splits into more rectangles than a sector command takes.</summary>
    /// <param name="editor">The editor that shows the toast.</param>
    /// <param name="selection">The selection.</param>
    /// <param name="cells">The rectangles of the selection, or <see langword="null"/> for a whole rectangle.</param>
    /// <returns><see langword="false"/> when the shape has too many rectangles.</returns>
    public static bool TryGetCells(Editor editor, SectorSelection selection, out IReadOnlyList<SectorRect>? cells)
    {
        cells = SectorRect.CellsOf(selection.Region);

        if (cells is null || cells.Count <= SectorRect.MaxCells)
            return true;

        editor.SendMessage($"The selection splits into {cells.Count} rectangles, and the sector commands take at most {SectorRect.MaxCells}. Select a simpler shape, or change it in parts.", PopupType.Info);
        return false;
    }
}

/// <summary>The arguments of a sector core that the selection gives.</summary>
/// <param name="Room">The slot of the selected room.</param>
/// <param name="Area">The bounds of the selected sectors.</param>
/// <param name="Cells">The rectangles of the selected sectors, or <see langword="null"/> when they are a whole rectangle.</param>
internal readonly record struct SelectedSectors(int Room, SectorRect Area, IReadOnlyList<SectorRect>? Cells);
