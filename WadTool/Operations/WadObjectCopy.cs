#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>One object that a copy reads, and the slot that the caller asked for.</summary>
/// <param name="From">The object in the wad that the copy reads.</param>
/// <param name="To">The slot in the destination wad, or <see langword="null"/> for the slot that the copy chooses.</param>
internal sealed record CopyRequest(IWadObjectId From, IWadObjectId? To);

/// <summary>One object of a planned copy and the slot that it goes to.</summary>
/// <param name="From">The object in the wad that the copy reads.</param>
/// <param name="To">The slot in the destination wad.</param>
internal sealed record CopyPlanItem(IWadObjectId From, IWadObjectId To);

/// <summary>A copy of objects that every question has been answered for: the slots, the slots that are replaced and the reference wad of a conversion.</summary>
/// <param name="Items">The objects and their slots.</param>
/// <param name="Replaced">The slots of the destination wad whose objects the copy replaces.</param>
/// <param name="ReferenceWad">The reference wad of a conversion to the newer engine, or <see langword="null"/> when the copy converts nothing.</param>
internal sealed record CopyPlan(IReadOnlyList<CopyPlanItem> Items, IReadOnlyList<IWadObjectId> Replaced, Wad2? ReferenceWad);

/// <summary>
/// Copies objects into the destination wad without a question: the core of <c>object.copy</c>. Where the copy of the window asks (an occupied slot, one of several slots of the other
/// engine, an object without a slot there, the incompatible Lara), the caller has answered in advance, and a copy that would need another answer is refused before anything changes.
/// </summary>
/// <remarks>
/// The conversion is the one of the window: a moveable of an older game that goes into a wad of the newer engine takes its compatible slot and is converted with the reference wad, and Lara
/// is either copied as she is or replaced by the Lara of the reference wad. A moveable of the newer engine that goes into a wad of an older game takes the slot that the older game has for it.
/// </remarks>
internal static class WadObjectCopy
{
    /// <summary>Checks a copy and chooses its slots; nothing changes.</summary>
    /// <param name="source">The wad that the copy reads.</param>
    /// <param name="destination">The destination wad, which may be the same wad as the source.</param>
    /// <param name="requests">The objects and the slots that the caller asked for.</param>
    /// <param name="replace">Whether a copy may replace an object of the destination.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    /// <param name="referenceWadPath">The reference wad of the newer engine.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentException">
    /// An object is missing, a slot is of another kind, taken twice, occupied without <paramref name="replace"/>, or not compatible with the newer engine, or an object has no slot or several in the other
    /// engine and the caller gave none.
    /// </exception>
    /// <exception cref="InvalidOperationException">The reference Lara was asked for and the reference wad has none.</exception>
    public static CopyPlan Plan(Wad2 source, Wad2 destination, IReadOnlyList<CopyRequest> requests, bool replace, bool useReferenceLara, string referenceWadPath)
    {
        bool sameWad = ReferenceEquals(source, destination);
        var engine = EngineSpec.OfOrUnknown(destination.GameVersion);
        bool remapsSlots = engine.RemapsSlotsOf(source.GameVersion);
        var items = new List<CopyPlanItem>();
        var replaced = new List<IWadObjectId>();

        foreach (var request in requests)
        {
            if (source.TryGet(request.From) is null)
                throw new ArgumentException("The wad to copy from has no object in the slot " + request.From.ToString(source.GameVersion) + ".");

            var target = ChooseSlot(source, destination, request, remapsSlots);

            if (sameWad && (target.Equals(request.From) || requests.Any(other => other.From.Equals(target))))
                throw new ArgumentException("An object of the destination wad cannot be copied into the slot " + target.ToString(destination.GameVersion) + ", which is a slot that the copy reads.");

            if (items.Any(item => item.To.Equals(target)))
                throw new ArgumentException("Two objects would be copied into the slot " + target.ToString(destination.GameVersion) + ".");

            if (destination.Contains(target))
            {
                if (!replace)
                    throw new ArgumentException("The slot " + target.ToString(destination.GameVersion) + " of the destination wad is occupied. Give another slot, or replace to replace its object.");

                replaced.Add(target);
            }

            items.Add(new CopyPlanItem(request.From, target));
        }

        Wad2? referenceWad = null;

        if (remapsSlots && engine.Wads.HasTombEngineSlots && items.Any(item => item.From is WadMoveableId))
        {
            referenceWad = File.Exists(referenceWadPath) ? Wad2Loader.LoadFromFile(referenceWadPath, true) : new Wad2();

            if (useReferenceLara && items.Any(item => item.From.Equals(WadMoveableId.Lara)) && !referenceWad.Moveables.ContainsKey(WadMoveableId.Lara))
                throw new InvalidOperationException("The reference wad of the newer engine has no Lara, so she cannot be replaced: copy her without useReferenceLara.");
        }

        return new CopyPlan(items, replaced, referenceWad);
    }

    /// <summary>Copies the objects of a plan into the destination wad.</summary>
    /// <param name="source">The wad that the copy reads.</param>
    /// <param name="destination">The destination wad.</param>
    /// <param name="plan">The plan, which <see cref="Plan"/> made for these wads.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    public static void Copy(Wad2 source, Wad2 destination, CopyPlan plan, bool useReferenceLara)
    {
        bool leavesTombEngine = !EngineSpec.OfOrUnknown(destination.GameVersion).Wads.HasTombEngineSlots && EngineSpec.OfOrUnknown(source.GameVersion).Wads.HasTombEngineSlots;

        // Every object is read before the first change, so a copy within one wad reads the objects as they were.
        var objects = plan.Items.Select(item => source.TryGet(item.From)).ToList();

        foreach (var id in plan.Replaced)
            destination.Remove(id);

        for (int i = 0; i < plan.Items.Count; i++)
        {
            var wadObject = objects[i];

            // Moveables of an older game need the conversion of the newer engine; the slot of Lara is copied as she is unless the reference Lara replaces her.
            if (plan.ReferenceWad is { } referenceWad && wadObject is WadMoveable legacy)
            {
                var moveable = legacy.Clone();

                if (moveable.Id.TypeId == WadMoveableId.Lara.TypeId)
                {
                    if (useReferenceLara)
                        moveable = referenceWad.Moveables[WadMoveableId.Lara].Clone();
                }
                else
                {
                    moveable.ConvertMoveable(source.GameVersion, referenceWad);
                }

                wadObject = moveable;
            }
            else if (leavesTombEngine && wadObject is WadMoveable moveable)
            {
                wadObject = moveable.Clone().ConvertCommandsFromTombEngine(destination.GameVersion);
            }

            destination.Add(plan.Items[i].To, wadObject);
        }
    }

    private static IWadObjectId ChooseSlot(Wad2 source, Wad2 destination, CopyRequest request, bool remapsSlots)
    {
        var engine = EngineSpec.OfOrUnknown(destination.GameVersion);

        IReadOnlyList<uint> compatible = remapsSlots && request.From is WadMoveableId moveableId
            ? engine.FindMoveableSlots(source.GameVersion, moveableId.TypeId)
            : [];

        if (request.To is { } to)
        {
            if (to.GetType() != request.From.GetType())
                throw new ArgumentException("An object cannot be copied into a slot of another kind: " + request.From.ToString(source.GameVersion) + " to " + to.ToString(destination.GameVersion) + ".");

            // Only the slots of TombEngine are bound to the objects that the catalog names for them.
            if (engine.Wads.HasTombEngineSlots && compatible.Count > 0 && to is WadMoveableId target && !compatible.Contains(target.TypeId))
                throw new ArgumentException("The slot " + to.ToString(destination.GameVersion) + " is not compatible with " + request.From.ToString(source.GameVersion) + "; the compatible slots are " + string.Join(", ", compatible) + ".");

            return to;
        }

        if (compatible.Count > 1)
            throw new ArgumentException(request.From.ToString(source.GameVersion) + " has several compatible slots in " + engine.Name + " (" + string.Join(", ", compatible) + "): give the slot to copy it to.");

        if (compatible.Count == 1)
            return new WadMoveableId(compatible[0]);

        // The slot with the same number belongs to another object in the other engine.
        if (remapsSlots && request.From is WadMoveableId)
            throw new ArgumentException(request.From.ToString(source.GameVersion) + " has no counterpart in " + engine.Name + ": give the slot to copy it to.");

        return request.From;
    }
}
