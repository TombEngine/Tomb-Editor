#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.NG;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>The keys and puzzle items that Lara may get though she does not get to where they lie, because something brings or gives them to her.</summary>
/// <remarks>
/// An enemy carries the items that lie where it stands, and drops them where it dies (<c>GetCarriedItems</c> of <c>game/setup.cpp</c> in the old engines and of <c>Specific/level.cpp</c> in TombEngine,
/// <c>game/items/carrier.c</c> in TRX). A script or an event set that names an item or its slot can give, move or show it, and so can an action or a flip effect of TRNG.
/// </remarks>
internal static class BroughtItems
{
    // The flip effects of TRNG (NgCatalog.xml) that put the item of their timer into the inventory.
    private static readonly int[] s_givingEffects = [48, 50];

    // How far from an enemy TombEngine takes an item as carried. The other engines want the same position, but for the height in TR4 and TR5.
    private static readonly Vector3 s_reach = new(2 * Level.FullClickHeight, Level.FullClickHeight, 2 * Level.FullClickHeight);

    /// <summary>Finds the items of a level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="names">What the scripts of the level name.</param>
    /// <param name="isMovedBy">Tells whether a trigger moves its object.</param>
    /// <returns>The items, each with what brings it, in words.</returns>
    public static IReadOnlyDictionary<MoveableInstance, FindingText> Of(Level level, ScriptedNames names, Func<TriggerInstance, bool> isMovedBy)
    {
        TRVersion.Game game = level.Settings.GameVersion;
        (Room Room, TriggerInstance Trigger)[] triggers = [.. level.ExistingRooms.SelectMany(static room => room.Triggers, static (room, trigger) => (room, trigger))];
        var brought = new Dictionary<MoveableInstance, FindingText>(ReferenceEqualityComparer.Instance);

        foreach (MoveableInstance item in level.ExistingRooms.SelectMany(static room => room.Objects.OfType<MoveableInstance>()))
        {
            if (PlayRoles.Of(game, item.WadObjectId.TypeId) is not (PlayRole.KeyItem or PlayRole.PuzzleItem))
                continue;

            FindingText? by = names.PlaceOf(item, game) ?? CarrierOf(item, level.Settings);

            if (by is null && level.Settings.Engine.Triggers.HasExtraValue)
                by = triggers.Select(at => MoverOf(item, at.Trigger, at.Room, game, isMovedBy)).FirstOrDefault(static name => name is not null);

            if (by is not null)
                brought[item] = by;
        }

        return brought;
    }

    /// <summary>Finds the enemy that carries an item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The enemy in words, or <see langword="null"/> when none stands where the item lies.</returns>
    public static FindingText? CarrierOf(MoveableInstance item, LevelSettings settings)
    {
        EnemyRules enemies = settings.Engine.Enemies;

        MoveableInstance? enemy = item.Room?.Objects.OfType<MoveableInstance>().FirstOrDefault(other => (enemies.Movements.ContainsKey(other.WadObjectId.TypeId) || enemies.EnemiesNotKnown.Contains(other.WadObjectId.TypeId))
            && Vector3.LessThanAll(Vector3.Abs(other.Position - item.Position), s_reach) && !MissingObjects.IsMissing(other, settings));

        return enemy is null ? null : PlayabilityText.InRoom(enemy, settings.GameVersion);
    }

    private static FindingText? MoverOf(MoveableInstance item, TriggerInstance trigger, Room room, TRVersion.Game game, Func<TriggerInstance, bool> isMovedBy)
    {
        if (trigger.Target == item && isMovedBy(trigger) && trigger.Timer is TriggerParameterUshort action)
            return PlayabilityText.ActionIn(room, action.Key);

        if (trigger is not { TargetType: TriggerTargetType.FlipEffect, Target: TriggerParameterUshort effect, Timer: TriggerParameterUshort number } || !s_givingEffects.Contains(effect.Key))
            return null;

        if (!NgCatalog.Instance.FlipEffectTrigger.MainList.TryGetValue(effect.Key, out NgTriggerSubtype? subtype) || subtype.Timer.FixedEnumeration?.TryGetValue(number.Key, out TriggerParameterUshort? given) != true)
            return null;

        // The catalog lists the items of the timer by the names of their slots, each with the number of the slot behind.
        string? slotName = given?.Name?.Split((char[]?)null, 2)[0];

        return slotName is not null && QuestItem.Parse(slotName) == QuestItem.Of(game, item.WadObjectId.TypeId) ? PlayabilityText.FlipEffectIn(room, effect.Key) : null;
    }
}
