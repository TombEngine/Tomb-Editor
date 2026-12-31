#nullable enable

using System;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// The pathfinding rules of TombEngine: heights in world units, monkey swings and jumps always, shallow water, no limits, and the six zones of
/// <see cref="TombEngineZone"/>.
/// </summary>
internal sealed class TombEnginePathfindingRules : PathfindingRules
{
    public override int ZoneCount => Enum.GetValues<TombEngineZone>().Length;

    internal override int NoHeight => int.MinValue + byte.MaxValue;

    internal override int Height(int worldUnits)
        => worldUnits;

    internal override int WorldUnits(int height)
        => height;

    internal override int Average(int sumOfCorners)
        => sumOfCorners / 4;

    internal override int Clicks(int clicks)
        => LevelData.Clicks.ToWorld(clicks);

    internal override int BoxLimit => int.MaxValue;

    internal override int OverlapLimit => int.MaxValue;

    internal override bool SupportsMonkeySwings => true;

    internal override bool SupportsJumps => true;

    // A steep floor makes a slope box when it is dry and under no shallow surface.
    internal override SteepFloor OnSteepFloor(bool underwater, bool waterRoom)
        => underwater && !waterRoom ? SteepFloor.Slope : SteepFloor.Walkable;

    // Water up to two clicks deep is shallow; up to one click deep it no longer counts as under water.
    internal override WaterSurface? SurfaceOver(int ceiling, int average, int floor)
    {
        int depth = ceiling - floor;

        if (depth > Clicks(2))
            return null;

        return new WaterSurface(Underwater: depth > Clicks(1), Shallow: true);
    }

    internal override bool StopsAtPortalLoops => false;

    internal override bool ResolvesSectorOnlyAfterClamping => false;

    internal override bool BoxWaterFromStartRoom => false;

    internal override bool DuplicateBoxesMatchWater => false;

    internal override bool JumpProbeStartsBeforeGap => false;

    internal override int UnassignedZone => int.MaxValue;

    internal override bool ZoneEndsAtBoxWithoutOverlaps => true;

    // The engine's own steps and drops of each kind of enemy are in InitializeSlot (Game/control/lot.cpp), and docs/pathfinding.md compares them.
    internal override bool CanCross(int zone, PathfindingBox start, PathfindingBox from, PathfindingOverlap overlap, PathfindingBox to)
    {
        var zoneType = (TombEngineZone)zone;
        int step = Math.Abs(from.Height - to.Height);

        // Enemies that walk cannot enter a slope; swimmers and flyers can.
        bool walks = zoneType is not (TombEngineZone.Flyer or TombEngineZone.Water or TombEngineZone.Amphibious);

        if (walks && to.Slope)
            return false;

        // Only amphibious enemies, and humans on a monkey swing, cross between water and land; enemies that walk also wade through shallow water.
        bool crossesWater = zoneType == TombEngineZone.Amphibious || zoneType == TombEngineZone.Human && overlap.Monkey;
        bool wades = walks && (to.Shallow && start.Shallow || to.Shallow && !start.Water || start.Shallow && !to.Water);

        if (to.Water != start.Water && !crossesWater && !wades)
            return false;

        return zoneType switch
        {
            TombEngineZone.Skeleton => step <= Clicks(1) || overlap.Jump,
            TombEngineZone.Basic => step <= Clicks(1),
            TombEngineZone.Water or TombEngineZone.Flyer => true,
            TombEngineZone.Amphibious => IsAmphibiousTraversable(from, to) || start.Water && to.Water == start.Water || !(to.Slope && !to.Water) && step <= Clicks(1),
            TombEngineZone.Human => step <= (int)Level.SectorSizeUnit || overlap.Jump || overlap.Monkey,
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "TombEngine has six zones.")
        };
    }

    /// <summary>
    /// Gets a value that says whether an amphibious enemy can go from one box to another: both are in water or both in shallow water, or their floors
    /// are at most one click apart.
    /// </summary>
    /// <param name="from">The box the overlap belongs to.</param>
    /// <param name="to">The box the overlap leads to.</param>
    public static bool IsAmphibiousTraversable(PathfindingBox from, PathfindingBox to)
        => from.Water && to.Water || from.Shallow && to.Shallow || Math.Abs(from.Height - to.Height) <= LevelData.Clicks.ToWorld(1);
}
