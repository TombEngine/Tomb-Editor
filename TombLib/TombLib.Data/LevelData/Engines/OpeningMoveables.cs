#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>
/// The moveables of an engine whose way of moving is known before the level runs: doors, trapdoors and drawbridges that open with an animation of their own, doors that an engine raises, and
/// boulders that roll the way they are turned.
/// </summary>
public sealed record OpeningMoveables
{
    /// <summary>Gets the states that the game asks for to open a moveable, by its slot. The way it opens is in the animations that lead to them.</summary>
    public required IReadOnlyDictionary<uint, IReadOnlyList<ushort>> OpenStates { get; init; }

    /// <summary>
    /// Gets the slots of the doors that no part of the game asks for a state. When Lara opens one, it becomes active, and its first animation opens it.
    /// </summary>
    public required IReadOnlySet<uint> OpenedByFirstAnimation { get; init; }

    /// <summary>Gets the slots of the doors that the game raises straight up when their OCB is <see cref="RaisedOcb"/>, whatever their animations are.</summary>
    public required IReadOnlySet<uint> RaisedByOcb { get; init; }

    /// <summary>Gets the boulders that roll in the direction they are turned to, by their slot, and what stops them.</summary>
    public required IReadOnlyDictionary<uint, Boulder> Rolling { get; init; }

    /// <summary>Gets the balls that roll where the floor leads them, or <see langword="null"/> when the engine has none.</summary>
    public required FloorBalls? FloorBalls { get; init; }

    /// <summary>
    /// Gets the slots of the objects that a ball lies on or runs against: bridges, closed trapdoors, floors that fall, platforms, and the blocks that raise the floor they stand on.
    /// </summary>
    public required IReadOnlySet<uint> FloorObjects { get; init; }

    /// <summary>The OCB of a door that is raised by a cog wheel or a pulley.</summary>
    public const short RaisedOcb = 1;

    /// <summary>Tells whether a slot opens or rolls in a way that is known.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public bool Contains(uint slot)
        => OpenStates.ContainsKey(slot) || OpenedByFirstAnimation.Contains(slot) || IsBall(slot);

    /// <summary>Tells whether a slot is a ball or a boulder that rolls over the floor.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public bool IsBall(uint slot)
        => Rolling.ContainsKey(slot) || FloorBalls?.Slots.Contains(slot) == true;
}

/// <summary>The balls that roll where the floor leads them, whichever way they are turned, and what they look at (<see cref="Analysis.BallStart"/>).</summary>
/// <param name="Slots">The slots.</param>
/// <param name="FarProbe">How far from its middle a ball looks for a wall, in world units.</param>
/// <param name="FeelCeilings">Whether a low ceiling stops a ball.</param>
public sealed record FloorBalls(IReadOnlySet<uint> Slots, float FarProbe, bool FeelCeilings);
