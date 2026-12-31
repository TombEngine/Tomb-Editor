using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// A door, and whether Lara gets it open.
/// </summary>
/// <param name="Id">The door.</param>
/// <param name="Place">The sector that it stands in.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughDoor(ObjectId Id, LevelPlace Place)
{
    /// <summary>Gets the first step in which it is open, or <see langword="null"/> when it stays shut.</summary>
    public int? Step { get; init; }

    /// <summary>Gets why it stays shut.</summary>
    public WalkthroughProblem Problem { get; init; }

    /// <summary>Gets the triggers that open it, whether she sets them off or not.</summary>
    public IReadOnlyList<WalkthroughOpener> Openers { get; init; } = [];

    /// <summary>Gets the name of the item that she lacks to open it, as in <see cref="WalkthroughLock.Takes"/>, or <see langword="null"/> when it is not for want of an item.</summary>
    public string? Needs { get; init; }

    /// <summary>Gets whether it is open when the level starts.</summary>
    public bool StartsOpen { get; init; }

    /// <summary>Gets whether she opens it herself, with her hands or a kick.</summary>
    public bool OpensByHand { get; init; }

    /// <summary>Gets whether it counts as open only because a script, an event set or a trigger of TRNG names it, of which it is not known whether it opens the door.</summary>
    public bool IsAssumed { get; init; }

    /// <summary>Gets whether it may open all the same, by a way that cannot be judged. The check "Playability" leaves it out then.</summary>
    public bool IsDoubtful { get; init; }
}

/// <summary>
/// A hole for a key or a puzzle item, and whether Lara uses it.
/// </summary>
/// <param name="Id">The hole.</param>
/// <param name="Place">The sector that it stands in.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughLock(ObjectId Id, LevelPlace Place)
{
    /// <summary>Gets the name of the item that it takes, such as <c>KEY_ITEM2</c> or <c>PUZZLE_ITEM1</c>, or <see langword="null"/> when that is not known. The names are those of the slots of TombEngine, also in the levels of other engines.</summary>
    public string? Takes { get; init; }

    /// <summary>Gets the items of the level that fit, also the pieces that make one (<see cref="Walkthrough.Items"/>).</summary>
    public IReadOnlyList<ObjectId> Items { get; init; } = [];

    /// <summary>Gets the triggers that she sets off when she uses it.</summary>
    public IReadOnlyList<WalkthroughOpener> Triggers { get; init; } = [];

    /// <summary>Gets the step in which she uses it.</summary>
    public int? Step { get; init; }

    /// <summary>Gets why she does not use it.</summary>
    public WalkthroughProblem Problem { get; init; }

    /// <summary>Gets whether she may use it all the same, by a way that cannot be judged. The check "Playability" leaves it out then.</summary>
    public bool IsDoubtful { get; init; }
}

/// <summary>
/// A trigger that opens a door or belongs to a hole.
/// </summary>
/// <param name="Trigger">The trigger.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughOpener(ObjectId Trigger)
{
    /// <summary>Gets the switch, the hole (<see cref="Walkthrough.Locks"/>) or the pickup that the trigger waits for, or <see langword="null"/> when she only has to get to it.</summary>
    public ObjectId? Device { get; init; }

    /// <summary>Gets how many sectors it has that can set it off.</summary>
    public int SectorCount { get; init; }

    /// <summary>Gets how many of them she gets to.</summary>
    public int ReachedCount { get; init; }

    /// <summary>Gets the step in which it is first set off.</summary>
    public int? Step { get; init; }

    /// <summary>Gets whether it is a trigger of TRNG that only counts as opening the door, because it is not known what it does with it.</summary>
    public bool IsAssumed { get; init; }
}

/// <summary>
/// A key, a puzzle item or another pickup, and whether Lara gets it.
/// </summary>
/// <param name="Id">The object.</param>
/// <param name="Place">The sector that it lies in, with the height of the bridge or the trapdoor when it lies on one.</param>
/// <param name="Kind">What it is.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughItem(ObjectId Id, LevelPlace Place, WalkthroughItemKind Kind)
{
    /// <summary>Gets the name of a key, a puzzle item or a piece of one, such as <c>KEY_ITEM2</c> or <c>PUZZLE_ITEM1_COMBO1</c>, or <see langword="null"/> for another pickup.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the step in which she picks it up.</summary>
    public int? Step { get; init; }

    /// <summary>Gets whether a trigger has to show it before she can pick it up.</summary>
    public bool StartsHidden { get; init; }

    /// <summary>Gets whether a wad of the level has it. The game does not have it otherwise.</summary>
    public bool IsInWads { get; init; } = true;

    /// <summary>Gets whether she may get it all the same, from an enemy, a script or by a way that cannot be judged. The check "Playability" leaves it out then.</summary>
    public bool IsDoubtful { get; init; }
}

/// <summary>
/// What an item is.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum WalkthroughItemKind
{
    /// <summary>Ammunition, a medipack, a weapon or another thing that no hole takes.</summary>
    Pickup,

    /// <summary>A key or a piece of one.</summary>
    Key,

    /// <summary>A puzzle item or a piece of one.</summary>
    PuzzleItem
}

/// <summary>
/// Why a door stays shut or a hole is not used. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum WalkthroughProblem
{
    /// <summary>Nothing: the door opens, or the hole is used.</summary>
    None,

    /// <summary>No trigger opens the door or belongs to the hole.</summary>
    NoTrigger,

    /// <summary>She does not get to a sector of the triggers.</summary>
    TriggerNotReached,

    /// <summary>The level does not have the item.</summary>
    ItemNotInLevel,

    /// <summary>The level has the item, but she does not get it before.</summary>
    ItemNotReached,

    /// <summary>The triggers that she sets off do not have all code bits together.</summary>
    CodeBitsMissing,

    /// <summary>No wad of the level has the object, so the game does not have it. A door that is not there is in nobody's way.</summary>
    NotInWads,

    /// <summary>No wad of the level has the switch, the hole or the pickup that the trigger waits for.</summary>
    DeviceNotInWads,

    /// <summary>It cannot be told: the level is too large (<see cref="Walkthrough.IsCutShort"/>), or it is not known which item the hole takes.</summary>
    NotJudged
}
