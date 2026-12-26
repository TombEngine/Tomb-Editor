#nullable enable

using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>What moves Lara at an <see cref="UnfollowedWay"/>.</summary>
public enum UnfollowedWayKind
{
    /// <summary>A rope that she swings on.</summary>
    Rope,

    /// <summary>A pole that she climbs.</summary>
    Pole,

    /// <summary>A tight rope that she walks on.</summary>
    TightRope,

    /// <summary>A ceiling that she swings along.</summary>
    MonkeySwing
}

/// <summary>A place that Lara gets to and from which she may get further in a way that the check does not follow.</summary>
/// <param name="Kind">What is there.</param>
/// <param name="Place">The sector of the rope or the pole, or the first sector of the monkey swing that Lara gets to.</param>
/// <param name="Sectors">The number of sectors that belong to it: those of a monkey swing that hang together, otherwise 1.</param>
public sealed record UnfollowedWay(UnfollowedWayKind Kind, RoomCell Place, int Sectors);
