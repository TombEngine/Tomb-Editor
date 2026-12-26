#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>The answer of <c>space.jump</c>.</summary>
/// <param name="From">The place Lara jumps from.</param>
/// <param name="To">The sector asked as the target.</param>
/// <param name="Reaches">The place in the target sector the jump comes to.</param>
/// <param name="Outcome">Whether she lands, needs a grab or cannot reach it.</param>
/// <param name="Obstacle">What keeps her from it.</param>
/// <param name="Gap">The gap.</param>
/// <param name="GapMargin">The spare gap.</param>
/// <param name="Rise">The rise of the target.</param>
/// <param name="RiseMargin">The spare rise.</param>
/// <param name="Hurts">Whether the landing hurts.</param>
/// <param name="BlockedAt">Where the jump is stopped.</param>
/// <param name="AtMost">Whether the measured animations of Lara get her there, for a target that is too far or too high for the limits.</param>
/// <param name="Slides">Whether she slides on the target.</param>
/// <param name="Notes">What the engine does at the target that the outcome does not say.</param>
/// <param name="Basis">What the reach is based on.</param>
/// <param name="Limits">The limits the jump was judged by.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record JumpAnswer(
    [property: Description("The place Lara takes off from.")] PlaceInfo From,
    [property: Description("The target sector that was asked.")] SectorAddress To,
    [property: Description("The place in the target sector that the jump comes to (it can be the floor or water below the sector, or a ledge in another room over it); null when the jump is stopped before it.")] PlaceInfo? Reaches,
    [property: Description("lands (on her feet, or into water), needsGrab (she reaches it only by grabbing its edge and pulling up), or cannotReach.")] JumpOutcome Outcome,
    [property: Description("What keeps her from the target: none, wall, obstacle (a floor in between higher than the take-off), lowCeiling (no room for her, or she hits the ceiling as she rises and falls short), tooFar, tooHigh, noEdge (the floor meets the target at the same height, as at the top of a slope, so there is no wall below the edge to hang from and she lands short), inWater (she cannot jump from water) or slope (the take-off is a slope she slides on, and the jump goes up it).")] JumpObstacle Obstacle,
    [property: Description("The gap in sectors between the edge she leaves and the edge she reaches, along the straight line between the middles of the two sectors (the number of empty sectors between them for a straight jump).")] float Gap,
    [property: Description("How many more sectors the gap could be for the same outcome: for lands up to the landing gap (the grab gap for a jump into water), for needsGrab and cannotReach up to the grab gap (negative when too far).")] float GapMargin,
    [property: Description("How much higher the floor (or water surface) of the target is than the take-off, at the edges, in world units (256 per click); negative when lower.")] int Rise,
    [property: Description("How much higher the target could be for the same outcome, in world units: for lands up to the landing rise, otherwise up to the grab rise (negative when too high).")] int RiseMargin,
    [property: Description("Whether the landing is a longer fall than Lara takes without harm.")] bool Hurts,
    [property: Description("The sector where a wall, an obstacle or a low ceiling stops the jump or cuts it short (the lowest ceiling over it); otherwise null.")] PlaceInfo? BlockedAt,
    [property: Description("For tooFar and tooHigh: whether Lara's animations get her there at the very most, from the edge and under a high ceiling (jumps of rules.get). When true, only the limits below say no, which are rules of thumb: rules.set-movement changes them. Null for the other answers.")] bool? AtMost,
    [property: Description("Whether the target is a slope that she slides on: she does not stay there, whatever the outcome says.")] bool Slides,
    [property: Description("What the engine does at the target that the outcome does not say: a slope that she slides off, or an edge that she cannot hold. Empty without one.")] IReadOnlyList<string> Notes,
    [property: Description("What the reach is based on.")] string Basis,
    [property: Description("The movement limits the jump was judged by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
