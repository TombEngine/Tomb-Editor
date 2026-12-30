#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Makes the open space of a level with the floors that its objects make, as they are when the level begins.
/// </summary>
public static class BridgedSpace
{
    /// <summary>
    /// Makes the space with its bridges, its floors that break, its shut trapdoors and the drawbridges that are down from the beginning. Lara gets through a floor that breaks and through a trapdoor that she opens herself or
    /// that is open from the beginning; she can stand on them as well.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="flipMapsOn">The flip groups whose flip map is on, or <see langword="null"/> for none.</param>
    /// <returns>The space.</returns>
    public static LevelSpace Create(Level level, IReadOnlySet<int>? flipMapsOn = null)
    {
        var space = new LevelSpace(level, flipMapsOn);
        var kinds = new Dictionary<uint, (string SlotName, DeckKind? Kind)>();

        // The objects of a base room stay when it turns.
        foreach (Room room in space.Rooms.SelectMany(static room => new[] { LevelSpace.BaseOf(room), room }.Distinct()))
        {
            foreach (MoveableInstance moveable in room.Objects.OfType<MoveableInstance>())
            {
                uint id = moveable.WadObjectId.TypeId;

                if (!kinds.TryGetValue(id, out (string SlotName, DeckKind? Kind) known))
                {
                    string slotName = PlayRoles.SlotName(level.Settings.GameVersion, id);
                    kinds[id] = known = (slotName, DeckObjects.KindOf(slotName));
                }

                if (known.Kind is { } kind && !MissingObjects.IsMissing(moveable, level.Settings))
                    Lay(space, moveable, kind, known.SlotName);
            }
        }

        return space;
    }

    private static void Lay(LevelSpace space, MoveableInstance moveable, DeckKind kind, string slotName)
    {
        bool isOpen = kind == DeckKind.OwnTrapdoor || new PlayDoor(moveable, PlayRole.None, missing: false).StartsOpen;

        foreach (Deck deck in DeckObjects.Lay(space, moveable, kind, slotName))
        {
            deck.CanStand = kind != DeckKind.Drawbridge || isOpen;
            deck.CanPass = kind is DeckKind.Breaking or DeckKind.Drawbridge || kind is not DeckKind.Bridge && isOpen;
        }
    }
}
