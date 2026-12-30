#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>The static meshes with a slot that the game has no place for (<see cref="StaticSlots"/>).</summary>
internal static class HighStaticSlots
{
    /// <summary>Warns once about each kind of static mesh with such a slot, with the number of them and the place of the first one. One that no wad has is not in the level file and has no warning here. Those that are not placed have one warning together.</summary>
    /// <param name="level">The level.</param>
    /// <param name="rooms">The rooms in the order of the level file.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static void Report(Level level, IEnumerable<Room> rooms, IProgressReporter progressReporter)
    {
        LevelSettings settings = level.Settings;

        IEnumerable<IGrouping<ItemType, StaticInstance>> kinds = rooms
            .SelectMany(static room => room.Objects.OfType<StaticInstance>())
            .Where(instance => !MissingObjects.IsMissing(instance, settings))
            .GroupBy(static instance => instance.ItemType);

        foreach (IGrouping<ItemType, StaticInstance> kind in kinds)
        {
            StaticInstance first = kind.First();

            if (StaticSlots.ProblemOf(first, settings.Engine) is not { } problem)
                continue;

            progressReporter.ReportWarn(problem + " " + StaticSlots.AdviceFor(settings.Engine) + " (" + kind.Count() + " placed, the first in room '" + first.Room + "' at sector (" +
                                        first.SectorPosition.X + "," + first.SectorPosition.Y + ").)");
        }

        if (StaticSlots.ProblemOfUnplaced(level) is { } unplaced)
            progressReporter.ReportWarn(unplaced + " " + StaticSlots.AdviceForUnplaced);
    }
}
