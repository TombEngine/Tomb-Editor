#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Triggers;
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
        SectorTriggerChain chain = SectorTriggerChain.Of(settings, sector);

        if (chain.WaitsForObject && !chain.Actions.Any())
        {
            ReportNoActions(room, position, progressReporter);
            return [];
        }

        return [.. chain.Triggers];
    }

    /// <summary>Warns about a key, switch or pickup trigger that has nothing to set off, so it is left out.</summary>
    /// <param name="room">The room of the sector.</param>
    /// <param name="position">The position of the sector in the room.</param>
    /// <param name="progressReporter">Takes the warning.</param>
    public static void ReportNoActions(Room room, VectorInt2 position, IProgressReporter progressReporter)
    {
        progressReporter.ReportWarn("Key, switch or pickup trigger in room " + room + " at sector (" + position.X + "," + position.Y +
                                    ") has no additional actions and will be ignored.");
    }

    /// <summary>Warns once about each trigger that <see cref="Of"/> leaves out of its sectors, because the engine of the level does not have it.</summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="rooms">The rooms in the order of the level file.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static void ReportUnsupported(LevelSettings settings, IEnumerable<Room> rooms, IProgressReporter progressReporter)
    {
        foreach (TriggerInstance trigger in rooms.SelectMany(static room => room.Triggers).Where(trigger => !NgParameterInfo.TriggerIsValid(settings, trigger)))
        {
            progressReporter.ReportWarn("Trigger '" + trigger + "' at sector (" + trigger.Area.X0 + "," + trigger.Area.Y0 +
                                        ") was not included in the level because its type, target or values are not supported by " + settings.GameVersion + ".");
        }
    }

    /// <summary>Warns once about each timer that the game reads as another number (<see cref="SectorTimer"/>), each flip effect that never starts (<see cref="LoneFlipEffect"/>) and each value of a trigger that it does not take as it is meant (<see cref="TriggerMisreads"/>).</summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="rooms">The rooms in the order of the level file.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static void ReportMisreadValues(LevelSettings settings, IEnumerable<Room> rooms, IProgressReporter progressReporter)
    {
        foreach (Room room in rooms)
        {
            foreach (SectorTimer timer in SectorTimer.MisreadIn(settings, room))
                progressReporter.ReportWarn(timer.Describe(settings) + " It is at sector (" + timer.Sector.X + "," + timer.Sector.Y + ") of room " + room + ".");

            foreach (LoneFlipEffect effect in LoneFlipEffect.In(settings, room))
                progressReporter.ReportWarn(effect.Describe(settings) + " It is at sector (" + effect.Sector.X + "," + effect.Sector.Y + ") of room " + room + ". " + LoneFlipEffect.Advice);

            foreach (TriggerInstance trigger in room.Triggers.Where(trigger => NgParameterInfo.TriggerIsValid(settings, trigger)))
            {
                foreach (TriggerMisread misread in TriggerMisreads.Of(settings, trigger))
                    progressReporter.ReportWarn(misread.Problem + " It is at sector (" + trigger.Area.X0 + "," + trigger.Area.Y0 + ") of room " + room + ". " + misread.Advice);
            }
        }
    }
}
