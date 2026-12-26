#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;

namespace TombEditor.Commands.Playability;

/// <summary>What <c>level.playability</c> answers: the outcome of playing the level through, the counts of every kind, and a page of the entries.</summary>
/// <param name="Start">The place where Lara starts, or <see langword="null"/> when the level has no Lara or she stands in a wall.</param>
/// <param name="AllOpen">Whether every door that stands in a doorway opens and every key hole and puzzle hole with a key trigger is used.</param>
/// <param name="Finishable">Whether Lara reaches a trigger that finishes the level, or <see langword="null"/> when the level has none.</param>
/// <param name="FinishDoubt">Why the level may not be finished in the game although Lara finishes it in the check, or <see langword="null"/>.</param>
/// <param name="FinishHint">The hint for a level that no trigger finishes, or <see langword="null"/>.</param>
/// <param name="Steps">The number of the last step.</param>
/// <param name="Counts">How many entries of each kind there are and how many Lara reaches.</param>
/// <param name="Shortages">The items that more holes take than the level has.</param>
/// <param name="Entries">The entries of the page.</param>
/// <param name="Total">The number of entries that match the filters.</param>
/// <param name="Offset">The number of matching entries skipped before the page.</param>
/// <param name="Remaining">The number of matching entries after the page.</param>
/// <param name="Exhausted">Whether the check stopped at its limit of places before it followed the whole level.</param>
/// <param name="Unfollowed">The ropes, poles and monkey swings that Lara gets to and that the check does not follow.</param>
/// <param name="Limits">The movement limits that Lara's moves were judged by.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PlayabilityResult(
    [property: Description("The place where Lara starts, or null when the level has no Lara (place one with objects.add) or she stands in a wall; then nothing is reached.")] PlaceInfo? Start,
    [property: Description("Whether every door that stands in a doorway opens and every key hole and puzzle hole with a key trigger is used, so nothing stays shut. A hole that the catalogs pair with no item counts as used; its entry says notJudged.")] bool AllOpen,
    [property: Description("Whether Lara reaches a trigger that finishes the level; null when the level has none (a Tomb Engine level may end from a level script). True alone does not say that the level can be finished: read finishDoubt with it.")] bool? Finishable,
    [property: Description("When finishable is true: what speaks against it, or null when nothing does. The check took a door as open that only a script or a TRNG trigger may open, or Lara leaves a key item, a puzzle item or a hole behind.")] string? FinishDoubt,
    [property: Description("A hint about the end of the level when no trigger finishes it; otherwise null. It is no error.")] string? FinishHint,
    [property: Description("The number of the last step. Step 0 is what Lara reaches from her start without opening anything; each later step is what she reaches once the doors that opened in the step before are open.")] int Steps,
    [property: Description("For each kind of entry, how many the level has and how many Lara reaches, opens or uses, over the whole level whatever the filters.")] IReadOnlyList<PlayCount> Counts,
    [property: Description("The key and puzzle items that more holes with key triggers take than the level has (each use spends one), at most 50.")] IReadOnlyList<PlayShortage> Shortages,
    [property: Description("The entries of this page: the problems of each kind first (what Lara does not reach, open or use), then by room slot and sector, kinds in the order lock, door, finish, keyItem, puzzleItem, pickup, secret, room, sector.")] IReadOnlyList<PlayEntry> Entries,
    [property: Description("The number of entries that match the filters, on every page.")] int Total,
    [property: Description("The number of matching entries skipped before this page.")] int Offset,
    [property: Description("The number of matching entries after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("Whether the check stopped at its limit of 100000 places before it followed the whole level; the reach is then incomplete, and what Lara does not reach, open or use by then is notJudged.")] bool Exhausted,
    [property: Description("The ropes, poles, tight ropes and monkey swings that Lara gets to, at most 50. The check does not follow them, so what it calls not reached may lie behind one: pass a link from there when it does.")] IReadOnlyList<PlayUnfollowed> Unfollowed,
    [property: Description("The movement limits of the level (rules.get) that Lara's moves were judged by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A place that Lara gets to and from which she may get further in a way that the check does not follow.</summary>
/// <param name="Kind">What is there.</param>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Sectors">The number of its sectors.</param>
public sealed record PlayUnfollowed(
    [property: Description("What is there: rope, pole, tightRope or monkeySwing.")] UnfollowedWayKind Kind,
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector on X, in the room: of the rope or the pole, or the first of the monkey swing that Lara gets under.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z,
    [property: Description("How many sectors a monkey swing has; 1 for the others.")] int Sectors);

/// <summary>How many entries of a kind there are and how many Lara reaches.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Total">The number of entries of the kind.</param>
/// <param name="Reached">The number that Lara reaches, opens or uses.</param>
public sealed record PlayCount(
    [property: Description("The kind of entry.")] PlayEntryKind Kind,
    [property: Description("The number of entries of the kind in the level (for sector, the sectors Lara can stand or swim in).")] int Total,
    [property: Description("The number of them that Lara reaches, opens or uses.")] int Reached);

/// <summary>An item that more holes take than the level has.</summary>
/// <param name="Item">The item.</param>
/// <param name="Holes">The number of holes with key triggers that take it.</param>
/// <param name="Count">The number of the items in the level.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Suggestion">How to fix it.</param>
public sealed record PlayShortage(
    [property: Description("The item as its Tomb Engine slot names it, for example KEY_ITEM1 or PUZZLE_ITEM2.")] string Item,
    [property: Description("The number of key holes or puzzle holes with key triggers that take it.")] int Holes,
    [property: Description("The number of the items in the level: those placed, and those that two pieces make.")] int Count,
    [property: Description("What is wrong.")] string Message,
    [property: Description("How to fix it.")] string Suggestion);

/// <summary>One thing that Lara reaches or does not: a hole, a door, a finish or secret trigger, an item, a room or a sector.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Room">The slot of its room.</param>
/// <param name="RoomName">The name of its room.</param>
/// <param name="X">Its sector on X in the room, or <see langword="null"/> for a room.</param>
/// <param name="Z">Its sector on Z in the room, or <see langword="null"/> for a room.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Object">The object, for a hole, a door or an item; otherwise <see langword="null"/>.</param>
/// <param name="ObjectListFingerprint">The fingerprint of the object list of its room, for an object; otherwise <see langword="null"/>.</param>
/// <param name="Reached">Whether Lara reaches it, opens it or uses it.</param>
/// <param name="Step">The step at which she does, or <see langword="null"/>.</param>
/// <param name="Problem">Why she does not, or none.</param>
/// <param name="Item">The key or puzzle item: what a hole takes, or what an item is.</param>
/// <param name="Sectors">For a room, the number of its sectors that Lara can stand or swim in.</param>
/// <param name="ReachedSectors">For a room, how many of them she reaches.</param>
/// <param name="Openers">For a door, the triggers that open it; for a hole, its key triggers.</param>
/// <param name="Message">What is wrong, or <see langword="null"/>.</param>
/// <param name="Suggestion">How to fix it, or <see langword="null"/>.</param>
public sealed record PlayEntry(
    [property: Description("What the entry is about: lock (a key or puzzle hole), door, finish (a finish trigger), keyItem, puzzleItem, pickup, secret (a secret trigger), room or sector.")] PlayEntryKind Kind,
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The name of the room.")] string RoomName,
    [property: Description("The sector on X, in sectors from the corner of the room with the lowest X and Z (the border wall is 0); null for a room. For a trigger, the sector where Lara first sets it off, or its first sector.")] int? X,
    [property: Description("The sector on Z, in the room; null for a room.")] int? Z,
    [property: Description("What it is called: the catalog name of an object, \"secret 2\", \"finish\", the name of a room, or \"sector\".")] string Name,
    [property: Description("For a hole, a door or an item, the object as objects.list shows it (room, index, position); pass room, index and objectListFingerprint to the objects commands. Null for the other kinds.")] ObjectSummary? Object,
    [property: Description("For an object, the fingerprint of the object list of its room, which the objects commands take with the room and the index. Null for the other kinds.")] string? ObjectListFingerprint,
    [property: Description("Whether Lara reaches it (a room: any of its sectors), opens it (a door) or uses it (a hole: she reaches its key trigger holding the item it takes), from her start.")] bool Reached,
    [property: Description("The step at which she does: 0 from her start without opening anything, 1 once the doors that the first round of switches, keys and triggers opens are open, and so on. Null when she does not.")] int? Step,
    [property: Description("Why she does not: notReached (out of her reach with the doors she can open, or an item in a wall), noTrigger (no trigger opens the door, or no key trigger names the hole, so it never works), missing (no loaded wad has the object, so the game does not have it), deviceMissing (no loaded wad has the switch, hole or pickup that sets off the trigger of the door), triggerNotReached (she gets to no sector of the switch, hole or trigger that opens it), itemMissing (the level has no item the hole takes), itemNotReached (the item lies where she cannot get, or behind what it opens), codeBitsMissing (the triggers she sets off do not set all five code bits of the door; all triggers of a sector use the bits of the one that sets it up), notJudged (the check cannot tell: it stopped at its limit of places before it got this far, or the catalogs pair the hole with no item, so it is taken as usable once Lara gets to its key trigger). none when she does.")] PlayProblem Problem,
    [property: Description("The key or puzzle item, as its Tomb Engine slot names it: for a hole the item it takes (KEY_ITEM1 for KEY_HOLE1, PUZZLE_ITEM2 for PUZZLE_HOLE2; two pieces, PUZZLE_ITEM2_COMBO1 and _COMBO2, make one), for an item what it is. Null otherwise, or for a hole that the catalogs pair with no item.")] string? Item,
    [property: Description("For a room, the number of its sectors that Lara can stand or swim in; null for the other kinds.")] int? Sectors,
    [property: Description("For a room, how many of those sectors she reaches; null for the other kinds.")] int? ReachedSectors,
    [property: Description("For a door, the triggers that open it; for a hole, its key triggers; at most 10. Null for the other kinds.")] IReadOnlyList<PlayOpener>? Openers,
    [property: Description("What is wrong, with the place of the cause, or that only a script or a TRNG trigger may open the door; null when nothing is.")] string? Message,
    [property: Description("How to fix it, or null.")] string? Suggestion);

/// <summary>A trigger that opens a door or uses a hole, and whether Lara sets it off.</summary>
/// <param name="Room">The slot of the room of the trigger.</param>
/// <param name="Area">The sectors of the trigger.</param>
/// <param name="Type">How its sectors fire.</param>
/// <param name="Device">The switch, hole or pickup that the trigger waits for, or <see langword="null"/>.</param>
/// <param name="ReachedSectors">How many of its sectors Lara reaches.</param>
/// <param name="Step">The step at which it first fires, or <see langword="null"/>.</param>
/// <param name="IsAssumed">Whether the check only assumes that the trigger opens the door.</param>
public sealed record PlayOpener(
    [property: Description("The slot of the room of the trigger.")] int Room,
    [property: Description("The sectors of the trigger, in the room.")] SectorRect Area,
    [property: Description("The type of the trigger that sets up its sectors, which decides when they fire: switch (when Lara uses the switch), key (when she uses the hole with its item), pickup, trigger (when she gets there), pad, heavy (an object such as a pushed block sets it off; taken to fire when Lara gets there), and so on.")] TriggerType Type,
    [property: Description("The catalog name of the switch, hole or pickup that the trigger waits for, or null when Lara only has to get to the sector.")] string? Device,
    [property: Description("How many of its sectors Lara reaches.")] int ReachedSectors,
    [property: Description("The step at which it first fires, or null when it never does.")] int? Step,
    [property: Description("Whether the trigger is a TRNG action, flip effect or timer field that names the door in one of its parameters: the check does not know what it does with the door and takes it as opening it, whatever the code bits are.")] bool IsAssumed);
