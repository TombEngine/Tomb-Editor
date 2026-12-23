using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TestSupport;

/// <summary>
/// Makes small rooms with random sectors: slopes, extra splits, walls, diagonal walls, and diagonal steps with a flat or a detached step half. The heights are whole clicks and follow
/// the height rules of the editor (<see cref="Sector.FixHeights"/>). The same seed gives the same rooms on every machine.
/// </summary>
public sealed class RandomRooms(int seed, int maxSplits)
{
    /// <summary>The number of sectors on X and on Z: three by three inside the border walls.</summary>
    public const int Size = 5;

    private const int MaxSlope = 3;

    private readonly Random _random = new(seed);

    /// <summary>Makes a room at a place of the level, given in sectors.</summary>
    public Room Create(Level level, int x, int z)
    {
        var room = new Room(level, Size, Size, Vector3.One) { Position = new VectorInt3(x, 0, z) };
        level.AssignRoomToFree(room);

        foreach (Sector sector in room.Sectors)
            Shape(sector);

        return room;
    }

    /// <summary>Takes one of the values.</summary>
    public T OneOf<T>(params T[] values)
        => values[_random.Next(values.Length)];

    /// <summary>Gives a sector random heights, splits and halves, and makes one in four sectors that are no border wall a wall.</summary>
    public void Shape(Sector sector)
    {
        bool isBorder = sector.Type == SectorType.BorderWall;

        if (!isBorder)
            sector.Type = _random.Next(4) == 0 ? SectorType.Wall : SectorType.Floor;

        DiagonalSplit floorSplit = isBorder ? DiagonalSplit.None : RandomSplit();
        DiagonalSplit ceilingSplit = isBorder || sector.Type == SectorType.Wall ? floorSplit : RandomSplit();

        sector.Floor = Surface(0, 13, floorSplit);
        sector.Ceiling = Surface(4, 16, ceilingSplit);
        sector.ExtraFloorSplits.Clear();
        sector.ExtraCeilingSplits.Clear();

        for (int count = _random.Next(maxSplits + 1); count > 0; count--)
            sector.ExtraFloorSplits.Add(Split(Surface(-2, 9, DiagonalSplit.None)));

        for (int count = _random.Next(maxSplits + 1); count > 0; count--)
            sector.ExtraCeilingSplits.Add(Split(Surface(8, 18, DiagonalSplit.None)));

        sector.FixHeights();

        KeepFlatStepOnItsSide(ref sector.Floor, isFloor: true);
        KeepFlatStepOnItsSide(ref sector.Ceiling, isFloor: false);
        sector.FixHeights();

        static SectorSplit Split(SectorSurface heights)
            => new() { XnZp = heights.XnZp, XpZp = heights.XpZp, XpZn = heights.XpZn, XnZn = heights.XnZn };
    }

    private DiagonalSplit RandomSplit()
        => _random.Next(3) == 0 ? (DiagonalSplit)_random.Next((int)DiagonalSplit.XnZp, (int)DiagonalSplit.XnZn + 1) : DiagonalSplit.None;

    private SectorSurface Surface(int lowest, int highest, DiagonalSplit split)
    {
        int height = _random.Next(lowest, highest + 1);

        var surface = new SectorSurface
        {
            XnZp = Corner(),
            XpZp = Corner(),
            XpZn = Corner(),
            XnZn = Corner(),
            DiagonalSplit = split,
            SplitDirectionToggled = _random.Next(2) == 0
        };

        if (split != DiagonalSplit.None && _random.Next(2) == 0)
            surface.SetStepDiagonal(Corner(), Corner());

        return surface;

        int Corner()
            => Clicks.ToWorld(height + _random.Next(-MaxSlope, MaxSlope + 1));
    }

    // The height rules leave a flat step half that is past the main half as it is, and no wall is drawn between two halves that cross.
    private static void KeepFlatStepOnItsSide(ref SectorSurface surface, bool isFloor)
    {
        if (surface.DiagonalSplit == DiagonalSplit.None || surface.StepHalfDetached)
            return;

        SectorEdge apex = surface.DiagonalSplit.GetApex();
        int height = surface.GetHeight(apex);

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if (surface.DiagonalSplit.IsDiagonalCorner(corner))
                height = isFloor ? Math.Min(height, surface.GetHeight(corner)) : Math.Max(height, surface.GetHeight(corner));
        }

        surface.SetHeight(apex, height);
    }
}
