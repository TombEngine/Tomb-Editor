using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the shape and the flags of sectors into those that extensions see, and back.
/// </summary>
public static class SectorShapes
{
    // Three kinds of death are one for extensions. The first of them is the one that the editor sets.
    private static readonly (SectorFlags Flag, LevelSectorFlags Name)[] s_flags =
    [
        (SectorFlags.Box, LevelSectorFlags.Box),
        (SectorFlags.DeathFire, LevelSectorFlags.Death),
        (SectorFlags.DeathLava, LevelSectorFlags.Death),
        (SectorFlags.DeathElectricity, LevelSectorFlags.Death),
        (SectorFlags.Monkey, LevelSectorFlags.MonkeySwing),
        (SectorFlags.ClimbPositiveZ, LevelSectorFlags.ClimbNorth),
        (SectorFlags.ClimbPositiveX, LevelSectorFlags.ClimbEast),
        (SectorFlags.ClimbNegativeZ, LevelSectorFlags.ClimbSouth),
        (SectorFlags.ClimbNegativeX, LevelSectorFlags.ClimbWest),
        (SectorFlags.NotWalkableFloor, LevelSectorFlags.NotWalkable),
        (SectorFlags.Beetle, LevelSectorFlags.Beetle),
        (SectorFlags.TriggerTriggerer, LevelSectorFlags.TriggerTriggerer)
    ];

    /// <summary>Gets what a sector is.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The kind.</returns>
    public static LevelSectorKind GetKind(Sector sector) => sector.Type switch
    {
        SectorType.BorderWall => LevelSectorKind.Border,
        SectorType.Wall => sector.IsFullWall ? LevelSectorKind.Wall : LevelSectorKind.DiagonalWall,
        _ => LevelSectorKind.Floor
    };

    /// <summary>Gets the flags of a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The flags.</returns>
    public static LevelSectorFlags GetFlags(Sector sector)
    {
        LevelSectorFlags flags = sector.ForceFloorSolid ? LevelSectorFlags.SolidFloor : LevelSectorFlags.None;

        foreach ((SectorFlags flag, LevelSectorFlags name) in s_flags)
        {
            if (sector.HasFlag(flag))
                flags |= name;
        }

        return flags;
    }

    /// <summary>Gives a sector other flags. One that it has already stays as it is.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="flags">All flags that it has afterwards.</param>
    public static void SetFlags(Sector sector, LevelSectorFlags flags)
    {
        LevelSectorFlags before = GetFlags(sector);

        foreach ((SectorFlags flag, LevelSectorFlags name) in s_flags)
        {
            if (!flags.HasFlag(name))
                sector.Flags &= ~flag;
            else if (!before.HasFlag(name) && s_flags.First(entry => entry.Name == name).Flag == flag)
                sector.Flags |= flag;
        }

        sector.ForceFloorSolid = flags.HasFlag(LevelSectorFlags.SolidFloor);
    }

    /// <summary>Gets the shape of the floor or the ceiling of a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="isFloor">Whether to get the floor instead of the ceiling.</param>
    /// <returns>The shape.</returns>
    public static LevelSurface GetSurface(Sector sector, bool isFloor)
    {
        SectorSurface surface = isFloor ? sector.Floor : sector.Ceiling;
        List<SectorSplit> splits = isFloor ? sector.ExtraFloorSplits : sector.ExtraCeilingSplits;

        return new LevelSurface
        {
            Heights = GetHeights(surface),
            Splits = splits.Count == 0 ? [] : [.. splits.Select(GetHeights)],
            Fold = GetFold(surface),
            Diagonal = (SectorCorner)surface.DiagonalSplit,
            Step = GetStep(surface)
        };
    }

    /// <summary>Gets the heights of the corners of a surface.</summary>
    /// <param name="surface">The surface.</param>
    /// <returns>The heights.</returns>
    public static CornerHeights GetHeights(in SectorSurface surface)
        => new(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn);

    /// <summary>Gets the heights of the corners of an extra split.</summary>
    /// <param name="split">The split.</param>
    /// <returns>The heights.</returns>
    public static CornerHeights GetHeights(SectorSplit split)
        => new(split.XnZp, split.XpZp, split.XpZn, split.XnZn);

    /// <summary>Makes an extra split.</summary>
    /// <param name="heights">The heights of its corners.</param>
    /// <returns>The split.</returns>
    public static SectorSplit CreateSplit(CornerHeights heights)
        => new(heights.NorthWest, heights.NorthEast, heights.SouthEast, heights.SouthWest);

    /// <summary>Gets the line along which a surface is folded.</summary>
    /// <param name="surface">The surface.</param>
    /// <returns>The line, or <see cref="SurfaceFold.None"/> for one that is flat or has a diagonal step.</returns>
    public static SurfaceFold GetFold(in SectorSurface surface)
    {
        if (surface.DiagonalSplit != DiagonalSplit.None || surface.IsQuad)
            return SurfaceFold.None;

        return surface.SplitDirectionIsXEqualsZ ? SurfaceFold.SouthWestToNorthEast : SurfaceFold.NorthWestToSouthEast;
    }

    /// <summary>Gets the heights of the step half of a surface at the ends of the diagonal.</summary>
    /// <param name="surface">The surface.</param>
    /// <returns>The heights, or <see langword="null"/> for a surface without a diagonal step.</returns>
    public static StepEnds? GetStep(in SectorSurface surface)
    {
        if (surface.DiagonalSplit == DiagonalSplit.None)
            return null;

        (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
        return new StepEnds(atLowXEnd, atHighXEnd);
    }

    /// <summary>Gets the diagonal split whose main half has a corner. Both count the corners from the north-west clockwise, after none.</summary>
    /// <param name="corner">The corner.</param>
    /// <returns>The split.</returns>
    /// <exception cref="ArgumentOutOfRangeException">It is no corner.</exception>
    public static DiagonalSplit GetSplit(SectorCorner corner)
    {
        if (!Enum.IsDefined(corner))
            throw new ArgumentOutOfRangeException(nameof(corner), corner, "It is no corner of a sector.");

        return (DiagonalSplit)corner;
    }
}
