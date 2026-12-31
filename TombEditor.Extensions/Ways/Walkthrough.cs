using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// How far Lara gets in a level from her start, and what she opens, uses and finds on the way.
/// </summary>
/// <remarks>
/// <para>
/// She gets on in steps. Step 0 is what she reaches from her start without opening anything. What she sets off in a step opens doors for the next one, so a door that opens in step 2 needs two rounds of switches, keys or
/// triggers before it. A number of a step is <see langword="null"/> for what does not happen.
/// </para>
/// <para>
/// She keeps a key when she uses it. Whether the level has enough of them, <see cref="Shortages"/> tells.
/// </para>
/// </remarks>
/// <param name="Revision">The revision of the level that was looked at (<see cref="IOpenLevel.Revision"/>).</param>
/// <param name="Start">The place where Lara starts.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record Walkthrough(long Revision, LevelPlace Start)
{
    /// <summary>Gets the highest number of a step in it.</summary>
    public int LastStep { get; init; }

    /// <summary>Gets the places that she gets to, those in flip rooms and on bridges too, in no certain order. A sector where she only falls through is none of them.</summary>
    public IReadOnlyList<ReachedPlace> Places { get; init; } = [];

    /// <summary>
    /// Gets the rooms in which one can stand or swim, in the order of the level. A room and its flip room are one record, with the id of the one that is there at the start, and what she reaches in either of them counts.
    /// </summary>
    public IReadOnlyList<WalkthroughRoom> Rooms { get; init; } = [];

    /// <summary>Gets the doors that stand in a doorway. Trapdoors are not listed, and the doors of a flip room only when its flip map is on at the start or comes on.</summary>
    public IReadOnlyList<WalkthroughDoor> Doors { get; init; } = [];

    /// <summary>Gets the holes for keys and puzzle items. Those of a flip room are listed only when its flip map is on at the start or comes on.</summary>
    public IReadOnlyList<WalkthroughLock> Locks { get; init; } = [];

    /// <summary>Gets the keys, the puzzle items and the other pickups. Those of a flip room are listed only when its flip map is on at the start or comes on.</summary>
    public IReadOnlyList<WalkthroughItem> Items { get; init; } = [];

    /// <summary>Gets the triggers that find a secret, always those of flip rooms too.</summary>
    public IReadOnlyList<WalkthroughTrigger> Secrets { get; init; } = [];

    /// <summary>Gets the triggers that end the level, always those of flip rooms too. It is enough when she gets to one of them.</summary>
    public IReadOnlyList<WalkthroughTrigger> Finishes { get; init; } = [];

    /// <summary>Gets the items of which the level has some, but fewer than holes that take them.</summary>
    public IReadOnlyList<WalkthroughShortage> Shortages { get; init; } = [];

    /// <summary>Gets whether it was given up because the level is too large. She can get farther then, and doors and holes that she did not get to have <see cref="WalkthroughProblem.NotJudged"/>.</summary>
    public bool IsCutShort { get; init; }

    /// <summary>Gets whether the flip maps of the level can be on in so many combinations that some were left out.</summary>
    public bool MissesFlipMaps { get; init; }
}

/// <summary>
/// A place that Lara gets to.
/// </summary>
/// <param name="Place">The place.</param>
/// <param name="Step">The first step in which she is there.</param>
[Experimental(ExperimentalTypes.Ways)]
public readonly record struct ReachedPlace(LevelPlace Place, int Step);

/// <summary>
/// How much of a room and its flip room Lara gets to.
/// </summary>
/// <param name="Id">The room, or its flip room when the flip map is on at the start.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughRoom(RoomId Id)
{
    /// <summary>Gets how many places it has where one can stand or swim. A sector that is open in the room and in its flip room counts once, and one that is open in only one of them counts too, whether the flip map comes on or not.</summary>
    public int PlaceCount { get; init; }

    /// <summary>Gets how many of them she gets to, in the room or in its flip room.</summary>
    public int ReachedCount { get; init; }

    /// <summary>Gets the step in which she first gets into the room or its flip room.</summary>
    public int? Step { get; init; }

    /// <summary>Gets whether portals join it to the room where she starts, whatever is in the way. The check "Playability" tells only of such rooms, and not of one that is all walls at the start.</summary>
    public bool IsJoined { get; init; }

    /// <summary>Gets whether she may get there all the same, by a way that cannot be judged. The check "Playability" leaves it out then.</summary>
    public bool IsDoubtful { get; init; }
}

/// <summary>
/// A trigger that ends the level or finds a secret.
/// </summary>
/// <param name="Trigger">The trigger.</param>
/// <param name="Place">The sector of it where she first sets it off, or its first sector.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughTrigger(ObjectId Trigger, LevelPlace Place)
{
    /// <summary>Gets the number of the secret, or <see langword="null"/> for the end of the level.</summary>
    public int? Number { get; init; }

    /// <summary>Gets the step in which she sets it off.</summary>
    public int? Step { get; init; }

    /// <summary>Gets whether she may set it off all the same, by a way that cannot be judged. The check "Playability" leaves it out then.</summary>
    public bool IsDoubtful { get; init; }
}

/// <summary>
/// An item of which the level has fewer than holes that take it.
/// </summary>
/// <param name="Item">The name of the item, as in <see cref="WalkthroughLock.Takes"/>.</param>
/// <param name="LockCount">How many holes take it.</param>
/// <param name="ItemCount">How many of it the level has, where two pieces make one.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughShortage(string Item, int LockCount, int ItemCount);

/// <summary>
/// What became of a walk through the level.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets what was found, or <see langword="null"/> when it was refused.</summary>
    public Walkthrough? Walkthrough { get; init; }
}
