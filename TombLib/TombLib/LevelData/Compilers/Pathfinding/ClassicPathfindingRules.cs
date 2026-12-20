#nullable enable

using System;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// The pathfinding rules of the classic engines (TR1 to TR5, TRNG and TRX), as the original level tools had them: heights in clicks, monkey swings from
/// TR3 on and jumps from TR4 on, and five zones, which the level stores in this order: skeletons (<c>GroundZone1</c>), small enemies such as dogs and
/// mummies (<c>GroundZone2</c>), crocodiles (<c>GroundZone3</c>), humans (<c>GroundZone4</c>) and flyers (<c>FlyZone</c>).
/// </summary>
internal sealed class ClassicPathfindingRules : PathfindingRules
{
    private const int SkeletonZone = 0;
    private const int BasicZone = 1;
    private const int CrocodileZone = 2;
    private const int HumanZone = 3;
    private const int FlyerZone = 4;

    private readonly TRVersion.Game _version;

    /// <summary>Creates the rules of a classic game version.</summary>
    /// <param name="version">The game version.</param>
    /// <param name="boxLimit">The most boxes the engine reads.</param>
    /// <param name="overlapLimit">The most overlaps the engine reads.</param>
    public ClassicPathfindingRules(TRVersion.Game version, int boxLimit, int overlapLimit)
    {
        _version = version.Native();
        BoxLimit = boxLimit;
        OverlapLimit = overlapLimit - 2;
    }

    public override int ZoneCount => 5;

    internal override int NoHeight => 0x7FFF;

    internal override int Height(int worldUnits)
        => LevelData.Clicks.FromWorld(worldUnits);

    internal override int Average(int sumOfCorners)
        => sumOfCorners >> 2;

    internal override int Clicks(int clicks)
        => clicks;

    internal override int BoxLimit { get; }

    internal override int OverlapLimit { get; }

    internal override bool SupportsMonkeySwings => _version >= TRVersion.Game.TR3;

    internal override bool SupportsJumps => _version >= TRVersion.Game.TR4;

    // Before TR3 a steep floor makes a slope box; from TR3 on it is left out of the boxes when it is dry and under no shallow surface.
    internal override SteepFloor OnSteepFloor(bool underwater, bool waterRoom)
    {
        if (_version < TRVersion.Game.TR3)
            return SteepFloor.Slope;

        return underwater && !waterRoom ? SteepFloor.NoFloor : SteepFloor.Walkable;
    }

    // The depth is the ceiling with the height of the room less the floor without it, as the original tools measured it.
    internal override WaterSurface? SurfaceOver(int ceiling, int average, int floor)
        => ceiling - average <= 1 ? new WaterSurface(Underwater: false, Shallow: false) : null;

    internal override bool StopsAtPortalLoops => true;

    internal override bool ResolvesSectorOnlyAfterClamping => true;

    internal override bool BoxWaterFromStartRoom => true;

    internal override bool DuplicateBoxesMatchWater => true;

    internal override bool JumpProbeStartsBeforeGap => true;

    internal override int UnassignedZone => 0x7FF;

    internal override bool ZoneEndsAtBoxWithoutOverlaps => false;

    // Steps are measured between the floors as the level stores them (world units in 16 bits). Water is the type of the room of a box. The jump and
    // monkey bits of the overlaps play no part: the human zone crosses where the box it enters has a monkey swing. The steps are those of the
    // original tools; the engines' own steps and drops are in LOT_Setup (pathing/lot.c of TRX), and docs/pathfinding.md compares them.
    internal override bool CanCross(int zone, PathfindingBox start, PathfindingBox from, PathfindingOverlap overlap, PathfindingBox to)
    {
        if (zone == FlyerZone)
            return true;

        if (to.Slope)
            return false;

        bool sameWater = IsWaterRoom(to) == IsWaterRoom(start);
        int step = Math.Abs(StoredFloor(from) - StoredFloor(to));

        return zone switch
        {
            SkeletonZone or BasicZone => sameWater && step <= LevelData.Clicks.ToWorld(1),
            CrocodileZone => sameWater && step <= LevelData.Clicks.ToWorld(1) || IsWaterRoom(to),
            HumanZone => sameWater && (step <= (int)Level.SectorSizeUnit || to.Monkey),
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "The classic engines have five zones.")
        };
    }

    private static bool IsWaterRoom(PathfindingBox box)
        => box.Room.Properties.Type == RoomType.Water;

    private static short StoredFloor(PathfindingBox box)
        => (short)-LevelData.Clicks.ToWorld(box.Height);
}
