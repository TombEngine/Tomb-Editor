#nullable enable

using System;
using System.Linq;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Triggers;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Finds the sectors with a switch, key or pickup trigger that wait for the wrong object, and the pickups that such a trigger never notices.
/// </summary>
/// <remarks>
/// <para>
/// The engines take the target of the setup trigger as the number of the object that the sector waits for, whatever it is, and run the other triggers once that object is ready
/// (<c>TestTriggers</c> in TombEngine <c>Game/control/trigger.cpp</c> and in <c>game/control.cpp</c> of the classic engines): a switch that was used, a hole that was filled, a pickup that was taken. A door
/// that is the first target is awaited in the same way, so it does not open.
/// </para>
/// <para>
/// Only a target that can never be ready is a problem here: a target that is no object, a door, an item where a switch or a hole belongs, a switch or a hole where an item belongs, and any other kind of object when the
/// right one is behind it in the same sector. A dead enemy and a trap that came to rest look like a used switch to the engine, so those alone pass.
/// </para>
/// </remarks>
public static class AwaitedObjects
{
    // The bit that keeps a taken item in the level for its trigger, and the bit that makes the trigger ignore it.
    private const int NoticedOcb = 64;
    private const int IgnoredOcb = 128;

    private static readonly FindingFormat s_wrongTarget = new("Triggers.WrongTarget", "The sector of the trigger '{0}' waits for its first target, which is not {1}, so what the sector does never happens or happens at the wrong time.");
    private static readonly FindingFormat s_makeTarget = new("Triggers.MakeTarget", "Make {0} the target of the {1} trigger, and give the other target a trigger of the type {2} in the same sector.");
    private static readonly FindingFormat s_switch = new("Triggers.Switch", "the switch");
    private static readonly FindingFormat s_hole = new("Triggers.Hole", "the key hole or the puzzle hole");
    private static readonly FindingFormat s_item = new("Triggers.Item", "the item");
    private static readonly FindingFormat s_pickupIgnored = new("Triggers.PickupIgnored", "The pickup trigger '{0}' never fires: the OCB {1} of its item has the bit {2}, with which {3} does not tell the trigger that the item was taken.");
    private static readonly FindingFormat s_pickupNotNoticed = new("Triggers.PickupNotNoticed", "The pickup trigger '{0}' never fires: the OCB {1} of its item lacks the bit {2}, without which {3} does not tell the trigger that the item was taken.") { Kind = "Triggers.PickupIgnored" };
    private static readonly FindingFormat s_giveOcb = new("Triggers.GiveOcb", "Give the item the OCB {0}.");

    /// <summary>Tells what is wrong with the object that a sector waits for.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="chain">The triggers of the sector.</param>
    /// <returns>The problem and what to do about it, or <see langword="null"/> when the sector waits for nothing or for a fitting object.</returns>
    public static TriggerMisread? ProblemOf(LevelSettings settings, SectorTriggerChain chain)
    {
        if (!chain.WaitsForObject || chain.Setup is not { } setup)
            return null;

        if (IsWrong(settings, setup, chain))
        {
            FindingText wanted = Wanted(setup.TriggerType);

            return new TriggerMisread(s_wrongTarget.With(setup, wanted), s_makeTarget.With(wanted, setup.TriggerType, TriggerType.Trigger));
        }

        return setup is { TriggerType: TriggerType.Pickup, Target: MoveableInstance item } ? IgnoredPickup(settings, setup, item) : null;
    }

    private static bool IsWrong(LevelSettings settings, TriggerInstance setup, SectorTriggerChain chain)
    {
        if (setup.TargetType != TriggerTargetType.Object)
            return true;

        if (setup.Target is not MoveableInstance awaited)
            return false;

        PlaceableCategory category = CategoryOf(settings, awaited);

        if (Fits(setup.TriggerType, category) || category is PlaceableCategory.Other or PlaceableCategory.Internal or PlaceableCategory.AiObject)
            return false;

        if (chain.Triggers.Skip(1).Any(trigger => trigger is { TargetType: TriggerTargetType.Object, Target: MoveableInstance other } && Fits(setup.TriggerType, CategoryOf(settings, other))))
            return true;

        bool isItem = category is PlaceableCategory.Pickup or PlaceableCategory.KeyItem or PlaceableCategory.PuzzleItem;
        bool isDevice = category is PlaceableCategory.Switch or PlaceableCategory.KeyHole or PlaceableCategory.PuzzleHole;

        return PlayRoles.Of(settings.GameVersion, awaited.WadObjectId.TypeId) == PlayRole.Door || (setup.TriggerType == TriggerType.Pickup ? isDevice : isItem);
    }

    private static bool Fits(TriggerType type, PlaceableCategory category) => type switch
    {
        TriggerType.Switch => category == PlaceableCategory.Switch,
        TriggerType.Key => category is PlaceableCategory.KeyHole or PlaceableCategory.PuzzleHole,
        _ => category is PlaceableCategory.Pickup or PlaceableCategory.KeyItem or PlaceableCategory.PuzzleItem
    };

    // PickupTrigger asks for item_flags[3], which only the collision of an item with one of the two bits sets.
    private static TriggerMisread? IgnoredPickup(LevelSettings settings, TriggerInstance setup, MoveableInstance item)
    {
        if (!settings.Engine.Triggers.NeedsOcbForPickup || (item.Ocb & (NoticedOcb | IgnoredOcb)) == NoticedOcb
            || !Fits(TriggerType.Pickup, CategoryOf(settings, item)) || IsInContainer(settings, item))
            return null;

        bool isIgnored = (item.Ocb & IgnoredOcb) != 0;

        return new TriggerMisread(
            (isIgnored ? s_pickupIgnored : s_pickupNotNoticed).With(setup, item.Ocb, isIgnored ? IgnoredOcb : NoticedOcb, settings.Engine.Name),
            s_giveOcb.With((item.Ocb & ~IgnoredOcb) | NoticedOcb));
    }

    // Lara takes the items in a sarcophagus or a cupboard all at once, and the engine marks each of them as taken for its trigger.
    private static bool IsInContainer(LevelSettings settings, MoveableInstance item)
    {
        return item.Room is { } room && room.Objects.OfType<MoveableInstance>().Any(other => other.SectorPosition == item.SectorPosition && IsContainer(PlayRoles.SlotName(settings.GameVersion, other.WadObjectId.TypeId)));
    }

    /// <summary>Tells whether Lara takes the items inside an object by searching it: a sarcophagus, a cupboard or a suitcase.</summary>
    /// <param name="slotName">The name of the slot of the object (<see cref="PlayRoles.SlotName"/>).</param>
    /// <returns><see langword="true"/> for such an object.</returns>
    public static bool IsContainer(string slotName)
        => slotName.StartsWith("SARCOPHAGUS", StringComparison.Ordinal) || slotName.StartsWith("SEARCH_OBJECT", StringComparison.Ordinal);

    private static PlaceableCategory CategoryOf(LevelSettings settings, MoveableInstance moveable)
        => PlaceableCategories.OfMoveable(settings.GameVersion, moveable.WadObjectId.TypeId);

    private static FindingText Wanted(TriggerType type) => type switch
    {
        TriggerType.Switch => s_switch,
        TriggerType.Key => s_hole,
        _ => s_item
    };
}
