#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>Why a part of the level does not work out when it is played through from Lara's start.</summary>
public enum PlayProblem
{
    /// <summary>Nothing: Lara reaches it, opens it or uses it.</summary>
    None,

    /// <summary>Lara does not reach it with the doors and holes that she can open.</summary>
    NotReached,

    /// <summary>No trigger opens the door, or no key trigger names the hole, so it never does anything.</summary>
    NoTrigger,

    /// <summary>No loaded wad has the object, so the game does not have it.</summary>
    Missing,

    /// <summary>The switch, hole or pickup that the trigger of the door waits for is in no loaded wad, so the game does not have it and Lara cannot set off the trigger.</summary>
    DeviceMissing,

    /// <summary>Lara reaches no sector of the triggers that open it: the switch, the hole or the trigger is out of her reach.</summary>
    TriggerNotReached,

    /// <summary>The level has no item that the hole takes.</summary>
    ItemMissing,

    /// <summary>The level has the item, but Lara does not reach it before the hole: it lies where she cannot get, or behind what it opens.</summary>
    ItemNotReached,

    /// <summary>Triggers that Lara sets off open the door only in part: the triggers that set up their sectors do not set all five code bits together.</summary>
    CodeBitsMissing,

    /// <summary>
    /// Not judged: the check stopped at its limit of places before it followed the whole level, so it cannot tell; or, for a hole that Lara uses, the catalogs pair the hole with no
    /// item, so the check takes it as usable without knowing what it takes.
    /// </summary>
    NotJudged
}

/// <summary>The triggers of one trigger object that open a door or use a hole.</summary>
/// <param name="Trigger">The trigger object: for a door the trigger that names the door, for a hole its key trigger.</param>
/// <param name="Type">How the sectors of the trigger fire: the type of the trigger that sets them up (a switch, a key, a plain trigger, a pad, a heavy trigger and so on).</param>
/// <param name="Device">The switch, hole or pickup that the trigger waits for, or <see langword="null"/> when Lara only has to get to the sector.</param>
/// <param name="Sectors">The number of sectors of the trigger that the check follows.</param>
/// <param name="ReachedSectors">The number of them that Lara reaches.</param>
/// <param name="FiredAt">The step at which the trigger first fires, or <see langword="null"/> when it never does.</param>
/// <param name="IsAssumed">Whether the trigger is a TRNG action, flip effect or timer field: the check does not know what it does with the door and takes it as opening the door.</param>
public sealed record OpenerReach(TriggerInstance Trigger, TriggerType Type, MoveableInstance? Device, int Sectors, int ReachedSectors, int? FiredAt, bool IsAssumed = false);

/// <summary>A door that stands in a doorway, and whether Lara gets it open.</summary>
/// <param name="Door">The door.</param>
/// <param name="Role">A door that triggers open (<see cref="PlayRole.Door"/>) or one Lara opens herself (<see cref="PlayRole.InteractiveDoor"/>).</param>
/// <param name="StartsOpen">Whether the door is open when the level starts: all five code bits of the object are set.</param>
/// <param name="Openers">The triggers that open the door, in the order of the rooms.</param>
/// <param name="OpenedAt">The step at which the door opens (0 when it starts open, Lara opens it herself or a script may open it), or <see langword="null"/> when it stays shut.</param>
/// <param name="Problem">Why it stays shut, or <see cref="PlayProblem.None"/>.</param>
/// <param name="Takes">For a door that a key trigger opens and that stays shut for want of the item, the item; otherwise <see langword="null"/>.</param>
/// <param name="ScriptedIn">
/// For a door that no trigger opens, the level script or the event set that does, in words: it may open the door, so the check takes the door as open. Otherwise <see langword="null"/>.
/// </param>
/// <param name="IsAssumed">Whether the door opens only by a TRNG trigger of which the check does not know what it does.</param>
/// <param name="Mentions">For a door that no trigger opens, the triggers that name it all the same: conditions, anti triggers, dummies and those that turn the camera to it.</param>
public sealed record DoorReach(
    MoveableInstance Door,
    PlayRole Role,
    bool StartsOpen,
    IReadOnlyList<OpenerReach> Openers,
    int? OpenedAt,
    PlayProblem Problem,
    QuestItem? Takes,
    FindingText? ScriptedIn = null,
    bool IsAssumed = false,
    IReadOnlyList<OpenerReach>? Mentions = null);

/// <summary>A key hole or puzzle hole, and whether Lara uses it.</summary>
/// <param name="Hole">The hole.</param>
/// <param name="Role">A key hole or a puzzle hole.</param>
/// <param name="Takes">The item the hole takes, or <see langword="null"/> when the catalogs pair it with none (the check then takes it as usable, and its problem is <see cref="PlayProblem.NotJudged"/>).</param>
/// <param name="Openers">Its key triggers: the triggers that fire when Lara uses it.</param>
/// <param name="UsedAt">The step at which Lara uses it, or <see langword="null"/> when she cannot.</param>
/// <param name="Problem">Why she cannot, <see cref="PlayProblem.NotJudged"/> when the check cannot tell, or <see cref="PlayProblem.None"/>.</param>
/// <param name="Items">The items of the level that it takes, placed and made of pieces.</param>
public sealed record LockReach(MoveableInstance Hole, PlayRole Role, QuestItem? Takes, IReadOnlyList<OpenerReach> Openers, int? UsedAt, PlayProblem Problem, IReadOnlyList<ItemReach> Items);

/// <summary>A pickup, key, puzzle item or piece, and whether Lara gets it.</summary>
/// <param name="Item">The object.</param>
/// <param name="Role">A pickup, a key item or a puzzle item.</param>
/// <param name="Quest">The key or puzzle item it is, or <see langword="null"/> for another pickup.</param>
/// <param name="Place">The place where it lies, or <see langword="null"/> when it is in a wall.</param>
/// <param name="StartsHidden">Whether it is invisible at the start, so a trigger has to show it before Lara can pick it up.</param>
/// <param name="ReachedAt">The step at which Lara gets it, or <see langword="null"/> when she does not.</param>
/// <param name="Missing">Whether no loaded wad has it, so the game does not have it and Lara never gets it.</param>
public sealed record ItemReach(MoveableInstance Item, PlayRole Role, QuestItem? Quest, RoomCell? Place, bool StartsHidden, int? ReachedAt, bool Missing);

/// <summary>A trigger that finds a secret or finishes the level, and whether Lara sets it off.</summary>
/// <param name="Trigger">The trigger.</param>
/// <param name="Number">The number of the secret, or <see langword="null"/> for a finish trigger.</param>
/// <param name="FiredAt">The step at which Lara sets it off, or <see langword="null"/> when she does not.</param>
/// <param name="Sector">The sector of the trigger where Lara first sets it off, or its first sector when she does not.</param>
public sealed record TriggerReach(TriggerInstance Trigger, int? Number, int? FiredAt, VectorInt2 Sector);

/// <summary>A room and how much of it Lara reaches.</summary>
/// <param name="Room">The room.</param>
/// <param name="Places">The number of its sectors that Lara can stand or swim in: those with a floor or water, and no wall or portal that she falls or steps through.</param>
/// <param name="Reached">The number of them that she reaches.</param>
/// <param name="FirstReachedAt">The step at which she first gets into the room, or <see langword="null"/> when she does not.</param>
/// <param name="JoinedByPortals">Whether a chain of portals that can be passed joins the room to the room where Lara starts, whatever her moves.</param>
public sealed record RoomReach(Room Room, int Places, int Reached, int? FirstReachedAt, bool JoinedByPortals);

/// <summary>An item that more holes take than the level has.</summary>
/// <param name="Item">The item.</param>
/// <param name="Holes">The number of holes with key triggers that take it.</param>
/// <param name="Count">The number of the items in the level: those placed and those made of two pieces.</param>
/// <param name="FirstHole">The first of the holes, where the finding is placed.</param>
public sealed record ItemShortage(QuestItem Item, int Holes, int Count, MoveableInstance FirstHole);

/// <summary>
/// The level played through from Lara's start: the places she reaches, in which step, and the doors, holes, items, secrets and finish triggers with whether she gets to them.
/// </summary>
/// <remarks>
/// Step 0 is what Lara reaches from her start without opening anything. Each later step is what she reaches once the doors that open at the end of the step before are open, so a
/// door that opens at step 2 needs two rounds of switches, keys or triggers before it. A key is taken as kept when it is used, so whether there are enough of them is told by
/// <see cref="Shortages"/> instead.
/// </remarks>
/// <param name="Lara">The Lara whose start the check plays from, or <see langword="null"/> when the level has none.</param>
/// <param name="Start">The place where she starts, or <see langword="null"/> without Lara or when she stands in a wall.</param>
/// <param name="Profile">The movement limits that the moves were judged by: those of the level, for its game version.</param>
/// <param name="Places">Every place of the level: the sectors of the rooms that Lara can stand or swim in, by room and then by sector, and after them those on bridges and trapdoors.</param>
/// <param name="Reached">The places Lara reaches, each with its step.</param>
/// <param name="Rooms">The rooms that have places, in the order of the level.</param>
/// <param name="Items">The pickups, keys and puzzle items of the rooms that are no flip rooms.</param>
/// <param name="Doors">The doors of the rooms that are no flip rooms.</param>
/// <param name="Locks">The key holes and puzzle holes of the rooms that are no flip rooms.</param>
/// <param name="Secrets">The triggers that find a secret.</param>
/// <param name="Finishes">The triggers that finish the level.</param>
/// <param name="Shortages">The items that more holes take than the level has.</param>
/// <param name="Steps">The number of the last step.</param>
/// <param name="Exhausted">
/// Whether the check stopped at its limit of places before it could follow the whole level. What Lara reached by then still fires; the doors and holes that are not open or used
/// then are <see cref="PlayProblem.NotJudged"/>.
/// </param>
public sealed record PlayabilityReport(
    MoveableInstance? Lara,
    RoomCell? Start,
    MovementProfile Profile,
    IReadOnlyList<RoomCell> Places,
    IReadOnlyDictionary<RoomCell, int> Reached,
    IReadOnlyList<RoomReach> Rooms,
    IReadOnlyList<ItemReach> Items,
    IReadOnlyList<DoorReach> Doors,
    IReadOnlyList<LockReach> Locks,
    IReadOnlyList<TriggerReach> Secrets,
    IReadOnlyList<TriggerReach> Finishes,
    IReadOnlyList<ItemShortage> Shortages,
    int Steps,
    bool Exhausted)
{
    /// <summary>Gets whether flip maps can be on in more sets than the check looks at, so that it left some out.</summary>
    public bool LeftFlipMapsOut { get; init; }

    /// <summary>Gets the triggers that lead on and that can be set off while Lara stands elsewhere, by their type and their room, where she does not get to them herself.</summary>
    internal IReadOnlyList<(TriggerType Type, Room Room)> FarTriggers { get; init; } = [];

    /// <summary>Gets the rooms where Lara takes a fall that hurts her, or could take one to a new place when the check does not let her.</summary>
    internal IReadOnlyList<Room> HurtingFalls { get; init; } = [];

    /// <summary>Gets the doors that Lara opened only with an item that the level does not have, as the second run of the check lets her.</summary>
    internal IReadOnlyList<MoveableInstance> DoorsOfMissingItems { get; init; } = [];

    /// <summary>Gets the holes that Lara gets to, but whose item the level does not have.</summary>
    internal IEnumerable<LockReach> HolesOfMissingItems
        => Locks.Where(static hole => hole.Problem == PlayProblem.ItemMissing && hole.Openers.Any(static opener => opener.ReachedSectors > 0));
}
