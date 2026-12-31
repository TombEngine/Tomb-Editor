using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorGeometry;

namespace TombLib.Data.Tests.Infrastructure;

/// <summary>The heights that meet at one end of a wall, in clicks.</summary>
/// <param name="FrontFloor">The floor in front of the wall: that of the neighbour, or the step half of a diagonal split.</param>
/// <param name="FrontCeiling">The ceiling in front of the wall.</param>
/// <param name="Floor">The floor of the sector of the wall (QA).</param>
/// <param name="Ceiling">The ceiling of the sector of the wall (WS).</param>
/// <param name="FloorSplits">The extra floor splits, from the floor down.</param>
/// <param name="CeilingSplits">The extra ceiling splits, from the ceiling up.</param>
internal sealed record WallEnd(int FrontFloor, int FrontCeiling, int Floor, int Ceiling, int[] FloorSplits, int[] CeilingSplits)
{
    public int Sum => FrontFloor + FrontCeiling + Floor + Ceiling + FloorSplits.Sum() + CeilingSplits.Sum();
}

/// <summary>A wall of one kind with the heights at both of its ends. It stands on the positive Z side of its sector, or along the diagonal.</summary>
internal sealed record WallCase(WallKind Kind, WallEnd Start, WallEnd End)
{
    // The split whose step half is on the positive Z side.
    private const DiagonalSplit StepOnTheSide = DiagonalSplit.XnZn;

    private DiagonalSplit Split => Kind is WallKind.OpenSector or WallKind.SolidWall ? DiagonalSplit.None : StepOnTheSide;

    private bool IsAlongDiagonal => Kind is WallKind.DiagonalWall or WallKind.DiagonalFloorStep or WallKind.DiagonalCeilingStep;

    /// <summary>Finds the first fault of the faces that the wall gets, or <see langword="null"/>.</summary>
    public string? FindFault()
    {
        SectorWallData wall = BuildWall();
        return WallCoverage.FindFault(wall, Kind, BuildFaces(wall));
    }

    private SectorWallData BuildWall()
    {
        bool canOverdraw = Kind is WallKind.OpenSector or WallKind.OpenSectorWithDiagonalStep;

        return new SectorWallData(
            IsAlongDiagonal ? Direction.Diagonal : Direction.PositiveZ,
            new WallEndData(1, 1, Clicks.ToWorld(Start.FrontFloor), Clicks.ToWorld(Start.FrontCeiling)),
            new WallEndData(0, 1, Clicks.ToWorld(End.FrontFloor), Clicks.ToWorld(End.FrontCeiling)),
            Split(Start.Floor, End.Floor),
            Split(Start.Ceiling, End.Ceiling),
            [.. Start.FloorSplits.Zip(End.FloorSplits, Split)],
            [.. Start.CeilingSplits.Zip(End.CeilingSplits, Split)],
            canOverdraw);

        static WallSplitData Split(int start, int end)
            => new(Clicks.ToWorld(start), Clicks.ToWorld(end));
    }

    // The faces that the room geometry asks for on a wall of this kind.
    private List<DrawnFace> BuildFaces(SectorWallData wall)
    {
        SectorWallData normalized = wall.Normalize(Split, Split);
        var faces = new List<DrawnFace>();

        if (Kind != WallKind.DiagonalCeilingStep)
            faces.AddRange(normalized.GetVerticalFloorPartFaces(Split).Select(DrawnFace.Of));

        if (Kind != WallKind.DiagonalFloorStep)
            faces.AddRange(normalized.GetVerticalCeilingPartFaces(Split).Select(DrawnFace.Of));

        if (Kind is WallKind.SolidWall or WallKind.DiagonalWall && normalized.GetVerticalMiddleFace() is { } middle)
            faces.Add(DrawnFace.Of(middle));

        return faces;
    }

    /// <summary>The heights as somebody can set them in the editor.</summary>
    public override string ToString()
    {
        string ends = IsAlongDiagonal
            ? "start / end of the diagonal; the split is XnZn, so the start is the corner XpZn and the end the corner XnZp; the front is the step half"
            : "start / end; the wall is the positive Z side of the sector, so the start is the corner XpZp and the end the corner XnZp; the front is the sector on that side";

        return $"{Kind}, heights in clicks ({ends}): floor {Start.Floor} / {End.Floor}, extra floor splits {Splits(static end => end.FloorSplits)}, "
            + $"ceiling {Start.Ceiling} / {End.Ceiling}, extra ceiling splits {Splits(static end => end.CeilingSplits)}, "
            + $"floor in front {Start.FrontFloor} / {End.FrontFloor}, ceiling in front {Start.FrontCeiling} / {End.FrontCeiling}";

        string Splits(Func<WallEnd, int[]> splits)
        {
            string[] heights = [.. splits(Start).Zip(splits(End), static (start, end) => $"{start} / {end}")];
            return heights.Length == 0 ? "none" : string.Join(" then ", heights);
        }
    }
}
