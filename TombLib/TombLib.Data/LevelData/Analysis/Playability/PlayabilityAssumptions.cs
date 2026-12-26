#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>A way that Lara has although the check does not follow it: a rope, a pole, a monkey swing, a pushed block, a script that moves her.</summary>
/// <param name="From">The place where the way starts.</param>
/// <param name="To">The place where it ends. The way back is another link.</param>
public sealed record PlayLink(RoomCell From, RoomCell To);

/// <summary>What the check takes for granted because the caller vouches for it (<see cref="PlayabilityAnalysis"/>).</summary>
public sealed record PlayabilityAssumptions
{
    /// <summary>Gets the assumptions of a check that takes nothing for granted.</summary>
    public static PlayabilityAssumptions None { get; } = new();

    /// <summary>Gets the ways that Lara has beside those that the check finds.</summary>
    public IReadOnlyList<PlayLink> Links { get; init; } = [];

    /// <summary>Gets the doors that are open from the start.</summary>
    public IReadOnlyList<MoveableInstance> OpenDoors { get; init; } = [];

    /// <summary>Gets the flip maps that are on: the flip rooms of these groups are read in place of their base rooms, with their triggers and objects.</summary>
    public IReadOnlySet<int> FlipMapsOn { get; init; } = new HashSet<int>();
}
