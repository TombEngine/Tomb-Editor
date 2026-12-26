#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>A leg of a route: steps of one kind, in one direction, in one room.</summary>
/// <param name="Kind">How Lara moves.</param>
/// <param name="Side">The direction of the leg.</param>
/// <param name="From">The place the leg starts at.</param>
/// <param name="To">The place the leg ends at.</param>
/// <param name="Steps">The number of steps.</param>
/// <param name="Rise">The change of floor height over the leg.</param>
/// <param name="Gap">The gap of a jump.</param>
/// <param name="Jump">The outcome of a jump.</param>
public sealed record RouteLeg(
    [property: Description("How Lara moves on this leg: walk, crawl, climb, ladder, drop, jump, swim, enterWater or leaveWater.")] MoveKind Kind,
    [property: Description("The direction of the leg: north (+Z), east (+X), south (-Z), west (-X), or vertical through water.")] Side Side,
    [property: Description("The place the leg starts at.")] PlaceInfo From,
    [property: Description("The place the leg ends at.")] PlaceInfo To,
    [property: Description("The number of sectors the leg moves across (1 for a climb, a drop or a jump).")] int Steps,
    [property: Description("The change of floor height over the leg, in world units (256 per click); negative for down.")] int Rise,
    [property: Description("For a jump, the gap in sectors between the edges; otherwise null.")] float? Gap,
    [property: Description("For a jump, lands or needsGrab; otherwise null.")] JumpOutcome? Jump);

/// <summary>The answer of <c>space.route</c>.</summary>
/// <param name="Found">Whether there is a route.</param>
/// <param name="From">The place the route starts at.</param>
/// <param name="To">The place the route goes to.</param>
/// <param name="Legs">The legs of the route.</param>
/// <param name="LegsLeft">The legs left out.</param>
/// <param name="Steps">The number of steps of the route.</param>
/// <param name="Explored">The number of places the search reached.</param>
/// <param name="Exhausted">Whether the search stopped at its limit.</param>
/// <param name="Closest">The reached place nearest to the goal, when there is no route.</param>
/// <param name="ClosestDistance">The distance from that place to the goal.</param>
/// <param name="Limits">The limits the route was judged by.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record RouteAnswer(
    [property: Description("Whether Lara can get from the start to the goal by walking, crawling, climbing, ladders, safe drops, swimming and straight running jumps that land or grab, never a fall that hurts her. Monkey swings, ropes, poles, objects (doors, blocks, bridges) and flip maps are not considered.")] bool Found,
    [property: Description("The place the route starts at: the start sector, or the floor or water below it that Lara falls to.")] PlaceInfo From,
    [property: Description("The place the route goes to, found the same way.")] PlaceInfo To,
    [property: Description("The legs of the route in order, at most 100: steps of one kind and direction in one room are one leg.")] IReadOnlyList<RouteLeg> Legs,
    [property: Description("The number of legs after the first 100 that are left out.")] int LegsLeft,
    [property: Description("The number of steps (moves from one sector to the next) of the whole route.")] int Steps,
    [property: Description("The number of places the search reached.")] int Explored,
    [property: Description("Whether the search stopped at its limit of places before it could tell; the answer is then not final.")] bool Exhausted,
    [property: Description("When there is no route: the place Lara can reach that is nearest to the goal, where the way breaks off; otherwise null.")] PlaceInfo? Closest,
    [property: Description("The straight distance from that place to the goal, in world units; otherwise null.")] int? ClosestDistance,
    [property: Description("The movement limits the route was judged by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
