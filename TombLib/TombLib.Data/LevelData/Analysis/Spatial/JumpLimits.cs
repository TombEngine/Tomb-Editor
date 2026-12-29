#nullable enable

using System;
using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// How long a gap a running jump of Lara crosses by the limits of a level, for each height of the far side: the higher it is, the shorter the gap must be.
/// </summary>
/// <remarks>
/// The gaps of a <see cref="MovementProfile"/> are those onto a floor or an edge that is <see cref="ReferenceRise"/> higher than the take-off. For another height the flight of
/// <see cref="LaraJump.Running"/> says how much shorter or longer the gap can be. So with the start values Lara crosses three sectors up to an edge one click higher, but not to one that is two clicks
/// higher, and a floor that lies far below may be farther away.
/// </remarks>
/// <param name="profile">The movement limits of the level.</param>
public sealed class JumpLimits(MovementProfile profile)
{
    /// <summary>The height above the take-off, in world units, for which the gaps of a profile are meant.</summary>
    public const int ReferenceRise = Level.FullClickHeight;

    /// <summary>
    /// How much higher than the take-off the ceiling of a monkey swing may be for Lara to catch it in a running jump, in world units. By the numbers of the jump her head gets up to six clicks, but with a few units to spare
    /// only.
    /// </summary>
    public const int SwingRise = 5 * Level.FullClickHeight;

    private static readonly float s_landing = LaraJump.Running.LongestGap(ReferenceRise, grab: false)!.Value;
    private static readonly float s_grab = LaraJump.Running.LongestGap(ReferenceRise, grab: true)!.Value;

    private readonly Dictionary<int, (float? Landing, float? Grab, float? Swing)> _flights = [];

    /// <summary>Gets the longest gap to any floor that Lara jumps to without harm: to the lowest one.</summary>
    public float Longest
        => Math.Max(profile.LandingGap, Reach(-profile.SafeDropHeight) ?? profile.GrabGap);

    /// <summary>Gets the longest gap that she clears and lands on her feet.</summary>
    /// <param name="rise">How much higher the far floor is than the take-off, in world units.</param>
    /// <returns>The gap in sectors, or <see langword="null"/> when she lands on no floor of this height.</returns>
    public float? Landing(float rise)
        => rise <= profile.JumpLandingRise && FlightTo(rise).Landing is { } gap ? profile.LandingGap + gap - s_landing : null;

    /// <summary>Gets the longest gap that she clears when she grabs the far edge.</summary>
    /// <param name="rise">How much higher the far edge is than the take-off, in world units.</param>
    /// <returns>The gap in sectors, or <see langword="null"/> when she grabs no edge of this height: it is too high, or so low that she falls too fast to grab it.</returns>
    public float? Grab(float rise)
        => rise <= profile.JumpGrabRise && FlightTo(rise).Grab is { } gap ? profile.GrabGap + gap - s_grab : null;

    /// <summary>Gets the longest gap that she clears when she catches a monkey swing.</summary>
    /// <param name="rise">How much higher the ceiling with the swing is than the take-off, in world units.</param>
    /// <returns>The gap in sectors, or <see langword="null"/> when she does not get to a ceiling of this height.</returns>
    public float? Swing(float rise)
        => rise <= SwingRise && FlightTo(rise).Swing is { } gap ? profile.GrabGap + gap - s_grab : null;

    /// <summary>
    /// Gets the longest gap to a floor that she reaches in any way: to one that is too low to grab its edge she jumps as far as she can and falls onto it.
    /// </summary>
    /// <param name="rise">How much higher the far floor is than the take-off, in world units.</param>
    /// <returns>The gap in sectors, or <see langword="null"/> when she reaches no floor of this height.</returns>
    public float? Reach(float rise)
        => Grab(rise) ?? (rise < 0.0f && FlightTo(rise).Landing is { } gap ? profile.GrabGap + gap - s_grab : Landing(rise));

    private (float? Landing, float? Grab, float? Swing) FlightTo(float rise)
    {
        int height = (int)MathF.Ceiling(rise);

        if (!_flights.TryGetValue(height, out (float?, float?, float?) gaps))
            _flights[height] = gaps = (LaraJump.Running.LongestGap(height, grab: false), LaraJump.Running.LongestGap(height, grab: true), LaraJump.Running.LongestGapToSwing(height));

        return gaps;
    }
}
