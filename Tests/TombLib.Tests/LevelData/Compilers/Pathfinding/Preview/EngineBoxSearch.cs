using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// A plain copy of the search that the engines run from the target of an enemy back to the enemy, to judge <see cref="EnemyReach"/>: SearchLOT of tomb4 (game/box.cpp:204), which TRX
/// (pathing/box.c:200) and TombEngine (CanExpandToBox, Game/control/box.cpp:1783) repeat with the differences named here.
/// </summary>
internal sealed class EngineBoxSearch(PathfindingPreview preview, bool flipped)
{
    private const int FlyingStep = 20 * 1024;

    private readonly bool _isTombEngine = preview.GameVersion == TRVersion.Game.TombEngine;
    private readonly bool _hasFlags = preview.GameVersion == TRVersion.Game.TombEngine || preview.GameVersion.Native() >= TRVersion.Game.TR4;

    /// <summary>Gets for each box the next one on the way to the target, or -1 when an enemy in the box finds no way.</summary>
    /// <param name="limits">The limits of the enemy where it is; those for water are not looked at.</param>
    /// <param name="target">The box of the target.</param>
    /// <param name="closed">Whether every sector with the Box flag is blocked, as when a level starts from TR3 on.</param>
    public int[] ExitBoxes(EnemyLimits limits, int target, bool closed)
    {
        // The classic engines skip the test of the zone for all that flies, which goes with these steps, but TR1 and TR2 have a zone for it (use_fixed_fly_zone). TombEngine skips it by the zone. They
        // skip it for the crocodile of TR4 in water too, but then CreatureAnimation (game/box.cpp:947) stops it at the border, so its zone counts here.
        bool flies = limits.Zone == EnemyZone.Flyer && (_isTombEngine || limits.StepUp == FlyingStep && preview.GameVersion.Native() >= TRVersion.Game.TR3);
        IReadOnlyList<PathfindingBox> boxes = preview.Data.Boxes;
        int[] exits = [.. Enumerable.Repeat(-1, boxes.Count)];
        var seen = new bool[boxes.Count];
        var queue = new Queue<int>([target]);
        int zone = preview.ZoneOf(limits.Zone, flipped, target);
        seen[target] = true;

        while (queue.TryDequeue(out int head))
        {
            // Not the search but CreatureUnderwater (game/box.cpp:1351) keeps an enemy that swims from stepping out of the water.
            if (limits.Habitat == EnemyHabitat.Water && !preview.IsInWater(head, flipped))
                continue;

            foreach (PathfindingOverlap overlap in preview.OverlapsOf(head))
            {
                int box = overlap.Box;

                // The engines do not test whether a box is there in the flip state. No enemy stands in one that is not.
                if (seen[box] || !preview.Exists(box, flipped) || !flies && preview.ZoneOf(limits.Zone, flipped, box) != zone)
                    continue;

                if (limits.Zone == EnemyZone.Amphibious && !TombEnginePathfindingRules.IsAmphibiousTraversable(boxes[head], boxes[box]))
                    continue;

                // The engines measure down, so the change from the head to the box of the enemy is its rise.
                int change = preview.FloorOf(boxes[head]) - preview.FloorOf(boxes[box]);

                if ((change > limits.StepUp || change < -limits.Drop) && !(_hasFlags && overlap.Monkey && limits.UsesMonkeySwings))
                    continue;

                if (_hasFlags && overlap.Jump && !limits.Jumps)
                    continue;

                // A blocked box gets no exit, and neither does a box behind it, unless a free way leads there too.
                if (boxes[box].Blockable && (closed || limits.AvoidsBoxFlag))
                    continue;

                seen[box] = true;
                exits[box] = head;
                queue.Enqueue(box);
            }
        }

        return exits;
    }
}
