using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// What a walk through the level takes for granted beside what is in the level (<see cref="ILaraWays.WalkThroughAsync"/>).
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public sealed record WalkthroughOptions
{
    /// <summary>Gets the doors and trapdoors that count as open from the start. Another moveable has no effect.</summary>
    public IReadOnlyList<ObjectId> OpenDoors { get; init; } = [];

    /// <summary>Gets ways that Lara has beside those that are found, such as over a block that she pushes or with a script that moves her.</summary>
    public IReadOnlyList<WalkthroughLink> Links { get; init; } = [];

    /// <summary>
    /// Gets the flip maps that are on at the start, by the numbers of <see cref="LevelRoom.FlipMap"/>. A number that no room has has no effect. They are on as after a trigger with all code bits, so a trigger with the same
    /// number can turn them off. TR1, TR2 and TR3 turn all rooms at once, and so does TRX when its level does not turn them by their numbers: the number of any room stands for those of all rooms there.
    /// </summary>
    public IReadOnlyList<int> FlipMapsOn { get; init; } = [];
}

/// <summary>
/// A way of Lara from one sector to another. The way back is another link.
/// </summary>
/// <param name="From">The sector where it begins. Either the room or its flip room can be named. It is the floor that counts, or where she falls to through an opening, and not a bridge over it.</param>
/// <param name="To">The sector where it ends, in the same way.</param>
[Experimental(ExperimentalTypes.Ways)]
public readonly record struct WalkthroughLink(LevelPlace From, LevelPlace To);
