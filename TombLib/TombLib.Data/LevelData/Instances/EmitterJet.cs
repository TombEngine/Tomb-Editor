#nullable enable

using System.Numerics;

namespace TombLib.LevelData;

/// <summary>How an emitter blows out a jet. The times are in ticks of the game, 30 in a second.</summary>
/// <param name="Direction">The direction, one unit long.</param>
/// <param name="ShortestBurst">The least time that the jet blows.</param>
/// <param name="LongestBurst">The most time that the jet blows.</param>
/// <param name="ShortestPause">The least time between two bursts.</param>
/// <param name="LongestPause">The most time between two bursts, which is 0 for a jet that never stops.</param>
public readonly record struct EmitterJet(Vector3 Direction, int ShortestBurst, int LongestBurst, int ShortestPause, int LongestPause)
{
    /// <summary>Gets a value indicating whether the jet never stops.</summary>
    public bool IsSteady
        => LongestPause == 0;

    /// <summary>Makes a jet that never stops.</summary>
    /// <param name="direction">The direction, one unit long.</param>
    public static EmitterJet Steady(Vector3 direction)
        => new(direction, 0, 0, 0, 0);
}
