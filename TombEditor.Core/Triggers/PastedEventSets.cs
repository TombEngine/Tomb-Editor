using System.Collections.Generic;
using System.Linq;
using TombEditor.Naming;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>Fits the event sets that pasted volumes bring along into the level that gets them.</summary>
public static class PastedEventSets
{
    /// <summary>
    /// Gives each volume the event set of the level that is the same as its own, if there is one. An event set whose name belongs to a different one of the level gets the name of a copy, because
    /// nodes find an event set by its name. The event sets that are new are not added to the level.
    /// </summary>
    /// <param name="levelSets">The event sets of the volumes of the level.</param>
    /// <param name="volumes">The pasted volumes, which no level uses yet.</param>
    public static void Fit(IReadOnlyList<EventSet> levelSets, IEnumerable<VolumeInstance> volumes)
    {
        VolumeInstance[] withSet = [.. volumes.Where(static volume => volume.EventSet is not null)];
        EventSet[] pastedSets = [.. withSet.Select(static volume => volume.EventSet!).Distinct<EventSet>(ReferenceEqualityComparer.Instance)];
        List<EventSet> known = [.. levelSets];
        var fitting = new Dictionary<EventSet, EventSet>(ReferenceEqualityComparer.Instance);

        foreach (EventSet pasted in pastedSets)
        {
            // An earlier paste can have left a copy of the set under one of the next names.
            while (known.Exists(set => set.Name == pasted.Name) && !known.Exists(pasted.Equals))
            {
                string oldName = pasted.Name;
                string newName = CopyName.Of(oldName);

                pasted.Name = newName;
                EventSetNames.Replace(pastedSets, oldName, newName);
            }

            EventSet? same = known.Find(pasted.Equals);

            if (same is null)
                known.Add(pasted);

            fitting[pasted] = same ?? pasted;
        }

        foreach (VolumeInstance volume in withSet)
            volume.EventSet = fitting[volume.EventSet!];
    }
}
