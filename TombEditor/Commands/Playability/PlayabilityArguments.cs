#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;

namespace TombEditor.Commands.Playability;

/// <summary>What an entry of <c>level.playability</c> is about.</summary>
public enum PlayEntryKind
{
    /// <summary>A key hole or a puzzle hole.</summary>
    Lock,

    /// <summary>A door.</summary>
    Door,

    /// <summary>A trigger that finishes the level.</summary>
    Finish,

    /// <summary>A key, or a piece of one.</summary>
    KeyItem,

    /// <summary>A puzzle item, or a piece of one.</summary>
    PuzzleItem,

    /// <summary>Another pickup: ammunition, a medipack, a weapon.</summary>
    Pickup,

    /// <summary>A trigger that finds a secret.</summary>
    Secret,

    /// <summary>A room.</summary>
    Room,

    /// <summary>A sector that Lara can stand or swim in.</summary>
    Sector
}

/// <summary>A way that Lara has although the check does not follow it.</summary>
/// <param name="From">The sector where it starts.</param>
/// <param name="To">The sector where it ends.</param>
public sealed record PlayLinkArguments(
    [property: Description("The sector where the way starts. Lara has to get there first.")] SectorAddress From,
    [property: Description("The sector where it ends. The way back needs a link of its own.")] SectorAddress To);

/// <summary>The arguments of <c>level.playability</c>: the filters, the page, and what the check takes for granted.</summary>
/// <param name="Kinds">Only entries of these kinds, or <see langword="null"/> for every kind but sectors.</param>
/// <param name="Reached">Only entries that Lara reaches (<see langword="true"/>) or does not (<see langword="false"/>), or <see langword="null"/> for both.</param>
/// <param name="Room">Only entries in the room of this slot, or <see langword="null"/> for every room.</param>
/// <param name="Offset">How many matching entries to skip.</param>
/// <param name="Limit">The most entries to answer.</param>
/// <param name="Links">The ways that Lara has beside those that the check finds.</param>
/// <param name="OpenDoors">The doors that are open from the start.</param>
/// <param name="FlipMaps">The flip groups whose flip map is on.</param>
public sealed record PlayabilityArguments(
    [property: Description("Only entries of these kinds: lock (key and puzzle holes), door, finish (finish triggers), keyItem, puzzleItem, pickup, secret, room, sector (every sector Lara can stand or swim in; many, so ask for them with a room). Without it every kind but sector.")] IReadOnlyList<PlayEntryKind>? Kinds = null,
    [property: Description("Only entries that Lara reaches, opens or uses (true), or only those she does not (false). Without it both.")] bool? Reached = null,
    [property: Description("Only entries in the room of this slot, as rooms.list numbers them. A flip room is refused unless flipMaps has its group, and then its base room is. Without it every room.")] int? Room = null,
    [property: Description("How many matching entries to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its entries.")] int Offset = 0,
    [property: Description("The most entries to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit,
    [property: Description("Ways that you vouch for, each from a sector to a sector: over a rope, a pole, a monkey swing or a pushed block, or where a script moves Lara. unfollowed of the answer names the places where one may be missing.")] IReadOnlyList<PlayLinkArguments>? Links = null,
    [property: Description("Doors to take as open from the start, each by its room, index and fingerprint, its script id or its Lua name.")] IReadOnlyList<ObjectTarget>? OpenDoors = null,
    [property: Description("The flip groups whose flip map is on (rooms.list tells the group of a room): their flip rooms are read in place of the base rooms, with their triggers and objects. Without it every flip map is off.")] IReadOnlyList<int>? FlipMaps = null);
