#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>How far a thing that the check cannot judge can take Lara from the room that it is in.</summary>
internal enum DoubtReach
{
    /// <summary>To every place of its room.</summary>
    Room,

    /// <summary>To every place of its room and of the rooms that portals join to it.</summary>
    RoomsAround,

    /// <summary>To every place of the level.</summary>
    Level
}

/// <summary>A thing in the level that can take Lara where the check does not see a way.</summary>
/// <param name="Name">The thing, in words.</param>
/// <param name="Room">The room that she has to be in for it, or <see langword="null"/> when it works from anywhere.</param>
/// <param name="Reach">How far it can take her.</param>
internal sealed record LevelDoubt(FindingText Name, Room? Room, DoubtReach Reach);

/// <summary>
/// What the check cannot judge in a level: objects that move or carry Lara, blocks that she pushes, imported geometry, teleports, and scripts and TRNG triggers that move her, turn flip maps, open doors or show items.
/// A second run of the check takes all of it as working (<see cref="PlayabilityAnalysis"/>), and what only that run gets to is not told as a problem.
/// </summary>
/// <remarks>The triggers that are set off while Lara stands elsewhere are not here: the check knows where they are and follows them (<see cref="PlayabilityReport.FarTriggers"/>).</remarks>
internal sealed class LevelDoubts
{
    // The flip effects of TRNG (NgCatalog.xml) that move Lara to a start position, and those that run or let run a GlobalTrigger, a TriggerGroup, an Organizer, a Switch or an ItemGroup of the script,
    // which can do anything.
    private static readonly int[] s_anywhereEffects = [79, 109, 118, 127, 145, 146, 289, 290, 345, 371, 372, 373, 374, 376, 377, 378];

    // Those that attract Lara, lift her or pull her into a whirl, those that move objects, and those that change the floor or the ceiling of the collision.
    private static readonly int[] s_carryingEffects = [134, 135, 136, 158, 349, 350, 137, 138, 139, 140, 141, 142, 143, 144, 167, .. Enumerable.Range(310, 20)];

    // The actions of TRNG that move an object: an elevator to a floor (27, 28), an animating along an axis (29-36, 63-68) or in a circle (80, 85), any object to a place (40, 56, 57) or toward a side (69-76).
    private static readonly int[] s_movingActions = [.. Enumerable.Range(27, 10), 40, 56, 57, .. Enumerable.Range(63, 14), 80, 85];

    // Those of them that move it to any place, so Lara too when she is the object.
    private static readonly int[] s_placingActions = [40, 56, 57];

    // The one that ends the level, in every engine.
    private const int FinishEffect = 4;

    // Those that change the type of a room, so that it can be flooded or drained.
    private static readonly int[] s_roomTypeEffects = [115, 116];

    // Moving floors, what throws or carries her along, and blocks that she pushes to climb on them.
    private static readonly string[] s_movers =
    [
        "ONEBLOCK_PLATFORM", "TWOBLOCK_PLATFORM", "RAISING_BLOCK", "EXPANDING_PLATFORM", "SQUISHY_BLOCK", "ZIPLINE_HANDLE", "PARALLEL_BARS", "PUSHABLE_OBJECT", "SPRINGBOARD"
    ];

    private static readonly string[] s_carriers =
    [
        "LIFT", "SNOWMOBILE", "SNOWMOBILE_GUN", "SNOWMOBILE_DRIVER", "QUAD", "SPEEDBOAT", "KAYAK", "UPV", "MINECART", "MINE_CART", "JEEP", "MOTORBIKE", "RUBBER_BOAT", "MECH_WARRIOR", "UW_PROPULSOR"
    ];

    private static readonly string[] s_teleporters = ["TELEPORTER", "LIFT_TELEPORTER"];

    // The objects of TombEngine that turn a flip map on their own; a flame emitter does with a negative OCB.
    private static readonly string[] s_flippers = ["BURNING_FLOOR", "WRAITH1", "WRAITH2", "WRAITH3", "WRAITH4", "HIGH_OBJECT", "HIGH_OBJECT1", "HIGH_OBJECT2"];

    private readonly ILookup<Room, DoubtReach> _reaches;
    private readonly IReadOnlyDictionary<MoveableInstance, FindingText> _broughtItems;

    private LevelDoubts(IReadOnlyList<LevelDoubt> all, ScriptedNames names, IReadOnlyDictionary<MoveableInstance, FindingText> broughtItems, bool turnsFlipMaps)
    {
        All = all;
        Names = names;
        _broughtItems = broughtItems;
        TurnsFlipMaps = turnsFlipMaps;
        _reaches = all.Where(static doubt => doubt.Room is not null).ToLookup(static doubt => doubt.Room!, static doubt => doubt.Reach);
    }

    /// <summary>Gets the things that the check cannot judge.</summary>
    public IReadOnlyList<LevelDoubt> All { get; }

    /// <summary>Gets what the scripts of the level name.</summary>
    public ScriptedNames Names { get; }

    /// <summary>Gets whether something other than a plain flip map trigger can turn flip maps.</summary>
    public bool TurnsFlipMaps { get; }

    /// <summary>Gets whether something other than a trigger with the target type for it can end the level.</summary>
    public bool EndsLevel { get; private init; }

    /// <summary>Finds what may bring a key or a puzzle item to Lara, wherever it lies (<see cref="BroughtItems"/>).</summary>
    /// <param name="item">The item.</param>
    /// <returns>What brings it, in words, or <see langword="null"/> when nothing does.</returns>
    public FindingText? WhatBrings(MoveableInstance item)
        => _broughtItems.GetValueOrDefault(item);

    /// <summary>Gets the things that take part once Lara was in some rooms, in words.</summary>
    /// <param name="entered">Tells whether she was in a room, in either of its versions.</param>
    /// <returns>The things.</returns>
    public IEnumerable<FindingText> NamesFor(Func<Room, bool> entered)
        => All.Where(doubt => doubt.Room is not { } room || entered(room)).Select(static doubt => doubt.Name);

    /// <summary>Gets whether something can move Lara anywhere at any time.</summary>
    public bool ReachEverything
        => All.Any(static doubt => doubt is { Room: null, Reach: DoubtReach.Level });

    /// <summary>Gets how far the things in a room can take Lara once she is in it.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The farthest of them, or <see langword="null"/> when there is none.</returns>
    public DoubtReach? ReachFrom(Room room)
    {
        DoubtReach[] reaches = [.. _reaches[LevelSpace.BaseOf(room)]];

        return reaches.Length == 0 ? null : reaches.Max();
    }

    /// <summary>Reads what the check cannot judge in a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>What it cannot judge.</returns>
    public static LevelDoubts Of(Level level)
    {
        TRVersion.Game game = level.Settings.GameVersion;
        TriggerRules triggers = level.Settings.Engine.Triggers;
        var names = new ScriptedNames(level.Settings);
        var doubts = new List<LevelDoubt>();
        bool hasFlipMaps = new FlipGroups(level).Changing.Count > 0;
        bool turnsFlipMaps = false;

        // One script can name many objects and is told once.
        var scripts = new HashSet<FindingText>();

        if (names.PlaceMovingLara(LaraStart.Of(level)?.LuaName) is { } mover)
            doubts.Add(new LevelDoubt(mover, null, DoubtReach.Level));

        if (hasFlipMaps && names.PlaceTurningFlipMaps is { } flipper)
        {
            turnsFlipMaps = true;
            doubts.Add(new LevelDoubt(flipper, null, DoubtReach.Room));
        }

        if (names.PlaceFloodingRooms is { } flooder)
            doubts.Add(new LevelDoubt(flooder, null, DoubtReach.Level));

        FindingText? ending = WhatEnds(level, names);

        if (ending is not null)
            doubts.Add(new LevelDoubt(ending, null, DoubtReach.Room));

        IReadOnlyDictionary<MoveableInstance, FindingText> broughtItems = BroughtItems.Of(level, names, trigger => MovedBy(trigger, level.Settings) is not null);

        foreach (Room room in level.ExistingRooms)
        {
            Room home = LevelSpace.BaseOf(room);

            foreach (MoveableInstance moveable in room.Objects.OfType<MoveableInstance>())
            {
                if (MissingObjects.IsMissing(moveable, level.Settings))
                    continue;

                uint slot = moveable.WadObjectId.TypeId;
                string slotName = PlayRoles.SlotName(game, slot).ToUpperInvariant();
                FindingText Named() => PlayabilityText.InRoom(moveable, game);

                if (s_teleporters.Contains(slotName))
                    doubts.Add(new LevelDoubt(Named(), home, DoubtReach.Level));
                else if (s_carriers.Contains(slotName) || triggers.CarryingSlots.Contains(slot) || s_movers.Any(mover => slotName.StartsWith(mover, StringComparison.Ordinal)))
                    doubts.Add(new LevelDoubt(Named(), home, DoubtReach.RoomsAround));

                if (hasFlipMaps && (s_flippers.Contains(slotName) || triggers.FlippingSlots.Contains(slot) || slotName.StartsWith("FLAME_EMITTER", StringComparison.Ordinal) && moveable.Ocb < 0))
                {
                    turnsFlipMaps = true;
                    doubts.Add(new LevelDoubt(Named(), null, DoubtReach.Room));
                }

                if (names.PlaceOf(moveable, game) is not { } script)
                    continue;

                if (PlayRoles.Of(game, slot) == PlayRole.Door)
                    scripts.Add(script);
                else if (DeckObjects.KindOf(slotName) is not null)
                    doubts.Add(new LevelDoubt(script, home, DoubtReach.RoomsAround));
            }

            if (room.Objects.OfType<ImportedGeometryInstance>().Any())
                doubts.Add(new LevelDoubt(PlayabilityText.ImportedGeometryIn(room), home, DoubtReach.Room));

            foreach (TriggerInstance trigger in room.Triggers.Where(static trigger => trigger.TargetType == TriggerTargetType.FlipEffect))
            {
                if (trigger.Target is not TriggerParameterUshort effect)
                    continue;

                FindingText name = PlayabilityText.FlipEffectIn(room, effect.Key);

                if (hasFlipMaps && triggers.FlippingEffects.Contains(effect.Key))
                {
                    turnsFlipMaps = true;
                    doubts.Add(new LevelDoubt(name, null, DoubtReach.Room));
                }

                if (triggers.HasExtraValue && ReachOf(trigger, effect.Key, home, IsHeavy(trigger, room, level.Settings)) is { } reach)
                    doubts.Add(new LevelDoubt(name, reach.Room, reach.Reach));
            }

            if (triggers.HasExtraValue)
                doubts.AddRange(room.Triggers.SelectMany(trigger => MovesOf(trigger, room, level.Settings)));
        }

        doubts.AddRange(scripts.Where(script => doubts.All(doubt => doubt.Name != script)).ToArray().Select(static script => new LevelDoubt(script, null, DoubtReach.Room)));

        return new LevelDoubts(doubts, names, broughtItems, turnsFlipMaps) { EndsLevel = ending is not null };
    }

    // What ends the level beside the triggers for it, when it has such triggers. Without them the check says nothing of the end.
    private static FindingText? WhatEnds(Level level, ScriptedNames names)
    {
        (Room Room, TriggerInstance Trigger)[] triggers = [.. level.ExistingRooms.SelectMany(static room => room.Triggers, static (room, trigger) => (room, trigger))];

        if (triggers.All(static at => at.Trigger.TargetType != TriggerTargetType.FinishLevel))
            return null;

        Room? room = triggers.FirstOrDefault(static at => at.Trigger is { TargetType: TriggerTargetType.FlipEffect, Target: TriggerParameterUshort { Key: FinishEffect } }).Room;

        return names.PlaceEndingLevel ?? (room is null ? null : PlayabilityText.FlipEffectIn(room, FinishEffect));
    }

    // Whether an object sets a trigger off on one of its sectors, so that Lara does not have to be in the room.
    private static bool IsHeavy(TriggerInstance trigger, Room room, LevelSettings settings)
        => room.Sectors.Cast<Sector>().Any(sector => sector.Triggers.Contains(trigger) && TriggerInstance.IsHeavy((SectorTriggerChain.Of(settings, sector).Setup ?? trigger).TriggerType));

    // The object that an action of TRNG moves.
    private static MoveableInstance? MovedBy(TriggerInstance trigger, LevelSettings settings)
    {
        return trigger is { TargetType: TriggerTargetType.ActionNg, TriggerType: not TriggerType.ConditionNg, Timer: TriggerParameterUshort action, Target: MoveableInstance { Room: not null } moved }
            && s_movingActions.Contains(action.Key) && !MissingObjects.IsMissing(moved, settings) ? moved : null;
    }

    // An object that an action of TRNG moves: it can come to the room of the trigger, or take Lara along from its own.
    private static IEnumerable<LevelDoubt> MovesOf(TriggerInstance trigger, Room room, LevelSettings settings)
    {
        if (MovedBy(trigger, settings) is not { Room: { } home } moved || trigger.Timer is not TriggerParameterUshort action)
            return [];

        FindingText name = PlayabilityText.ActionIn(room, action.Key);

        if (moved.WadObjectId == WadMoveableId.Lara && (s_placingActions.Contains(action.Key) || IsHeavy(trigger, room, settings)))
            return [new LevelDoubt(name, IsHeavy(trigger, room, settings) ? null : LevelSpace.BaseOf(room), DoubtReach.Level)];

        return new[] { room, home }.Select(LevelSpace.BaseOf).Distinct().Select(from => new LevelDoubt(name, from, DoubtReach.RoomsAround));
    }

    // How far a flip effect of TRNG can take Lara, and from which room; from any room when an object starts it.
    private static (Room? Room, DoubtReach Reach)? ReachOf(TriggerInstance trigger, int effect, Room home, bool isHeavy)
    {
        if (s_anywhereEffects.Contains(effect) || isHeavy && s_carryingEffects.Contains(effect))
            return (isHeavy ? null : home, DoubtReach.Level);

        if (s_carryingEffects.Contains(effect))
            return (home, DoubtReach.RoomsAround);

        // The room that it changes is in the timer.
        return s_roomTypeEffects.Contains(effect) ? (trigger.Timer is Room changed ? LevelSpace.BaseOf(changed) : home, DoubtReach.RoomsAround) : null;
    }
}
