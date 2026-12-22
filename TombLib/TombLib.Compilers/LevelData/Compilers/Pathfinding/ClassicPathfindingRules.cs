#nullable enable

using System;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// The pathfinding rules of the classic engines (TR1 to TR5, TRNG and TRX), as the original level tools had them: heights in clicks, monkey swings from
/// TR3 on and jumps from TR4 on, the limits of the engine catalog, and the five zones of <see cref="ClassicZone"/>.
/// </summary>
internal sealed class ClassicPathfindingRules : PathfindingRules
{
    private readonly TRVersion.Game _version;

    /// <summary>Creates the rules of a classic game version.</summary>
    /// <param name="version">The game version.</param>
    public ClassicPathfindingRules(TRVersion.Game version)
    {
        _version = version.Native();

        var engine = EngineSpec.OfOrUnknown(version);
        BoxLimit = engine.LimitOf(Limit.BoxLimit);

        // The generator stops two overlaps short of the engine limit; the level marks a box without overlaps with the last overlap index.
        OverlapLimit = engine.LimitOf(Limit.OverlapLimit) - 2;
    }

    public override int ZoneCount => Enum.GetValues<ClassicZone>().Length;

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
        var kind = (ClassicZone)zone;

        if (kind == ClassicZone.Flyer)
            return true;

        if (to.Slope)
            return false;

        bool sameWater = IsWaterRoom(to) == IsWaterRoom(start);
        int step = Math.Abs(StoredFloor(from) - StoredFloor(to));

        return kind switch
        {
            ClassicZone.Skeleton or ClassicZone.Basic => sameWater && step <= LevelData.Clicks.ToWorld(1),
            ClassicZone.Crocodile => sameWater && step <= LevelData.Clicks.ToWorld(1) || IsWaterRoom(to),
            ClassicZone.Human => sameWater && (step <= (int)Level.SectorSizeUnit || to.Monkey),
            _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, "The classic engines have five zones.")
        };
    }

    private static bool IsWaterRoom(PathfindingBox box)
        => box.Room.Properties.Type == RoomType.Water;

    private static short StoredFloor(PathfindingBox box)
        => (short)-LevelData.Clicks.ToWorld(box.Height);

    public override int WorldUnits(int height)
        => LevelData.Clicks.ToWorld(height);
}
