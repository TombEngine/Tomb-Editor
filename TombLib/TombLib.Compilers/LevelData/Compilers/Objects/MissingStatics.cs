#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>The placed static meshes that no wad of the level has.</summary>
internal static class MissingStatics
{
    /// <summary>Warns once about each kind of static mesh that is placed but that no wad of the level has, with the number of them and the place of the first one.</summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="rooms">The rooms in the order of the level file.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static void Report(LevelSettings settings, IEnumerable<Room> rooms, IProgressReporter progressReporter)
    {
        IEnumerable<IGrouping<ItemType, StaticInstance>> kinds = rooms
            .SelectMany(static room => room.Objects.OfType<StaticInstance>())
            .Where(instance => MissingObjects.IsMissing(instance, settings))
            .GroupBy(static instance => instance.ItemType);

        foreach (IGrouping<ItemType, StaticInstance> kind in kinds)
        {
            StaticInstance first = kind.First();
            VectorInt2 sector = first.SectorPosition;

            progressReporter.ReportWarn("Static mesh '" + kind.Key + "' is missing in the *.wad files, so the game will not show it (" + kind.Count() + " placed, the first in room '" +
                                        first.Room + "' at sector (" + sector.X + "," + sector.Y + ")).");
        }
    }
}
