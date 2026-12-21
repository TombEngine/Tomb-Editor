#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Operations;

namespace WadTool.Features.Main;

/// <summary>
/// The questions of the copy from the source into the destination, which the main window asks before the copy changes anything: the slot of each object and whether an occupied slot is
/// replaced, and whether the character object of an older game is replaced by the one of the reference wad. The answers make the requests of <see cref="WadObjectCopy.Plan"/>.
/// </summary>
internal static class CopyQuestions
{
    /// <summary>Asks for the slots of the objects of a copy.</summary>
    /// <param name="source">The wad to copy from.</param>
    /// <param name="destination">The destination wad.</param>
    /// <param name="ids">The objects; those that the source does not have are left out.</param>
    /// <param name="alwaysChooseId"><see langword="true"/> to ask for the slot of every object, <see langword="false"/> to ask only where a slot is taken or not certain.</param>
    /// <param name="prompts">The prompts that ask.</param>
    /// <returns>
    /// One request per object, each with its slot, or <see langword="null"/> when the user canceled. A slot that is taken in the destination is one that the user chose to replace.
    /// </returns>
    /// <remarks>
    /// A moveable of an older game that goes into a wad of the newer engine takes its first compatible slot there; when it has several, the user chooses among them. An object whose
    /// slot is taken in the destination, or by an earlier object of the copy, asks whether to replace it (Yes), to choose another slot (No) or to stop (Cancel).
    /// </remarks>
    public static IReadOnlyList<CopyRequest>? AskSlots(Wad2 source, Wad2 destination, IReadOnlyList<IWadObjectId> ids, bool alwaysChooseId, IWadObjectPrompts prompts)
    {
        var listInProgress = new List<uint>();
        var pendingRemovals = new List<IWadObjectId>();

        bool IsTaken(IWadObjectId id) => destination.Contains(id) && !pendingRemovals.Contains(id);

        // Figure out the new ids if there are any id collisions
        var newIds = ids.ToArray();
        var allowedMoveableSlots = new Dictionary<int, HashSet<uint>>();

        // If destination is TombEngine, try to remap object IDs
        if (source.GameVersion != TRVersion.Game.TombEngine && destination.GameVersion == TRVersion.Game.TombEngine)
        {
            for (int i = 0; i < ids.Count; ++i)
            {
                if (ids[i] is not WadMoveableId moveableId)
                    continue;

                var compatibleSlots = TrCatalog.GetMoveableTombEngineSlots(source.GameVersion, moveableId.TypeId);

                if (compatibleSlots.Count == 0)
                    continue;

                var allowedSlots = new HashSet<uint>(compatibleSlots);

                allowedMoveableSlots[i] = allowedSlots;
                newIds[i] = new WadMoveableId(allowedSlots.First());
            }
        }

        var requests = new List<CopyRequest>();

        for (int i = 0; i < ids.Count; ++i)
        {
            if (!source.Contains(ids[i]))
                continue;

            bool mustChooseCompatibleMoveableSlot = newIds[i] is WadMoveableId && allowedMoveableSlots.TryGetValue(i, out var filteredSlots) && filteredSlots.Count > 1;

            // There also must not be collisions with the other custom assigned ids.
            bool collides = IsTaken(newIds[i]) || newIds.Take(i).Contains(newIds[i]);

            if (alwaysChooseId || mustChooseCompatibleMoveableSlot || collides)
            {
                // Ask for the new slot: whether to replace the occupied one first, unless the user picks a slot anyway.
                var answer = alwaysChooseId || mustChooseCompatibleMoveableSlot
                    ? MessageBoxOutcome.No
                    : prompts.AskReplaceOccupiedSlot("The id " + newIds[i].ToString(destination.GameVersion) + " is already occupied in the destination wad.\n" +
                                                     "Do you want to replace it (Yes) or to select another Id (No)?");

                if (answer == MessageBoxOutcome.Cancel)
                    return null;

                if (answer == MessageBoxOutcome.No)
                {
                    IEnumerable<uint>? allowedSlots = newIds[i] is WadMoveableId && allowedMoveableSlots.TryGetValue(i, out filteredSlots) ? filteredSlots : null;

                    if (prompts.PickSlot(destination, newIds[i], listInProgress, allowedSlots) is not { } chosenId)
                        return null;

                    if (IsTaken(chosenId))
                        pendingRemovals.Add(chosenId);

                    newIds[i] = chosenId;

                    if (chosenId is WadStaticId staticId)
                        listInProgress.Add(staticId.TypeId);
                    else if (chosenId is WadMoveableId moveableId)
                        listInProgress.Add(moveableId.TypeId);
                    else if (chosenId is WadSpriteSequenceId sequenceId)
                        listInProgress.Add(sequenceId.TypeId);
                }
                else if (IsTaken(newIds[i]))
                {
                    pendingRemovals.Add(newIds[i]);
                }
            }

            requests.Add(new CopyRequest(ids[i], newIds[i]));
        }

        return requests;
    }

    /// <summary>Asks whether the character object of an older game that a planned copy converts is replaced by the one of the reference wad.</summary>
    /// <param name="plan">The plan of the copy, planned without that replacement.</param>
    /// <param name="prompts">The prompts that ask, or tell that the reference wad has no character object.</param>
    /// <returns><see langword="true"/> when the user wants the character object of the reference wad.</returns>
    public static bool AskUseReferenceLara(CopyPlan plan, IWadObjectPrompts prompts)
    {
        if (plan.ReferenceWad is not { } referenceWad || !plan.Items.Any(static item => item.From.Equals(WadMoveableId.Lara)))
            return false;

        if (!referenceWad.Moveables.ContainsKey(WadMoveableId.Lara))
        {
            prompts.WarnReferenceWadMissing();
            return false;
        }

        return prompts.AskReplaceIncompatibleLara();
    }
}
