#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Tells where an enemy gets to by the pathfinding data, with the tests that the engines make for each step from one box to the next (TRX <c>Box_SearchLOT</c>, tomb4 and tomb5 <c>SearchLOT</c>,
/// TombEngine <c>CanExpandToBox</c>): the zone, the step up and the drop, jumps, monkey swings and the overlaps for amphibious enemies.
/// </summary>
/// <remarks>
/// The engines search from the target back to the enemy, so an overlap of a box lets an enemy step into that box from the other one. An enemy with limits of its own for water has the limits of the
/// box it steps out of. An enemy that lives in water stays there. A way around the boxes that can be blocked (<see cref="PathfindingBox.Blockable"/>) comes first, and a way through them says so:
/// from TR3 on the engines block them when the level starts, until a door or another object opens them; in TR1 and TR2 they are open until something closes them.
/// <para>
/// Each call reads the flip rooms and the sizes of the rooms of the places from the level itself, so it belongs on the thread that changes the level, or where nothing can change it meanwhile.
/// </para>
/// </remarks>
public static class EnemyReach
{
    /// <summary>Gets the box, the zone and the floor of a place for an enemy.</summary>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="limits">The limits of the enemy, from <see cref="EnemyRules.Movements"/> of the engine of the level.</param>
    /// <param name="flipped">Whether the flip maps are on: a base room with a flip room is read as its flip room, a flip room as its base room while they are off.</param>
    /// <param name="place">The place.</param>
    /// <returns>The place with its box, zone and floor.</returns>
    /// <exception cref="ArgumentException">No enemy of the engine searches a zone of the limits.</exception>
    public static EnemyReachEnd Locate(PathfindingPreview preview, EnemyLimits limits, bool flipped, EnemyPlace place)
        => Locate(new Search(preview, limits, flipped), place);

    /// <summary>Tells whether an enemy at one place gets to another, and over which boxes. The way goes through as few boxes that can be blocked as possible.</summary>
    /// <remarks>
    /// For an enemy with limits of its own in water (<see cref="EnemyLimits.InWater"/>) the answer is whether it can be there at some time, when it goes in stages: one search of the engine, for the way
    /// to Lara for example, takes the limits that the enemy has at that moment for the whole way and can find none.
    /// </remarks>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="limits">The limits of the enemy, from <see cref="EnemyRules.Movements"/> of the engine of the level.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="from">The place of the enemy.</param>
    /// <param name="to">The place it should reach.</param>
    /// <returns>What was found, with the boxes of the way when there is one.</returns>
    /// <exception cref="ArgumentException">No enemy of the engine searches a zone of the limits.</exception>
    public static EnemyReachResult Find(PathfindingPreview preview, EnemyLimits limits, bool flipped, EnemyPlace from, EnemyPlace to)
    {
        var search = new Search(preview, limits, flipped);
        EnemyReachEnd start = Locate(search, from);
        EnemyReachEnd goal = Locate(search, to);

        if (preview.BoxLimitReached)
            return EnemyReachResult.Without(EnemyReachOutcome.BoxLimitReached, start, goal);

        if (start.Box == PathfindingData.NoBox)
            return EnemyReachResult.Without(EnemyReachOutcome.StartInNoBox, start, goal);

        if (goal.Box == PathfindingData.NoBox)
            return EnemyReachResult.Without(EnemyReachOutcome.GoalInNoBox, start, goal);

        Dictionary<int, Arrival> arrivals = search.Run(start.Box, goal.Box);

        if (arrivals.TryGetValue(goal.Box, out Arrival arrival))
        {
            EnemyReachOutcome outcome = arrival.ThroughBlockable ? EnemyReachOutcome.ReachableThroughBlockable : EnemyReachOutcome.Reachable;
            return new EnemyReachResult(outcome, start, goal, search.StepsTo(goal.Box, arrivals));
        }

        // The limits of an enemy that also swims change on the way, and with them the zone, so the zones of the two places do not settle it.
        bool isOtherZone = !limits.SearchesEveryBox && limits.InWater is null && start.Zone != goal.Zone;
        return EnemyReachResult.Without(isOtherZone ? EnemyReachOutcome.OtherZone : EnemyReachOutcome.NotConnected, start, goal);
    }

    /// <summary>Gets every box that an enemy gets to from its place, at some time and in stages (<see cref="Find"/>).</summary>
    /// <remarks>
    /// Where <see cref="PathfindingPreview.OverlapLimitReached"/> says so, overlaps are missing, and with them ways, as in the game; <see cref="PathfindingPreview.BoxLimitReached"/> leaves no way at
    /// all. An enemy that flies gets to boxes in water here, because the engines search over them and it can fly above an open pool; they keep it above the surface, so it does not get through a
    /// flooded tunnel.
    /// </remarks>
    /// <param name="preview">The pathfinding data.</param>
    /// <param name="limits">The limits of the enemy, from <see cref="EnemyRules.Movements"/> of the engine of the level.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <param name="from">The place of the enemy.</param>
    /// <returns>The boxes, with a mark on those that the enemy only gets to through a box that can be blocked.</returns>
    /// <exception cref="ArgumentException">No enemy of the engine searches a zone of the limits.</exception>
    public static EnemyReachArea FindAll(PathfindingPreview preview, EnemyLimits limits, bool flipped, EnemyPlace from)
    {
        var search = new Search(preview, limits, flipped);
        EnemyReachEnd start = Locate(search, from);
        var access = new EnemyBoxAccess[preview.Data.Boxes.Count];

        if (start.Box != PathfindingData.NoBox && !preview.BoxLimitReached)
        {
            foreach ((int box, Arrival arrival) in search.Run(start.Box, goal: null))
                access[box] = arrival.ThroughBlockable ? EnemyBoxAccess.ThroughBlockable : EnemyBoxAccess.Free;
        }

        return new EnemyReachArea(start, access);
    }

    private static EnemyReachEnd Locate(Search search, EnemyPlace place)
    {
        PathfindingPreview preview = search.Preview;
        Room room = PathfindingPreview.RoomIn(place.Room, search.Flipped);
        int box = preview.BoxAt(room, place.X, place.Z);

        // At the box limit no box is marked for the flipped state, though the boxes are there.
        if (box == PathfindingData.NoBox || !preview.BoxLimitReached && !preview.Exists(box, search.Flipped))
            return new EnemyReachEnd(room, place.X, place.Z, PathfindingData.NoBox, null, null);

        return new EnemyReachEnd(room, place.X, place.Z, box, preview.ZoneOf(search.LimitsIn(box).Zone, search.Flipped, box), search.FloorOf(box));
    }

    // How the enemy came into a box: over which overlap, or none for the box where it starts.
    private readonly record struct Arrival(PathfindingOverlap? Overlap, bool ThroughBlockable);

    // The search for one enemy in one flip state.
    private sealed class Search
    {
        private readonly EnemyLimits _limits;
        private readonly bool _readsOverlapFlags;

        public Search(PathfindingPreview preview, EnemyLimits limits, bool flipped)
        {
            RequireZone(preview, limits);

            if (limits.InWater is not null)
                RequireZone(preview, limits.InWater);

            Preview = preview;
            Flipped = flipped;
            _limits = limits;

            // The overlaps have flags for monkey swings since the engines that know jumps. The one engine before them with monkey swings only uses them for its zones.
            _readsOverlapFlags = EngineSpec.OfOrUnknown(preview.GameVersion).Enemies.UsesJumps;
        }

        public PathfindingPreview Preview { get; }

        public bool Flipped { get; }

        public EnemyLimits LimitsIn(int box)
            => _limits.InWater is not null && Preview.IsInWater(box, Flipped) ? _limits.InWater : _limits;

        public int FloorOf(int box)
            => Preview.FloorOf(Preview.Data.Boxes[box]);

        // Goes from box to box until it is in the goal or nothing is left. The boxes that can be blocked wait until all others are done, so each box is found over as few of them as possible.
        public Dictionary<int, Arrival> Run(int start, int? goal)
        {
            var arrivals = new Dictionary<int, Arrival> { [start] = new(Overlap: null, ThroughBlockable: false) };
            var open = new Queue<int>();
            var blockable = new Queue<int>();
            bool throughBlockable = false;

            (IsBlockable(start) ? blockable : open).Enqueue(start);

            while (open.Count + blockable.Count > 0)
            {
                if (!open.TryDequeue(out int box))
                {
                    box = blockable.Dequeue();
                    throughBlockable = true;
                }

                if (box == goal)
                    break;

                foreach (PathfindingOverlap overlap in Preview.OverlapsTo(box))
                {
                    int next = overlap.From;

                    if (arrivals.ContainsKey(next) || !Takes(overlap))
                        continue;

                    arrivals[next] = new Arrival(overlap, throughBlockable || IsBlockable(next));
                    (IsBlockable(next) ? blockable : open).Enqueue(next);
                }
            }

            return arrivals;
        }

        public IReadOnlyList<EnemyStep> StepsTo(int goal, Dictionary<int, Arrival> arrivals)
        {
            var steps = new List<EnemyStep>();

            for (int box = goal; ;)
            {
                int floor = FloorOf(box);

                if (arrivals[box].Overlap is not PathfindingOverlap overlap)
                {
                    steps.Add(new EnemyStep(box, floor, Rise: 0, Jump: false, Monkey: false, IsBlockable(box)));
                    break;
                }

                int rise = RiseOf(overlap);
                steps.Add(new EnemyStep(box, floor, rise, overlap.Jump, Monkey: !IsStep(LimitsIn(overlap.Box), rise), IsBlockable(box)));
                box = overlap.Box;
            }

            steps.Reverse();
            return steps;
        }

        // Whether the enemy steps over an overlap: into the box that the overlap belongs to, out of the box that it names.
        private bool Takes(PathfindingOverlap overlap)
        {
            int from = overlap.Box;
            int to = overlap.From;
            EnemyLimits limits = LimitsIn(from);

            // The engines do not test whether a box exists in the flip state, but no enemy goes through one that does not.
            if (!Preview.Exists(from, Flipped) || !Preview.Exists(to, Flipped))
                return false;

            if (!limits.SearchesEveryBox && Preview.ZoneOf(limits.Zone, Flipped, from) != Preview.ZoneOf(limits.Zone, Flipped, to))
                return false;

            if (limits.AvoidsBoxFlag && (IsBlockable(from) || IsBlockable(to)))
                return false;

            // The engines search over dry land for an enemy that swims, but hold it under the surface.
            if (limits.Habitat == EnemyHabitat.Water && !Preview.IsInWater(to, Flipped))
                return false;

            if (limits.Zone == EnemyZone.Amphibious && !TombEnginePathfindingRules.IsAmphibiousTraversable(Preview.Data.Boxes[to], Preview.Data.Boxes[from]))
                return false;

            if (_readsOverlapFlags && overlap.Jump && !limits.Jumps)
                return false;

            return IsStep(limits, RiseOf(overlap)) || _readsOverlapFlags && overlap.Monkey && limits.UsesMonkeySwings;
        }

        private static bool IsStep(EnemyLimits limits, int rise)
            => rise <= limits.StepUp && -rise <= limits.Drop;

        private int RiseOf(PathfindingOverlap overlap)
            => FloorOf(overlap.From) - FloorOf(overlap.Box);

        private bool IsBlockable(int box)
            => Preview.Data.Boxes[box].Blockable;

        private static void RequireZone(PathfindingPreview preview, EnemyLimits limits)
        {
            if (EnemySearches.Of(preview.GameVersion, limits.Zone) == EnemySearch.NoEnemy)
                throw new ArgumentException($"No enemy of {preview.GameVersion} searches the {limits.Zone} zone.", nameof(limits));
        }
    }
}
