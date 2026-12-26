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
public sealed record PlayText(string Message, string? Suggestion);

/// <summary>
/// The sentences that tell what keeps a level from being played through (<see cref="PlayabilityReport"/>): the level check and the agent answers say the same.
/// </summary>
public static class PlayabilityText
{
    private const int MaxNamedDoors = 5;

    private const string Limits = "The check follows walking, crawling, climbing, ladders, drops, swimming and running jumps by the movement setting of the level; monkey swings, ropes, "
        + "poles, pushable blocks and other moveables are not followed.";

    /// <summary>Gets the text for everything that Lara does not reach because the level has no start: no Lara, or Lara in a wall.</summary>
    public static PlayText NoStart { get; } = new(
        "Nothing is reached: the level has no Lara, or she stands in a wall.",
        "Place Lara (moveable 0) on an open sector where the level starts.");

    /// <summary>Gets the text for what the check does not judge because it stopped at its limit of places before it followed the whole level.</summary>
    public static PlayText Stopped { get; } = new(
        "Not judged: the check stopped at its limit of places before it followed the whole level, so it cannot tell whether Lara gets here.",
        null);

    /// <summary>Tells that no trigger finishes the level, which is no fault while the level is being built.</summary>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText NoFinish(TRVersion.Game game)
    {
        return new PlayText(
            "No trigger finishes the level." + (EngineSpec.OfOrUnknown(game).Objects.HasVolumes ? " That is fine when a level script or an event ends it." : string.Empty),
            "When the level is meant to be played to its end, add a trigger with the target type finishLevel where it ends.");
    }

    /// <summary>Tells why a level that Lara finishes in the check may still not be finished in the game: the check took doors as open, or left keys and holes behind.</summary>
    /// <param name="report">The report.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when Lara does not finish the level or nothing speaks against it.</returns>
    public static PlayText? FinishDoubt(PlayabilityReport report, TRVersion.Game game)
    {
        if (report.Finishes.All(static finish => finish.FiredAt is null))
            return null;

        DoorReach[] takenAsOpen = [.. report.Doors.Where(static door => door.OpenedAt is not null && (door.ScriptedIn is not null || door.IsAssumed))];
        ItemReach[] items = [.. report.Items.Where(static item => item.Quest is not null && item.ReachedAt is null)];
        LockReach[] holes = [.. report.Locks.Where(static hole => hole.UsedAt is null && hole.Problem != PlayProblem.NoTrigger)];
        var reasons = new List<string>();

        if (takenAsOpen.Length > 0)
            reasons.Add($"the check took {Listed(takenAsOpen, game)} as open, because a script or a TRNG trigger may open it");

        if (items.Length > 0)
            reasons.Add($"she does not get {Counted(items.Length, "key or puzzle item")} ({Named(items.Select(static item => item.Item), game)})");

        if (holes.Length > 0)
            reasons.Add($"she does not use {Counted(holes.Length, "hole")} ({Named(holes.Select(static hole => hole.Hole), game)})");

        if (reasons.Count == 0)
            return null;

        return new PlayText(
            "Lara gets to a trigger that finishes the level in this check, but " + string.Join("; ", reasons) + ". So this is no proof that the level can be finished.",
            "Find out whether the way to the end needs what is missing, and pass flipMaps, links and openDoors for what the check does not follow.");
    }

    private static string Counted(int count, string noun)
        => count == 1 ? "1 " + noun : $"{count} {noun}s";

    private static string Named(IEnumerable<MoveableInstance> moveables, TRVersion.Game game)
    {
        MoveableInstance[] all = [.. moveables];
        string named = string.Join(", ", all.Take(MaxNamedDoors).Select(moveable => $"{NameOf(moveable, game)} in the room '{moveable.Room?.Name}'"));

        return all.Length > MaxNamedDoors ? named + $" and {all.Length - MaxNamedDoors} more" : named;
    }

    /// <summary>Tells that the game does not have an object that is placed in the level.</summary>
    /// <param name="moveable">The object, which no loaded wad has.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText Missing(MoveableInstance moveable, TRVersion.Game game)
    {
        return new PlayText(
            NameOf(moveable, game) + " is in no loaded wad, so the game does not have it.",
            "Load a wad that has the object, replace the object with one that the wads have, or delete it.");
    }

    /// <summary>Tells why a door stays shut, that a script may open it, or that the check does not judge it.</summary>
    /// <param name="door">The door.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when the door opens as far as the check can tell.</returns>
    public static PlayText? Of(DoorReach door, TRVersion.Game game)
    {
        string name = "The door " + NameOf(door.Door, game);

        return door.Problem switch
        {
            PlayProblem.Missing => Missing(door.Door, game),
            PlayProblem.DeviceMissing => new PlayText(
                name + " stays shut: no loaded wad has the switch, hole or pickup that sets off its trigger, " + Openers(door.Openers, game) + ".",
                "Load a wad that has the object that the trigger waits for, or replace that object with one that the wads have."),
            PlayProblem.NoTrigger when door.Mentions is { Count: > 0 } mentions => new PlayText(
                name + " stays shut: no trigger opens it. It is named by " + Openers(mentions, game) + ", but a condition only tests it, an anti trigger only shuts it, a dummy does nothing, "
                    + "and a trigger that aims at it only turns the camera to it.",
                "Add a trigger that opens the door (a switch, a key trigger or a plain trigger), or remove the door if Lara is never meant to pass it."),
            PlayProblem.NoTrigger => new PlayText(
                name + " stays shut: no trigger names it" + (EngineSpec.OfOrUnknown(game).Objects.HasVolumes ? " (a volume or a level script may still open it)" : string.Empty) + ".",
                "Add a trigger that names the door (a switch, a key trigger or a plain trigger), or remove the door if Lara is never meant to pass it."),
            PlayProblem.TriggerNotReached => new PlayText(
                name + " stays shut: Lara gets to no sector of the triggers that open it, " + Openers(door.Openers, game) + ".",
                "Move a trigger, its switch or its hole where Lara gets to before the door, or open a way to it. " + Limits),
            PlayProblem.ItemMissing => new PlayText(
                name + " stays shut: its key trigger waits for " + door.Takes + ", which the level does not have.",
                "Place a " + door.Takes + " where Lara gets it before she reaches the hole."),
            PlayProblem.ItemNotReached => new PlayText(
                name + " stays shut: its key trigger waits for " + door.Takes + ", and Lara gets none before it (it lies where she cannot get, or behind the door it opens).",
                "Move a " + door.Takes + " where Lara gets it before the hole. " + Limits),
            PlayProblem.CodeBitsMissing => new PlayText(
                name + " stays shut: the triggers that Lara sets off do not set all five code bits of the door, " + Openers(door.Openers, game) + ".",
                "Set all five code bits on the triggers that Lara reaches, or make the triggers with the missing bits reachable. All triggers of a sector use the code bits of the one that sets it up: "
                    + "the switch, key or pickup trigger, otherwise the oldest."),
            PlayProblem.NotJudged => Stopped,
            _ when door.ScriptedIn is { } place => new PlayText(name + " may be opened by a script (named in " + place + "); no trigger opens it. The check takes it as open.", null),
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
        const string Reason = "The check does not know what the trigger does with a door, so it takes the door as open once Lara sets the trigger off.";

        if (doors.Count == 1)
        {
            OpenerReach[] fired = [.. doors[0].Openers.Where(static opener => opener is { IsAssumed: true, FiredAt: not null })];
            return new PlayText($"The door {NameOf(doors[0].Door, game)} may be opened by a TRNG trigger, {Openers(fired, game)}. {Reason}", null);
        }

        return new PlayText($"{doors.Count} doors may be opened by TRNG triggers that name them: {Listed(doors, game)}. {Reason}", null);
    }

    /// <summary>Tells that scripts may open doors, in one sentence for all of them.</summary>
    /// <param name="doors">The doors that a script or an event set names and no trigger opens, at least one.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text.</returns>
    public static PlayText Scripted(IReadOnlyList<DoorReach> doors, TRVersion.Game game)
    {
        if (doors.Count == 1 && Of(doors[0], game) is { } single)
            return single;

        return new PlayText(
            $"{doors.Count} doors that no trigger opens may be opened by a script (named in {string.Join(", ", doors.Select(static door => door.ScriptedIn).Distinct())}), so the check takes them as open: "
                + Listed(doors, game) + ".",
            null);
    }

    private static string Listed(IReadOnlyList<DoorReach> doors, TRVersion.Game game)
    {
        string named = string.Join(", ", doors.Take(MaxNamedDoors).Select(door => NameOf(door.Door, game)));

        return doors.Count > MaxNamedDoors ? named + $" and {doors.Count - MaxNamedDoors} more" : named;
    }

    /// <summary>Tells why a hole cannot be used, or why the check does not judge it.</summary>
    /// <param name="hole">The hole, with a problem.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The text, or <see langword="null"/> when Lara uses the hole and the check judged it.</returns>
    public static PlayText? Of(LockReach hole, TRVersion.Game game)
    {
        string name = "The hole " + NameOf(hole.Hole, game);
        string item = hole.Takes?.ToString() ?? "its item";

        return hole.Problem switch
        {
            PlayProblem.Missing => Missing(hole.Hole, game),
            PlayProblem.NoTrigger => new PlayText(
                name + " has no key trigger, so using it does nothing" + (EngineSpec.OfOrUnknown(game).Objects.HasVolumes ? " unless a volume or a level script reacts to it" : string.Empty) + ".",
                "Add a key trigger that names the hole on the sector where Lara uses it, with the triggers it should fire (the door it opens) on the same sector."),
            PlayProblem.ItemMissing => new PlayText(
                name + " takes " + item + ", which the level does not have.",
                "Place a " + item + " where Lara gets it before she reaches the hole."),
            PlayProblem.TriggerNotReached => new PlayText(
                name + " cannot be used: Lara gets to no sector of its key trigger, " + Openers(hole.Openers, game) + ".",
                "Open a way for Lara to the hole, or move the hole and its trigger where she gets to. " + Limits),
            PlayProblem.ItemNotReached => new PlayText(
                name + " cannot be used: Lara gets no " + item + " before it; " + Items(hole.Items) + ".",
                "Move a " + item + " where Lara gets it before the hole, or open a way to one; an item behind the door that the hole opens is never reached. " + Limits),
            PlayProblem.NotJudged when hole.UsedAt is not null => new PlayText(
                name + " is not judged: the catalogs pair it with no key or puzzle item, so the check takes it as usable once Lara gets to its key trigger.",
                "Make sure by hand that Lara gets the item it takes before she reaches it."),
            PlayProblem.NotJudged => Stopped,
            _ => null
        };
    }

    /// <summary>Tells that holes take more of an item than the level has.</summary>
    /// <param name="shortage">The shortage.</param>
    /// <returns>The text.</returns>
    public static PlayText Of(ItemShortage shortage)
    {
        return new PlayText(
            $"{shortage.Holes} holes with key triggers take {shortage.Item}, but the level has {shortage.Count}; each use spends one, so a hole stays unused.",
            $"Place {shortage.Holes - shortage.Count} more {shortage.Item} where Lara gets them, or give a hole another item number.");
    }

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
            return new PlayText($"The item {name} lies in a wall, where Lara cannot pick it up.", "Move it onto an open sector.");

        if (item.StartsHidden)
            return new PlayText($"Lara does not get the item {name}: it starts invisible and no trigger that she sets off shows it, or she cannot get to it.", "Add a trigger that names it where Lara gets to, or make it visible.");

        return new PlayText($"Lara cannot get to the item {name} from her start with the doors that she can open.", "Open a way to it, or move it where she gets to. " + Limits);
    }

    /// <summary>Tells that Lara does not set off a trigger of a secret or of the finish.</summary>
    /// <param name="trigger">The trigger, which she does not set off.</param>
    /// <returns>The text.</returns>
    public static PlayText TriggerNotReached(TriggerReach trigger)
    {
        if (trigger.Number is { } number)
            return new PlayText($"Lara cannot find secret {number}: she sets off no sector of its trigger.", "Move the trigger where she gets to, or open a way to it. " + Limits);

        return new PlayText("Lara sets off no trigger that finishes the level, so the level cannot be finished.", "Move a finish trigger where she gets to, or open a way to it. " + Limits);
    }

    /// <summary>Tells that Lara gets into no sector of a room.</summary>
    /// <param name="room">The room, which she does not get into.</param>
    /// <param name="joinedByPortals">Whether a chain of portals that can be passed joins the room to Lara's room.</param>
    /// <returns>The text.</returns>
    public static PlayText RoomNotReached(RoomReach room, bool joinedByPortals)
    {
        if (!joinedByPortals)
        {
            return new PlayText(
                $"Lara cannot get into the room '{room.Room.Name}': no chain of portals that can be passed joins it to her room.",
                "Connect the room with a portal, or leave it if it is not meant to be reached.");
        }

        return new PlayText(
            $"Lara cannot get into the room '{room.Room.Name}' from her start, though portals join it to her room: none of its {room.Places} sectors is reachable.",
            "Lower a step, a ledge or a gap on the way, open a door, or leave it if the room is not meant to be entered. " + Limits);
    }

    /// <summary>Describes a place: its room by name and its sector.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The text.</returns>
    public static string Where(RoomCell place)
        => $"the room '{place.Room.Name}' at sector ({place.X}, {place.Z})";

    /// <summary>Gets the name of an object, as the catalog of the game names it.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The name.</returns>
    public static string NameOf(MoveableInstance moveable, TRVersion.Game game)
        => TrCatalog.GetMoveableName(game, moveable.WadObjectId.TypeId);

    private static string Openers(IReadOnlyList<OpenerReach> openers, TRVersion.Game game)
    {
        IEnumerable<string> listed = openers.Take(3).Select(opener =>
        {
            string device = opener.Device is { } moveable ? " of " + NameOf(moveable, game) : string.Empty;
            string action = opener.IsAssumed ? $" with the target type {opener.Trigger.TargetType}" : string.Empty;
            RectangleInt2 area = opener.Trigger.Area;
            string sectors = area.X0 == area.X1 && area.Y0 == area.Y1 ? $"sector ({area.X0}, {area.Y0})" : $"sectors ({area.X0}, {area.Y0})-({area.X1}, {area.Y1})";

            return $"{TypeName(opener.Type)} trigger{device}{action} in the room '{opener.Trigger.Room?.Name}' at {sectors}";
        });

        string text = string.Join("; ", listed);

        return openers.Count > 3 ? text + $" and {openers.Count - 3} more" : text;
    }

    private static string Items(IReadOnlyList<ItemReach> items)
    {
        if (items.Count == 0)
            return "the level has none";

        ItemReach first = items[0];
        string where = first.Place is { } place ? Where(place) : "a wall";
        string more = items.Count > 1 ? $" and {items.Count - 1} more" : string.Empty;

        return $"the one in {where}{more} cannot be reached";
    }

    // The type of a trigger as the trigger window names it: a switch trigger, a key trigger, a pad trigger, a plain trigger.
    private static string TypeName(TriggerType type) => type switch
    {
        TriggerType.Trigger => "a plain",
        TriggerType.HeavySwitch => "a heavy switch",
        TriggerType.HeavyAntitrigger => "a heavy anti",
        TriggerType.Antitrigger => "an anti",
        TriggerType.Antipad => "an antipad",
        TriggerType.ConditionNg => "a condition",
        TriggerType.TightRope => "a tightrope",
        _ => "a " + type.ToString().ToLowerInvariant()
    };
}
