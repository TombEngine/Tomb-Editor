#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>What is wrong and how to fix it, in plain words.</summary>
/// <param name="Message">What is wrong.</param>
/// <param name="Suggestion">How to fix it, or <see langword="null"/> when there is nothing to suggest.</param>
public sealed record PlayText(FindingText Message, FindingText? Suggestion);

/// <summary>
/// The sentences that tell what keeps a level from being played through (<see cref="PlayabilityReport"/>).
/// </summary>
public static class PlayabilityText
{
    private const int MaxNamed = 5;
    private const int MaxNamedTriggers = 3;

    private static readonly FindingFormat s_limits = new("Playability.Limits",
        "The check follows walking, crawling, climbing, ladders, drops, swimming and running jumps by the reachability limits of the level; she also swings along monkey swings, jumps from ropes and poles, and walks over tight ropes, bridges and trapdoors, and flip maps turn as their triggers say. Pushable blocks, vehicles, moving platforms, teleports and scripts that move her are not followed.");

    private static readonly FindingFormat s_noStart = new("Playability.NoStart", "Nothing is reached: the level has no Lara, or she stands in a wall.");
    private static readonly FindingFormat s_placeLara = new("Playability.PlaceLara", "Place Lara (moveable 0) on an open sector where the level starts.");
    private static readonly FindingFormat s_stopped = new("Playability.Stopped",
        "Not judged: the check stopped at its limit of places before it followed the whole level, so it cannot tell whether Lara gets here.");
    private static readonly FindingFormat s_stoppedAfter = new("Playability.StoppedAfter",
        "The check stopped after {0} places, so it did not follow the whole level and did not judge what Lara reaches beyond them.");
    private static readonly FindingFormat s_placesLookedAt = new("Playability.PlacesLookedAt", "{0:N0} places looked at");
    private static readonly FindingFormat s_leftOut = new("Playability.LeftOut",
        "1 problem is not told, because Lara may get there on a way that this check cannot judge: {0}.");
    private static readonly FindingFormat s_severalLeftOut = new("Playability.SeveralLeftOut",
        "{0} problems are not told, because Lara may get there on a way that this check cannot judge: {1}.") { Kind = "Playability.LeftOut" };
    private static readonly FindingFormat s_tryIt = new("Playability.TryIt", "Try these ways in the game.");
    private static readonly FindingFormat s_importedGeometry = new("Playability.ImportedGeometry", "imported geometry in the room '{0}'");
    private static readonly FindingFormat s_flipEffect = new("Playability.FlipEffect", "the flip effect {0} in the room '{1}'");
    private static readonly FindingFormat s_action = new("Playability.Action", "the action {0} in the room '{1}'");
    private static readonly FindingFormat s_hurtingFall = new("Playability.HurtingFall", "a fall that hurts her in the room '{0}'");
    private static readonly FindingFormat s_holeWithOtherItem = new("Playability.HoleWithOtherItem", "the hole {0} with an item from elsewhere");
    private static readonly FindingFormat s_manyFlipMaps = new("Playability.ManyFlipMaps", "more flip maps than it looks at together");
    private static readonly FindingFormat s_manyPlaces = new("Playability.ManyPlaces", "more places than it looks at");
    private static readonly FindingFormat s_farTrigger = new("Playability.FarTrigger", "{0} in the room '{1}' that she does not have to stand on");
    private static readonly FindingFormat s_noFinish = new("Playability.NoFinish", "No trigger finishes the level.");
    private static readonly FindingFormat s_noFinishOrScript = new("Playability.NoFinishOrScript", "No trigger finishes the level. That is fine when a level script or an event ends it.") { Kind = "Playability.NoFinish" };
    private static readonly FindingFormat s_addFinish = new("Playability.AddFinish",
        "When the level is meant to be played to its end, add a trigger with the target type finishLevel where it ends.");

    private static readonly FindingFormat s_finishDoubt = new("Playability.FinishDoubt",
        "Lara gets to a trigger that finishes the level in this check, but {0}. So this is no proof that the level can be finished.");
    private static readonly FindingFormat s_doubtDoors = new("Playability.DoubtDoors", "the check took {0} as open, because a script or a TRNG trigger may open it");
    private static readonly FindingFormat s_doubtItem = new("Playability.DoubtItem", "she does not get 1 key or puzzle item ({0})");
    private static readonly FindingFormat s_doubtItems = new("Playability.DoubtItems", "she does not get {0} key or puzzle items ({1})");
    private static readonly FindingFormat s_doubtHole = new("Playability.DoubtHole", "she does not use 1 hole ({0})");
    private static readonly FindingFormat s_doubtHoles = new("Playability.DoubtHoles", "she does not use {0} holes ({1})");
    private static readonly FindingFormat s_findOut = new("Playability.FindOut", "Find out whether the way to the end needs what is missing.");

    private static readonly FindingFormat s_missing = new("Playability.Missing", "{0} is in no loaded wad, so the game does not have it.");
    private static readonly FindingFormat s_loadWad = new("Playability.LoadWad", "Load a wad that has the object, replace the object with one that the wads have, or delete it.");

    private static readonly FindingFormat s_doorDeviceMissing = new("Playability.DoorDeviceMissing",
        "The door {0} stays shut: no loaded wad has the switch, hole or pickup that sets off its trigger, {1}.");
    private static readonly FindingFormat s_loadDevice = new("Playability.LoadDevice",
        "Load a wad that has the object that the trigger waits for, or replace that object with one that the wads have.");
    private static readonly FindingFormat s_doorOnlyNamed = new("Playability.DoorOnlyNamed",
        "The door {0} stays shut: no trigger opens it. It is named by {1}, but a condition only tests it, an anti trigger only shuts it, a dummy does nothing, and a trigger that aims at it only turns the camera to it.") { Kind = "Playability.DoorNoTrigger" };
    private static readonly FindingFormat s_openDoor = new("Playability.OpenDoor",
        "Add a trigger that opens the door (a switch, a key trigger or a plain trigger), or remove the door if Lara is never meant to pass it.");
    private static readonly FindingFormat s_doorNoTrigger = new("Playability.DoorNoTrigger", "The door {0} stays shut: no trigger names it.");
    private static readonly FindingFormat s_doorNoTriggerOrScript = new("Playability.DoorNoTriggerOrScript",
        "The door {0} stays shut: no trigger names it (a volume or a level script may still open it).") { Kind = "Playability.DoorNoTrigger" };
    private static readonly FindingFormat s_nameDoor = new("Playability.NameDoor",
        "Add a trigger that names the door (a switch, a key trigger or a plain trigger), or remove the door if Lara is never meant to pass it.");
    private static readonly FindingFormat s_doorTriggerNotReached = new("Playability.DoorTriggerNotReached",
        "The door {0} stays shut: Lara gets to no sector of the triggers that open it, {1}.");
    private static readonly FindingFormat s_moveDoorTrigger = new("Playability.MoveDoorTrigger",
        "Move a trigger, its switch or its hole where Lara gets to before the door, or open a way to it. {0}");
    private static readonly FindingFormat s_doorItemMissing = new("Playability.DoorItemMissing",
        "The door {0} stays shut unless Lara gets {1} in another way: its key trigger waits for it, and the level does not have it.");
    private static readonly FindingFormat s_placeItem = new("Playability.PlaceItem",
        "Place a {0} where Lara gets it before she reaches the hole. It may stay so when she gets one in another way: from another level, from the script of the game, from an enemy that drops it, or from what makes it (like the gold bars of the Midas hand).");
    private static readonly FindingFormat s_doorItemNotReached = new("Playability.DoorItemNotReached",
        "The door {0} stays shut: its key trigger waits for {1}, and Lara gets none before it (it lies where she cannot get, or behind the door it opens).");
    private static readonly FindingFormat s_moveDoorItem = new("Playability.MoveDoorItem", "Move a {0} where Lara gets it before the hole. {1}");
    private static readonly FindingFormat s_doorCodeBits = new("Playability.DoorCodeBits",
        "The door {0} stays shut: the triggers that Lara sets off do not set all five code bits of the door, {1}.");
    private static readonly FindingFormat s_setCodeBits = new("Playability.SetCodeBits",
        "Set all five code bits on the triggers that Lara reaches, or make the triggers with the missing bits reachable. All triggers of a sector use the code bits of the one that sets it up: the switch, key or pickup trigger, otherwise the oldest.");

    private static readonly FindingFormat s_doorScripted = new("Playability.DoorScripted",
        "The door {0} may be opened by a script (named in {1}); no trigger opens it. The check takes it as open.");
    private static readonly FindingFormat s_doorsScripted = new("Playability.DoorsScripted",
        "{0} doors that no trigger opens may be opened by a script (named in {1}), so the check takes them as open: {2}.") { Kind = "Playability.DoorScripted" };
    private static readonly FindingFormat s_doorAssumed = new("Playability.DoorAssumed",
        "The door {0} may be opened by a TRNG trigger, {1}. The check does not know what the trigger does with a door, so it takes the door as open once Lara sets the trigger off.");
    private static readonly FindingFormat s_doorsAssumed = new("Playability.DoorsAssumed",
        "{0} doors may be opened by TRNG triggers that name them: {1}. The check does not know what the trigger does with a door, so it takes the door as open once Lara sets the trigger off.") { Kind = "Playability.DoorAssumed" };

    private static readonly FindingFormat s_holeNoTrigger = new("Playability.HoleNoTrigger", "The hole {0} has no key trigger, so using it does nothing.");
    private static readonly FindingFormat s_holeNoTriggerOrScript = new("Playability.HoleNoTriggerOrScript",
        "The hole {0} has no key trigger, so using it does nothing unless a volume or a level script reacts to it.") { Kind = "Playability.HoleNoTrigger" };
    private static readonly FindingFormat s_addKeyTrigger = new("Playability.AddKeyTrigger",
        "Add a key trigger that names the hole on the sector where Lara uses it, with the triggers it should fire (the door it opens) on the same sector.");
    private static readonly FindingFormat s_holeItemMissing = new("Playability.HoleItemMissing", "The hole {0} takes {1}, which the level does not have.");
    private static readonly FindingFormat s_holeTriggerNotReached = new("Playability.HoleTriggerNotReached",
        "The hole {0} cannot be used: Lara gets to no sector of its key trigger, {1}.");
    private static readonly FindingFormat s_moveHole = new("Playability.MoveHole", "Open a way for Lara to the hole, or move the hole and its trigger where she gets to. {0}");
    private static readonly FindingFormat s_holeItemNotReached = new("Playability.HoleItemNotReached", "The hole {0} cannot be used: Lara gets no {1} before it; {2}.");
    private static readonly FindingFormat s_moveHoleItem = new("Playability.MoveHoleItem",
        "Move a {0} where Lara gets it before the hole, or open a way to one; an item behind the door that the hole opens is never reached. {1}");
    private static readonly FindingFormat s_holeNotJudged = new("Playability.HoleNotJudged",
        "The hole {0} is not judged: the catalogs pair it with no key or puzzle item, so the check takes it as usable once Lara gets to its key trigger.");
    private static readonly FindingFormat s_checkByHand = new("Playability.CheckByHand", "Make sure by hand that Lara gets the item it takes before she reaches it.");
    private static readonly FindingFormat s_itsItem = new("Playability.ItsItem", "its item");

    private static readonly FindingFormat s_tooFewItems = new("Playability.TooFewItems",
        "{0} holes with key triggers take {1}, but the level has {2}; each use spends one, so a hole stays unused unless Lara gets more in another way.");
    private static readonly FindingFormat s_placeMore = new("Playability.PlaceMore",
        "Place {0} more {1} where Lara gets them, or give a hole another item number. It may stay so when she gets more in another way: from another level, from the script of the game, from an enemy that drops them, or from what makes them (like the gold bars of the Midas hand).");

    private static readonly FindingFormat s_itemInWall = new("Playability.ItemInWall", "The item {0} lies in a wall, where Lara cannot pick it up.");
    private static readonly FindingFormat s_moveOutOfWall = new("Playability.MoveOutOfWall", "Move it onto an open sector.");
    private static readonly FindingFormat s_itemHidden = new("Playability.ItemHidden",
        "Lara does not get the item {0}: it starts invisible and no trigger that she sets off shows it, or she cannot get to it.");
    private static readonly FindingFormat s_showItem = new("Playability.ShowItem", "Add a trigger that names it where Lara gets to, or make it visible.");
    private static readonly FindingFormat s_itemNotReached = new("Playability.ItemNotReached", "Lara cannot get to the item {0} from her start with the doors that she can open.");
    private static readonly FindingFormat s_pickupNotReached = new("Playability.PickupNotReached", "Lara cannot get to the pickup {0} from her start.");
    private static readonly FindingFormat s_pickupsNotReached = new("Playability.PickupsNotReached", "Lara cannot get to {0} pickups of the room from her start: {1}.") { Kind = "Playability.PickupNotReached" };
    private static readonly FindingFormat s_openWayToPickup = new("Playability.OpenWayToPickup", "Open a way there, move it where she gets to, or leave it if it is only there to be seen. {0}");
    private static readonly FindingFormat s_openWay = new("Playability.OpenWay", "Open a way to it, or move it where she gets to. {0}");

    private static readonly FindingFormat s_secretNotReached = new("Playability.SecretNotReached", "Lara cannot find secret {0}: she sets off no sector of its trigger.");
    private static readonly FindingFormat s_moveTrigger = new("Playability.MoveTrigger", "Move the trigger where she gets to, or open a way to it. {0}");
    private static readonly FindingFormat s_finishNotReached = new("Playability.FinishNotReached",
        "Lara sets off no trigger that finishes the level, so the level cannot be finished.");
    private static readonly FindingFormat s_moveFinish = new("Playability.MoveFinish", "Move a finish trigger where she gets to, or open a way to it. {0}");

    private static readonly FindingFormat s_roomNotJoined = new("Playability.RoomNotJoined",
        "Lara cannot get into the room '{0}': no chain of portals that can be passed joins it to her room.");
    private static readonly FindingFormat s_connectRoom = new("Playability.ConnectRoom", "Connect the room with a portal, or leave it if it is not meant to be reached.");
    private static readonly FindingFormat s_roomNotReached = new("Playability.RoomNotReached",
        "Lara cannot get into the room '{0}' from her start, though portals join it to her room: none of its {1} sectors is reachable.");
    private static readonly FindingFormat s_openRoom = new("Playability.OpenRoom",
        "Lower a step, a ledge or a gap on the way, open a door, or leave it if the room is not meant to be entered. {0}");

    private static readonly FindingFormat s_inRoom = new("Playability.InRoom", "{0} in the room '{1}'");
    private static readonly FindingFormat s_place = new("Playability.Place", "the room '{0}' at sector ({1}, {2})");
    private static readonly FindingFormat s_wall = new("Playability.Wall", "a wall");
    private static readonly FindingFormat s_noItems = new("Playability.NoItems", "the level has none");
    private static readonly FindingFormat s_itemCannotBeReached = new("Playability.ItemCannotBeReached", "the one in {0} cannot be reached");
    private static readonly FindingFormat s_itemsCannotBeReached = new("Playability.ItemsCannotBeReached", "the one in {0} and {1} more cannot be reached");

    private static readonly FindingFormat s_triggerAt = new("Playability.TriggerAt", "{0} in the room '{1}' at sector ({2}, {3})");
    private static readonly FindingFormat s_triggerAtSectors = new("Playability.TriggerAtSectors", "{0} in the room '{1}' at sectors ({2}, {3})-({4}, {5})");
    private static readonly FindingFormat s_triggerOf = new("Playability.TriggerOf", "{0} of {1}");
    private static readonly FindingFormat s_triggerWithTarget = new("Playability.TriggerWithTarget", "{0} with the target type {1}");
    private static readonly FindingFormat s_plainTrigger = new("Playability.PlainTrigger", "a plain trigger");
    private static readonly FindingFormat s_heavySwitchTrigger = new("Playability.HeavySwitchTrigger", "a heavy switch trigger");
    private static readonly FindingFormat s_heavyAntiTrigger = new("Playability.HeavyAntiTrigger", "a heavy anti trigger");
    private static readonly FindingFormat s_antiTrigger = new("Playability.AntiTrigger", "an anti trigger");
    private static readonly FindingFormat s_antipadTrigger = new("Playability.AntipadTrigger", "an antipad trigger");
    private static readonly FindingFormat s_conditionTrigger = new("Playability.ConditionTrigger", "a condition trigger");
    private static readonly FindingFormat s_tightropeTrigger = new("Playability.TightropeTrigger", "a tightrope trigger");
    private static readonly FindingFormat s_otherTrigger = new("Playability.OtherTrigger", "a {0} trigger");

    /// <summary>Gets the text for everything that Lara does not reach because the level has no start: no Lara, or Lara in a wall.</summary>
    public static PlayText NoStart { get; } = new(s_noStart, s_placeLara);

    /// <summary>Gets the text for what the check does not judge because it stopped at its limit of places before it followed the whole level.</summary>
    public static PlayText Stopped { get; } = new(s_stopped, null);

    /// <summary>Tells that the check stopped at its limit of places, once for the level.</summary>
    /// <param name="places">The number of places that it followed.</param>
    /// <returns>The text.</returns>
    public static PlayText StoppedAfter(int places)
        => new(s_stoppedAfter.With(places), null);

    /// <summary>Tells how far the check is.</summary>
    /// <param name="places">The number of places that it followed so far.</param>
    /// <returns>The words.</returns>
    internal static FindingText PlacesLookedAt(int places)
        => s_placesLookedAt.With(places);

    /// <summary>Gets the words for flip maps that can be on in more sets than the check looks at.</summary>
    internal static FindingText ManyFlipMaps => s_manyFlipMaps;

    /// <summary>Gets the words for a level with more places than a run looks at.</summary>
    internal static FindingText ManyPlaces => s_manyPlaces;

    /// <summary>Tells once for the level that problems are left out, because the check cannot judge every way to them.</summary>
    /// <param name="count">The number of problems.</param>
    /// <param name="ways">What the check cannot judge.</param>
    /// <returns>The text.</returns>
    public static PlayText LeftOut(int count, IEnumerable<FindingText> ways)
    {
        FindingText listed = FindingText.List(ways.DistinctBy(static way => way.ToString()), MaxNamed);

        return new(count == 1 ? s_leftOut.With(listed) : s_severalLeftOut.With(count, listed), s_tryIt);
    }

    /// <summary>Names an object and its room.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The words.</returns>
    internal static FindingText InRoom(MoveableInstance moveable, TRVersion.Game game)
        => s_inRoom.With(NameOf(moveable, game), moveable.Room?.Name ?? string.Empty);

    /// <summary>Names the imported geometry of a room.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The words.</returns>
    internal static FindingText ImportedGeometryIn(Room room)
        => s_importedGeometry.With(room.Name);

    /// <summary>Names a fall that hurts Lara.</summary>
    /// <param name="room">The room that she falls from.</param>
    /// <returns>The words.</returns>
    internal static FindingText HurtingFallIn(Room room)
        => s_hurtingFall.With(room.Name);

    /// <summary>Names the triggers of a room that can be set off while Lara stands elsewhere.</summary>
    /// <param name="triggers">The type of the triggers, and the room.</param>
    /// <returns>The words.</returns>
    internal static FindingText FarTriggerIn((TriggerType Type, Room Room) triggers)
        => s_farTrigger.With(TypeName(triggers.Type), triggers.Room.Name);

    /// <summary>Names a hole that Lara can use only with an item that the level does not have.</summary>
    /// <param name="hole">The hole.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The words.</returns>
    internal static FindingText HoleWithOtherItem(MoveableInstance hole, TRVersion.Game game)
        => s_holeWithOtherItem.With(InRoom(hole, game));

    /// <summary>Names a flip effect that a trigger of a room starts.</summary>
    /// <param name="room">The room.</param>
    /// <param name="effect">The number of the flip effect.</param>
    /// <returns>The words.</returns>
    internal static FindingText FlipEffectIn(Room room, int effect)
        => s_flipEffect.With(effect, room.Name);

    /// <summary>Names an action of TRNG that a trigger of a room starts.</summary>
    /// <param name="room">The room.</param>
    /// <param name="action">The number of the action.</param>
    /// <returns>The words.</returns>
    internal static FindingText ActionIn(Room room, int action)
        => s_action.With(action, room.Name);

    /// <summary>Tells that no trigger finishes the level, which is no fault while the level is being built.</summary>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText NoFinish(TRVersion.Game game)
        => new(HasVolumes(game) ? s_noFinishOrScript : s_noFinish, s_addFinish);

    /// <summary>Tells why a level that Lara finishes in the check may still not be finished in the game: the check took doors as open, or left keys and holes behind.</summary>
    /// <param name="report">The report.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when Lara does not finish the level or nothing speaks against it.</returns>
    public static PlayText? FinishDoubt(PlayabilityReport report, TRVersion.Game game)
    {
        if (report.Finishes.All(static finish => finish.FiredAt is null))
            return null;

        DoorReach[] takenAsOpen = [.. report.Doors.Where(static door => door.OpenedAt is not null && (door.ScriptedIn is not null || door.IsAssumed))];
        MoveableInstance[] items = [.. report.Items.Where(static item => item.Quest is not null && item.ReachedAt is null).Select(static item => item.Item)];
        MoveableInstance[] holes = [.. report.Locks.Where(static hole => hole.UsedAt is null && hole.Problem != PlayProblem.NoTrigger).Select(static hole => hole.Hole)];
        var reasons = new List<FindingText>();

        if (takenAsOpen.Length > 0)
            reasons.Add(s_doubtDoors.With(Listed(takenAsOpen, game)));

        if (items.Length > 0)
            reasons.Add(Counted(s_doubtItem, s_doubtItems, items, game));

        if (holes.Length > 0)
            reasons.Add(Counted(s_doubtHole, s_doubtHoles, holes, game));

        return reasons.Count == 0 ? null : new PlayText(s_finishDoubt.With(FindingText.List(reasons, separator: "; ")), s_findOut);
    }

    /// <summary>Tells that the game does not have an object that is placed in the level.</summary>
    /// <param name="moveable">The object, which no loaded wad has.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText Missing(MoveableInstance moveable, TRVersion.Game game)
        => new(s_missing.With(NameOf(moveable, game)), s_loadWad);

    /// <summary>Tells why a door stays shut, that a script may open it, or that the check does not judge it.</summary>
    /// <param name="door">The door.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when the door opens as far as the check can tell.</returns>
    public static PlayText? Of(DoorReach door, TRVersion.Game game)
    {
        string name = NameOf(door.Door, game);
        string item = door.Takes?.ToString() ?? string.Empty;

        return door.Problem switch
        {
            PlayProblem.Missing => Missing(door.Door, game),
            PlayProblem.DeviceMissing => new PlayText(s_doorDeviceMissing.With(name, Openers(door.Openers, game)), s_loadDevice),
            PlayProblem.NoTrigger when door.Mentions is { Count: > 0 } mentions => new PlayText(s_doorOnlyNamed.With(name, Openers(mentions, game)), s_openDoor),
            PlayProblem.NoTrigger => new PlayText((HasVolumes(game) ? s_doorNoTriggerOrScript : s_doorNoTrigger).With(name), s_nameDoor),
            PlayProblem.TriggerNotReached => new PlayText(s_doorTriggerNotReached.With(name, Openers(door.Openers, game)), WithLimits(s_moveDoorTrigger)),
            PlayProblem.ItemMissing => new PlayText(s_doorItemMissing.With(name, item), s_placeItem.With(item)),
            PlayProblem.ItemNotReached => new PlayText(s_doorItemNotReached.With(name, item), WithLimits(s_moveDoorItem, item)),
            PlayProblem.CodeBitsMissing => new PlayText(s_doorCodeBits.With(name, Openers(door.Openers, game)), s_setCodeBits),
            PlayProblem.NotJudged => Stopped,
            _ when door.ScriptedIn is { } place => new PlayText(s_doorScripted.With(name, place), null),
            _ when door.IsAssumed => Assumed([door], game),
            _ => null
        };
    }

    /// <summary>Tells that TRNG triggers may open doors, in one sentence for all of them.</summary>
    /// <param name="doors">The doors that only TRNG triggers open, at least one.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText Assumed(IReadOnlyList<DoorReach> doors, TRVersion.Game game)
    {
        if (doors.Count > 1)
            return new PlayText(s_doorsAssumed.With(doors.Count, Listed(doors, game)), null);

        OpenerReach[] fired = [.. doors[0].Openers.Where(static opener => opener is { IsAssumed: true, FiredAt: not null })];

        return new PlayText(s_doorAssumed.With(NameOf(doors[0].Door, game), Openers(fired, game)), null);
    }

    /// <summary>Tells that scripts may open doors, in one sentence for all of them.</summary>
    /// <param name="doors">The doors that a script or an event set names and no trigger opens, at least one.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText Scripted(IReadOnlyList<DoorReach> doors, TRVersion.Game game)
    {
        if (doors.Count == 1 && Of(doors[0], game) is { } single)
            return single;

        FindingText places = FindingText.List(doors.Select(static door => door.ScriptedIn).OfType<FindingText>().DistinctBy(static place => place.ToString()));

        return new PlayText(s_doorsScripted.With(doors.Count, places, Listed(doors, game)), null);
    }

    /// <summary>Tells why a hole cannot be used, or why the check does not judge it.</summary>
    /// <param name="hole">The hole, with a problem.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when Lara uses the hole and the check judged it.</returns>
    public static PlayText? Of(LockReach hole, TRVersion.Game game)
    {
        string name = NameOf(hole.Hole, game);
        FindingText item = hole.Takes is { } takes ? takes.ToString() : s_itsItem;

        return hole.Problem switch
        {
            PlayProblem.Missing => Missing(hole.Hole, game),
            PlayProblem.NoTrigger => new PlayText((HasVolumes(game) ? s_holeNoTriggerOrScript : s_holeNoTrigger).With(name), s_addKeyTrigger),
            PlayProblem.ItemMissing => new PlayText(s_holeItemMissing.With(name, item), s_placeItem.With(item)),
            PlayProblem.TriggerNotReached => new PlayText(s_holeTriggerNotReached.With(name, Openers(hole.Openers, game)), WithLimits(s_moveHole)),
            PlayProblem.ItemNotReached => new PlayText(s_holeItemNotReached.With(name, item, Items(hole.Items)), WithLimits(s_moveHoleItem, item)),
            PlayProblem.NotJudged when hole.UsedAt is not null => new PlayText(s_holeNotJudged.With(name), s_checkByHand),
            PlayProblem.NotJudged => Stopped,
            _ => null
        };
    }

    /// <summary>Tells that holes take more of an item than the level has.</summary>
    /// <param name="shortage">The shortage.</param>
    /// <returns>The text.</returns>
    public static PlayText Of(ItemShortage shortage)
        => new(s_tooFewItems.With(shortage.Holes, shortage.Item, shortage.Count), s_placeMore.With(shortage.Holes - shortage.Count, shortage.Item));

    /// <summary>Tells that Lara does not get an item.</summary>
    /// <param name="item">The item, which she does not get.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText ItemNotReached(ItemReach item, TRVersion.Game game)
    {
        string name = NameOf(item.Item, game);

        if (item.Missing)
            return Missing(item.Item, game);

        if (item.Place is null)
            return new PlayText(s_itemInWall.With(name), s_moveOutOfWall);

        if (item.StartsHidden)
            return new PlayText(s_itemHidden.With(name), s_showItem);

        return new PlayText(s_itemNotReached.With(name), WithLimits(s_openWay));
    }

    /// <summary>Tells that Lara does not get pickups that she does not need.</summary>
    /// <param name="pickups">The pickups of one room, at least one.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    internal static PlayText PickupsNotReached(IReadOnlyList<MoveableInstance> pickups, TRVersion.Game game)
    {
        FindingText names = FindingText.List(pickups.Select(pickup => NameOf(pickup, game)).Distinct(), MaxNamed);

        return new PlayText(pickups.Count == 1 ? s_pickupNotReached.With(names) : s_pickupsNotReached.With(pickups.Count, names), WithLimits(s_openWayToPickup));
    }

    /// <summary>Tells that Lara does not set off a trigger of a secret or of the finish.</summary>
    /// <param name="trigger">The trigger, which she does not set off.</param>
    /// <returns>The text.</returns>
    public static PlayText TriggerNotReached(TriggerReach trigger)
    {
        if (trigger.Number is { } number)
            return new PlayText(s_secretNotReached.With(number), WithLimits(s_moveTrigger));

        return new PlayText(s_finishNotReached, WithLimits(s_moveFinish));
    }

    /// <summary>Tells that Lara gets into no sector of a room.</summary>
    /// <param name="room">The room, which she does not get into.</param>
    /// <param name="joinedByPortals">Whether a chain of portals that can be passed joins the room to Lara's room.</param>
    /// <returns>The text.</returns>
    public static PlayText RoomNotReached(RoomReach room, bool joinedByPortals)
    {
        if (!joinedByPortals)
            return new PlayText(s_roomNotJoined.With(room.Room.Name), s_connectRoom);

        return new PlayText(s_roomNotReached.With(room.Room.Name, room.Places), WithLimits(s_openRoom));
    }

    /// <summary>Describes a place: its room by name and its sector.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The text.</returns>
    public static FindingText Where(RoomCell place)
        => s_place.With(place.Room.Name, place.X, place.Z);

    /// <summary>Gets the name of an object, as the catalog of the game names it.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The name.</returns>
    public static string NameOf(MoveableInstance moveable, TRVersion.Game game)
        => TrCatalog.GetMoveableName(game, moveable.WadObjectId.TypeId);

    // A volume or the script of the level can do what a trigger does.
    private static bool HasVolumes(TRVersion.Game game)
        => EngineSpec.OfOrUnknown(game).Objects.HasVolumes;

    private static FindingText WithLimits(FindingFormat format, params object[] arguments)
        => format.With([.. arguments, s_limits.With()]);

    private static FindingText Counted(FindingFormat one, FindingFormat several, MoveableInstance[] moveables, TRVersion.Game game)
    {
        FindingText named = FindingText.List(moveables.Select(moveable => s_inRoom.With(NameOf(moveable, game), moveable.Room?.Name ?? string.Empty)), MaxNamed);

        return moveables.Length == 1 ? one.With(named) : several.With(moveables.Length, named);
    }

    private static FindingText Listed(IReadOnlyList<DoorReach> doors, TRVersion.Game game)
        => FindingText.List(doors.Select(door => NameOf(door.Door, game)), MaxNamed);

    private static FindingText Openers(IReadOnlyList<OpenerReach> openers, TRVersion.Game game)
        => FindingText.List(openers.Select(opener => Opener(opener, game)), MaxNamedTriggers, "; ");

    private static FindingText Opener(OpenerReach opener, TRVersion.Game game)
    {
        FindingText trigger = TypeName(opener.Type);
        string room = opener.Trigger.Room?.Name ?? string.Empty;
        RectangleInt2 area = opener.Trigger.Area;

        if (opener.Device is { } device)
            trigger = s_triggerOf.With(trigger, NameOf(device, game));

        if (opener.IsAssumed)
            trigger = s_triggerWithTarget.With(trigger, opener.Trigger.TargetType.ToString());

        return area.Start == area.End
            ? s_triggerAt.With(trigger, room, area.X0, area.Y0)
            : s_triggerAtSectors.With(trigger, room, area.X0, area.Y0, area.X1, area.Y1);
    }

    private static FindingText Items(IReadOnlyList<ItemReach> items)
    {
        if (items.Count == 0)
            return s_noItems;

        FindingText where = items[0].Place is { } place ? Where(place) : s_wall;

        return items.Count == 1 ? s_itemCannotBeReached.With(where) : s_itemsCannotBeReached.With(where, items.Count - 1);
    }

    // The type of a trigger as the trigger window names it: a switch trigger, a key trigger, a pad trigger, a plain trigger.
    private static FindingText TypeName(TriggerType type) => type switch
    {
        TriggerType.Trigger => s_plainTrigger,
        TriggerType.HeavySwitch => s_heavySwitchTrigger,
        TriggerType.HeavyAntitrigger => s_heavyAntiTrigger,
        TriggerType.Antitrigger => s_antiTrigger,
        TriggerType.Antipad => s_antipadTrigger,
        TriggerType.ConditionNg => s_conditionTrigger,
        TriggerType.TightRope => s_tightropeTrigger,
        _ => s_otherTrigger.With(type.ToString().ToLowerInvariant())
    };
}
