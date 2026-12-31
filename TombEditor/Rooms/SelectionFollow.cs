#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Rendering;

namespace TombEditor.Rooms;

/// <summary>Keeps the selection of the user on its place in the level while rooms change under it.</summary>
internal static class SelectionFollow
{
    /// <summary>Selects the rooms that took the place of selected ones, and the sectors at their new place.</summary>
    /// <param name="selection">The selection.</param>
    /// <param name="replacements">The new room of each old one. The other rooms stay.</param>
    /// <param name="move">Gives the new place of sectors of an old room.</param>
    /// <param name="keepsArrow">Whether the arrow of the selection points at the same side as before.</param>
    public static void Follow(ISelectionService selection, IReadOnlyDictionary<Room, Room> replacements, Func<Room, SectorRegion, SectorRegion> move, bool keepsArrow = true)
    {
        if (selection.Room is not { } first || !selection.Rooms.Any(replacements.ContainsKey))
            return;

        SectorSelection sectors = selection.Sectors;
        LastSelectionType lastKind = selection.LastKind;

        // Another choice of rooms clears the sectors.
        selection.SelectRooms([.. selection.Rooms.Select(room => replacements.GetValueOrDefault(room, room)).Distinct()]);

        if (!sectors.Valid)
            return;

        if (replacements.TryGetValue(first, out Room? current))
        {
            SectorRegion moved = move(first, sectors.Region).Intersect(current.LocalArea);

            sectors = moved.IsEmpty
                ? SectorSelection.None
                : new SectorSelection { Region = moved, Arrow = keepsArrow ? sectors.Arrow : ArrowType.EntireFace };
        }

        selection.SelectSectors(sectors);

        if (lastKind == LastSelectionType.SpatialObject)
            selection.NoteObjectSelected();
    }
}
