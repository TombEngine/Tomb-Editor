#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.IO;

/// <summary>
/// The slots of TombEngine that the objects of one TR4 project get. The catalog names most of them. The others get the free ANIMATING slots one after the other, over all wads of the project, and an
/// object that several wads have gets the same slot in each, so that the first of these wads goes before the others as it did.
/// </summary>
internal sealed class TombEngineSlotMap
{
    // The first slot of its kind that no old engine has.
    private const string FirstFreeSlotName = "ANIMATING33";

    private readonly Dictionary<uint, uint> _moveables = [];
    private readonly Dictionary<uint, uint> _sprites = [];
    private uint _nextFreeSlot = SlotOf(FirstFreeSlotName);

    /// <summary>Gets the slot of a moveable that the catalog names.</summary>
    /// <param name="name">The name in the catalog of TombEngine.</param>
    /// <exception cref="InvalidOperationException">The catalog does not have the name.</exception>
    public static uint SlotOf(string name)
        => TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) ?? throw new InvalidOperationException($"The catalog of TombEngine has no slot {name}.");

    /// <summary>Gives a moveable of a wad its slot.</summary>
    /// <param name="slot">The slot in TR4.</param>
    /// <param name="isInCatalog">Whether TombEngine has a slot for the object, so that it did not need a free one.</param>
    public uint AssignMoveable(uint slot, out bool isInCatalog)
    {
        IReadOnlyList<uint> named = TrCatalog.GetMoveableTombEngineSlots(TRVersion.Game.TR4, slot);
        isInCatalog = named.Count > 0;

        return Assign(_moveables, slot, isInCatalog ? named[0] : null);
    }

    /// <summary>Gives a sprite sequence of a wad its slot.</summary>
    /// <param name="slot">The slot in TR4.</param>
    public uint AssignSprites(uint slot)
        => Assign(_sprites, slot, TrCatalog.GetSpriteSequenceTombEngineSlot(TRVersion.Game.TR4, slot));

    /// <summary>Finds the slot that a moveable of the wads has got.</summary>
    /// <param name="slot">The slot in TR4.</param>
    /// <param name="newSlot">The slot in TombEngine.</param>
    /// <returns><see langword="false"/> for a moveable that no wad has.</returns>
    public bool TryFindMoveable(uint slot, out uint newSlot)
        => _moveables.TryGetValue(slot, out newSlot);

    private uint Assign(Dictionary<uint, uint> assigned, uint slot, uint? named)
    {
        if (!assigned.TryGetValue(slot, out uint newSlot))
        {
            newSlot = named ?? _nextFreeSlot++;
            assigned.Add(slot, newSlot);
        }

        return newSlot;
    }
}
