#nullable enable

using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// The places of a trigger among the triggers of each sector that it covers. The order of the triggers of a sector is data of the level, and a trigger that joins a sector comes last, so an
/// edit that takes a trigger off its sectors and puts it (or the pieces that replace it) back restores the places afterwards.
/// </summary>
internal sealed class SectorTriggerPlaces
{
    private readonly List<(Sector Sector, int Index)> _places = [];

    private SectorTriggerPlaces()
    { }

    /// <summary>Reads the places of a trigger.</summary>
    /// <param name="room">The room of the trigger.</param>
    /// <param name="trigger">The trigger, which is on every sector of its area.</param>
    /// <returns>The places.</returns>
    public static SectorTriggerPlaces Of(Room room, TriggerInstance trigger)
    {
        var places = new SectorTriggerPlaces();
        RectangleInt2 area = trigger.Area;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];

                places._places.Add((sector, sector.Triggers.IndexOf(trigger)));
            }
        }

        return places;
    }

    /// <summary>Moves the last trigger of each of the sectors, the one that joined it again, to the place that was read.</summary>
    public void Restore()
    {
        foreach ((Sector sector, int index) in _places)
        {
            TriggerInstance last = sector.Triggers[^1];

            sector.Triggers.RemoveAt(sector.Triggers.Count - 1);
            sector.Triggers.Insert(index, last);
        }
    }
}
