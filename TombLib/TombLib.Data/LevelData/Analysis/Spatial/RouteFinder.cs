#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>One step of a route: a move, with the jump that makes it when it is a jump.</summary>
/// <param name="Move">The move.</param>
/// <param name="Jump">The jump, for a move of <see cref="MoveKind.Jump"/>; otherwise <see langword="null"/>.</param>
public sealed record RouteStep(Move Move, JumpResult? Jump);

/// <summary>The answer of a route search.</summary>
/// <param name="Start">The place the route starts from: the start sector, or the floor or water below it that Lara falls to.</param>
/// <param name="Goal">The place the route goes to, found the same way.</param>
/// <param name="Found">Whether Lara can get from the start to the goal.</param>
/// <param name="Steps">The steps of the route, in order; empty when there is none or when the start is the goal.</param>
/// <param name="Explored">The number of places the search reached.</param>
/// <param name="Exhausted">Whether the search stopped at its limit of places before it could tell.</param>
/// <param name="Closest">When there is no route, the reached place nearest to the goal; otherwise <see langword="null"/>.</param>
/// <param name="ClosestDistance">The straight distance from that place to the goal, in world units.</param>
public sealed record RouteResult(
    RoomCell Start,
    RoomCell Goal,
    bool Found,
    IReadOnlyList<RouteStep> Steps,
    int Explored,
    bool Exhausted,
    RoomCell? Closest,
    float ClosestDistance);

/// <summary>
/// Finds the easiest route for Lara between two places of a level by the movement rules: walking, crawling, climbing, ladders, safe drops, swimming and
/// running jumps in every direction that land or grab (<see cref="JumpReach"/>), never a jump or fall that hurts her.
/// </summary>
/// <remarks>
/// The search is a shortest path over the places, where a step costs more for the harder moves (a climb more than a walk, a jump more the longer it is), so
/// the route prefers walking. It reads the level as it is and stops after a number of places, which keeps one search bounded on a large level.
/// </remarks>
/// <param name="rules">The movement rules, with the space of the level and the profile.</param>
public sealed class RouteFinder(MovementRules rules)
{
    // A jump falls from its highest point.
    private static readonly int s_survivedJump = MovementRules.SurvivedFall - LaraJump.Running.Rise;

    private readonly VectorInt2[] _jumpTargets = [.. TargetsWithin(rules.Jumps.Longest)];

    /// <summary>
    /// The number of places a search reaches at most by default: more than the places of a large level, and a search that runs on the editor thread
    /// still ends within about a second when the goal cannot be reached.
    /// </summary>
    public const int DefaultMaxPlaces = 50_000;

    /// <summary>Finds a route between two sectors.</summary>
    /// <param name="start">The sector Lara starts in.</param>
    /// <param name="goal">The sector she should get to.</param>
    /// <param name="maxPlaces">The number of places the search reaches at most.</param>
    /// <param name="cancellation">Stops the search.</param>
    /// <returns>The route, or what the search reached.</returns>
    /// <exception cref="OperationCanceledException">The search was stopped.</exception>
    public RouteResult Find(RoomCell start, RoomCell goal, int maxPlaces = DefaultMaxPlaces, CancellationToken cancellation = default)
    {
        LevelSpace space = rules.Space;
        RoomCell from = space.Settle(start);
        RoomCell to = space.Settle(goal);
        Vector3 target = Center(to);

        var cost = new Dictionary<RoomCell, float> { [from] = 0.0f };
        var cameBy = new Dictionary<RoomCell, RouteStep>();
        var queue = new PriorityQueue<RoomCell, float>();
        var done = new HashSet<RoomCell>();
        RoomCell closest = from;
        float closestDistance = Vector3.Distance(Center(from), target);

        queue.Enqueue(from, 0.0f);

        while (queue.TryDequeue(out RoomCell place, out float placeCost))
        {
            cancellation.ThrowIfCancellationRequested();

            if (!done.Add(place))
                continue;

            if (place == to)
                return new RouteResult(from, to, true, Trace(cameBy, from, to), done.Count, false, null, 0.0f);

            float distance = Vector3.Distance(Center(place), target);

            if (distance < closestDistance)
            {
                closest = place;
                closestDistance = distance;
            }

            if (done.Count >= maxPlaces)
                return new RouteResult(from, to, false, [], done.Count, true, closest, closestDistance);

            foreach (RouteStep step in StepsFrom(place))
            {
                if (step.Move.To is not { } next || done.Contains(next))
                    continue;

                float nextCost = placeCost + CostOf(step);

                if (cost.TryGetValue(next, out float known) && known <= nextCost)
                    continue;

                cost[next] = nextCost;
                cameBy[next] = step;
                queue.Enqueue(next, nextCost);
            }
        }

        return new RouteResult(from, to, false, [], done.Count, false, closest, closestDistance);
    }

    /// <summary>
    /// Gets the steps that Lara can take from a place by the rules of the search: the moves of <see cref="MovesFrom"/> and the jumps of <see cref="JumpsFrom"/>.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <returns>The steps, each with the place it gets to.</returns>
    public IEnumerable<RouteStep> StepsFrom(RoomCell place)
        => MovesFrom(place).Concat(JumpsFrom(place, static _ => true));

    /// <summary>Gets the moves that Lara can make from a place without a jump: across the sides of its sector, and up and down through water.</summary>
    /// <param name="place">The place.</param>
    /// <param name="withHurtingFalls">Whether to give the falls too that hurt her but that she survives (<see cref="MovementRules.SurvivedFall"/>), as moves of <see cref="MoveKind.Fall"/>.</param>
    /// <returns>The moves, each with the place it gets to.</returns>
    public IEnumerable<RouteStep> MovesFrom(RoomCell place, bool withHurtingFalls = false)
    {
        foreach (Direction direction in LevelSpace.AxisDirections)
        {
            foreach (Move move in rules.MovesToward(place, direction))
            {
                if (move.Kind.IsPassable() || withHurtingFalls && move.Kind == MoveKind.Fall && -move.Rise <= MovementRules.SurvivedFall)
                    yield return new RouteStep(move, null);
            }
        }

        foreach (Move move in rules.VerticalMoves(place))
            yield return new RouteStep(move, null);
    }

    /// <summary>Gets the running jumps from a place, in every direction, that land or grab without hurting Lara.</summary>
    /// <param name="place">The place.</param>
    /// <param name="isWanted">Tells whether a jump to a world sector is of interest; the others are not judged, which takes most of the time.</param>
    /// <param name="withHurtingFalls">Whether to give the jumps too that end in a fall that hurts her but that she survives.</param>
    /// <returns>The jumps, each with the place it gets to.</returns>
    public IEnumerable<RouteStep> JumpsFrom(RoomCell place, Func<VectorInt2, bool> isWanted, bool withHurtingFalls = false)
    {
        if (place.IsWater)
            yield break;

        VectorInt2 from = place.WorldSector;

        foreach (VectorInt2 offset in _jumpTargets)
        {
            if (!isWanted(from + offset))
                continue;

            foreach (JumpResult jump in JumpReach.JudgeEach(rules, place, from + offset))
            {
                if (jump is { Outcome: not JumpOutcome.CannotReach, Target: { } landing } && !MovementRules.IsDeadly(landing) && (!jump.Hurts || withHurtingFalls && -jump.Rise <= s_survivedJump))
                    yield return new RouteStep(new Move(place, landing, Direction.None, MoveKind.Jump, jump.Rise, 0.0f), jump);
            }
        }
    }

    // The sectors around a take-off that a jump can get to by its gap, the near ones first. The sectors beside the take-off are walked to.
    private static IEnumerable<VectorInt2> TargetsWithin(float longestGap)
    {
        int farthest = (int)MathF.Ceiling(longestGap) + 1;

        return from x in Enumerable.Range(-farthest, 2 * farthest + 1)
               from z in Enumerable.Range(-farthest, 2 * farthest + 1)
               where Math.Abs(x) + Math.Abs(z) > 1
               let offset = new VectorInt2(x, z)
               where JumpReach.GapOf(offset) <= longestGap
               orderby x * x + z * z
               select offset;
    }

    private static float CostOf(RouteStep step) => step.Move.Kind switch
    {
        MoveKind.Walk => 1.0f,
        MoveKind.Crawl or MoveKind.Swim or MoveKind.EnterWater or MoveKind.Drop => 2.0f,
        MoveKind.Climb or MoveKind.LeaveWater => 3.0f,
        MoveKind.Ladder => 3.0f + MathF.Abs(step.Move.Rise) / Level.SectorSizeUnit,
        MoveKind.Jump => 3.0f + 1.5f * (step.Jump?.Gap ?? 0.0f) + (step.Jump?.Outcome == JumpOutcome.NeedsGrab ? 2.0f : 0.0f),
        _ => 1.0f
    };

    private static IReadOnlyList<RouteStep> Trace(Dictionary<RoomCell, RouteStep> cameBy, RoomCell from, RoomCell to)
    {
        var steps = new List<RouteStep>();

        for (RoomCell place = to; place != from; place = cameBy[place].Move.From)
            steps.Add(cameBy[place]);

        steps.Reverse();
        return steps;
    }

    private static Vector3 Center(RoomCell place)
    {
        VectorInt2 sector = place.WorldSector;

        return new Vector3((sector.X + 0.5f) * Level.SectorSizeUnit, place.FloorAt(0.5f, 0.5f), (sector.Y + 0.5f) * Level.SectorSizeUnit);
    }
}
