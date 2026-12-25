#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.WPF;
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
    /// One request per object that is copied, each with its own slot, or <see langword="null"/> when the user canceled. A slot that is taken in the destination is one that the user
    /// chose to replace; no two requests share a slot.
    /// </returns>
    /// <remarks>
    /// A moveable of an older game that goes into a wad of the newer engine takes its first compatible slot there; when it has several, the user chooses among them. When it has none,
    /// the slot with its number belongs to another object there, so the user is told so and chooses a slot. The same goes for a moveable of the newer engine that goes into a wad of an
    /// older game, but the user can choose any other slot for it as well. An object whose
    /// slot is taken in the destination asks whether to replace it (Yes), to choose another slot (No) or to stop (Cancel). An object whose slot an earlier object of the copy takes
    /// cannot replace that object, so it asks for another slot right away. When the slot window gives a slot that an earlier object of the copy took, the user is told so and the
    /// window opens again. A moveable whose compatible slots the earlier objects of the copy took all has no slot to go to: the user is told so and that object is left out.
    /// </remarks>
    public static IReadOnlyList<CopyRequest>? AskSlots(Wad2 source, Wad2 destination, IReadOnlyList<IWadObjectId> ids, bool alwaysChooseId, IWadObjectPrompts prompts)
    {
        var pendingRemovals = new List<IWadObjectId>();
        var requests = new List<CopyRequest>();

        bool IsTaken(IWadObjectId id) => destination.Contains(id) && !pendingRemovals.Contains(id);
        bool IsTakenByCopy(IWadObjectId id) => requests.Any(request => id.Equals(request.To));

        // Figure out the new ids if there are any id collisions
        var newIds = ids.ToArray();
        var allowedMoveableSlots = new Dictionary<int, HashSet<uint>>();
        var withoutCompatibleSlot = new HashSet<int>();

        var engine = EngineSpec.OfOrUnknown(destination.GameVersion);

        // The same number is another object when only one of the two wads has the slots of TombEngine.
        if (engine.RemapsSlotsOf(source.GameVersion))
        {
            for (int i = 0; i < ids.Count; ++i)
            {
                if (ids[i] is not WadMoveableId moveableId)
                    continue;

                var compatibleSlots = engine.FindMoveableSlots(source.GameVersion, moveableId.TypeId);

                if (compatibleSlots.Count == 0)
                {
                    withoutCompatibleSlot.Add(i);
                    continue;
                }

                var allowedSlots = new HashSet<uint>(compatibleSlots);

                allowedMoveableSlots[i] = allowedSlots;
                newIds[i] = new WadMoveableId(allowedSlots.First());
            }
        }

        for (int i = 0; i < ids.Count; ++i)
        {
            if (!source.Contains(ids[i]))
                continue;

            bool hasNoCompatibleSlot = withoutCompatibleSlot.Contains(i);
            bool mustChooseSlot = hasNoCompatibleSlot || (newIds[i] is WadMoveableId && allowedMoveableSlots.TryGetValue(i, out var filteredSlots) && filteredSlots.Count > 1);
            bool takenByCopy = IsTakenByCopy(newIds[i]);

            if (alwaysChooseId || mustChooseSlot || takenByCopy || IsTaken(newIds[i]))
            {
                // Ask for the new slot: whether to replace the occupied one first, unless the user picks a slot anyway.
                var answer = alwaysChooseId || mustChooseSlot || takenByCopy
                    ? MessageBoxOutcome.No
                    : prompts.AskReplaceOccupiedSlot("The id " + newIds[i].ToString(destination.GameVersion) + " is already occupied in the destination wad.\n" +
                                                     "Do you want to replace it (Yes) or to select another Id (No)?");

                if (answer == MessageBoxOutcome.Cancel)
                    return null;

                if (answer == MessageBoxOutcome.No)
                {
                    IEnumerable<uint>? allowedSlots = newIds[i] is WadMoveableId && allowedMoveableSlots.TryGetValue(i, out filteredSlots) ? filteredSlots : null;

                    // Only the slots of TombEngine are bound to the objects that the catalog names for them.
                    if (allowedSlots is not null && !engine.Wads.HasTombEngineSlots && (alwaysChooseId || !mustChooseSlot || takenByCopy))
                        allowedSlots = null;

                    // The slot window hides the slots of the earlier objects of the copy, so it would offer nothing to an object whose allowed slots they took all.
                    if (allowedSlots is not null && allowedSlots.All(slot => IsTakenByCopy(new WadMoveableId(slot))))
                    {
                        prompts.TellSlotUnavailable("Every slot that " + ids[i].ToString(source.GameVersion) + " can take in the destination wad is taken by another object of this copy, " +
                                                    "so it is not copied.");
                        continue;
                    }

                    // The slot window does not name the object that it asks for.
                    if (hasNoCompatibleSlot && !alwaysChooseId)
                    {
                        prompts.TellSlotUnavailable(string.Format(AppLocalization.Instance["WadTool.CopyObjects.NoCounterpart"], ids[i].ToString(source.GameVersion), engine.Name));
                    }

                    IWadObjectId? chosenId;

                    // The slot window is asked again when it still gives a slot of an earlier object of the copy, as it does when a slot is typed in or it has no free slot to offer.
                    while (true)
                    {
                        chosenId = prompts.PickSlot(destination, newIds[i], SlotsOfKind(requests, newIds[i]), allowedSlots);

                        if (chosenId is null)
                            return null;

                        if (!IsTakenByCopy(chosenId))
                            break;

                        prompts.TellSlotUnavailable("The slot " + chosenId.ToString(destination.GameVersion) + " is taken by another object of this copy. Choose another slot.");
                    }

                    if (IsTaken(chosenId))
                        pendingRemovals.Add(chosenId);

                    newIds[i] = chosenId;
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

    // The slot numbers that the requests take among the slots of the kind of an id, which the slot window of that kind hides.
    private static List<uint> SlotsOfKind(IEnumerable<CopyRequest> requests, IWadObjectId kind)
    {
        var slots = new List<uint>();

        foreach (var request in requests)
        {
            if (request.To?.GetType() != kind.GetType())
                continue;

            if (request.To is WadMoveableId moveableId)
                slots.Add(moveableId.TypeId);
            else if (request.To is WadStaticId staticId)
                slots.Add(staticId.TypeId);
            else if (request.To is WadSpriteSequenceId sequenceId)
                slots.Add(sequenceId.TypeId);
        }

        return slots;
    }
}
