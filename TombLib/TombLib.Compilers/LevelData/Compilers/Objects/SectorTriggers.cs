#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.NG;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>The triggers of a sector that both compilers write.</summary>
internal static class SectorTriggers
{
    /// <summary>
    /// Gets the triggers of a sector that a compiler writes, the setup trigger first: those valid for the game version, sorted when there are several.
    /// A key, switch or pickup trigger alone has no action, which the engines do not accept; it is left out with a warning, and the list is empty.
    /// </summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="room">The room of the sector.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="position">The position of the sector in the room, for the warning.</param>
    /// <param name="progressReporter">Takes the warning.</param>
    public static List<TriggerInstance> Of(LevelSettings settings, Room room, Sector sector, VectorInt2 position, IProgressReporter progressReporter)
    {
        var triggers = sector.Triggers.Where(t => NgParameterInfo.TriggerIsValid(settings, t)).ToList();

        if (triggers.Count == 1 && triggers[0].TriggerType is TriggerType.Key or TriggerType.Switch or TriggerType.Pickup)
        {
            progressReporter.ReportWarn("Key, switch or pickup trigger in room " + room + " at sector (" + position.X + "," + position.Y +
                                        ") has no additional actions and will be ignored.");
            return [];
        }

        if (triggers.Count > 1)
            TriggerInstance.SortTriggerList(ref triggers);

        return triggers;
    }
}
