#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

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

/// <summary>The arguments of <c>level.playability</c>: the filters and the page.</summary>
/// <param name="Kinds">Only entries of these kinds, or <see langword="null"/> for every kind but sectors.</param>
/// <param name="Reached">Only entries that Lara reaches (<see langword="true"/>) or does not (<see langword="false"/>), or <see langword="null"/> for both.</param>
/// <param name="Room">Only entries in the room of this slot, or <see langword="null"/> for every room.</param>
/// <param name="Offset">How many matching entries to skip.</param>
/// <param name="Limit">The most entries to answer.</param>
public sealed record PlayabilityArguments(
    [property: Description("Only entries of these kinds: lock (key and puzzle holes), door, finish (finish triggers), keyItem, puzzleItem, pickup, secret, room, sector (every sector Lara can stand or swim in; many, so ask for them with a room). Without it every kind but sector.")] IReadOnlyList<PlayEntryKind>? Kinds = null,
    [property: Description("Only entries that Lara reaches, opens or uses (true), or only those she does not (false). Without it both.")] bool? Reached = null,
    [property: Description("Only entries in the room of this slot, as rooms.list numbers them. A flip room is refused: the check reads the level with every flip map off. Without it every room.")] int? Room = null,
    [property: Description("How many matching entries to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its entries.")] int Offset = 0,
    [property: Description("The most entries to answer, from 1 to 200; 50 by default.")] int Limit = PlayabilityArguments.DefaultLimit)
{
    /// <summary>The number of entries that an answer holds when the arguments do not say.</summary>
    public const int DefaultLimit = 50;

    /// <summary>The most entries that one answer holds.</summary>
    public const int MaxLimit = 200;
}
