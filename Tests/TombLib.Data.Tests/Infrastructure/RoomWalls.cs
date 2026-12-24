using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorGeometry;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.Infrastructure;

/// <summary>Reads the walls that a real room draws and compares them with what the heights of its sectors ask for.</summary>
internal static class RoomWalls
{
    private static readonly Direction[] s_sides = [Direction.PositiveZ, Direction.PositiveX, Direction.NegativeZ, Direction.NegativeX];

    /// <summary>Finds the faults of the walls that a room draws: on the sides between its sectors, on its border walls and along the diagonals.</summary>
    public static List<string> FindFaults(Room room)
    {
        var faults = new List<string>();

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                var position = new VectorInt2(x, z);

                faults.AddRange(s_sides.Select(side => FindFaultOfSide(room, position, side)).OfType<string>());
                CheckDiagonals(room, position, faults);
            }
        }

        return faults;
    }

    /// <summary>Finds the fault of the wall that a sector draws on one of its sides, or <see langword="null"/>. The fault tells the heights of the sectors that meet at the wall.</summary>
    public static string? FindFaultOfSide(Room room, VectorInt2 position, Direction side)
    {
        VectorInt2 next = Next(position, side);
        List<DrawnFace> faces = FacesOf(room, position, side);

        // A sector draws the walls toward the inside of the room.
        if (!IsInside(room, next) || IsCorner(room, position))
            return faces.Count == 0 ? null : $"{Name(room, position, side)}: there is a face on the outside of the room.";

        Sector sector = room.Sectors[position.X, position.Y];
        Sector neighbour = room.Sectors[next.X, next.Y];
        string sectors = $"The sector: {SectorText.Describe(sector)}. The sector in front: {SectorText.Describe(neighbour)}.";

        if (IsSolidToward(neighbour, Opposite(side)))
            return faces.Count == 0 ? null : $"{Name(room, position, side)} has a face against a solid wall. {sectors}";

        if (sector.WallPortal is { } portal && Behind(room, position, portal) is { } behind)
            sectors += $" The portal is {portal.Opacity}, and the sector behind it: {SectorText.Describe(behind)}.";

        SectorWallData wall = Heights(room, position, side);

        return WallCoverage.FindFault(wall, KindOf(room, position, side), faces) is { } fault
            ? $"{Name(room, position, side)} has {fault}. {sectors}"
            : null;
    }

    /// <summary>Gets the faces that a sector draws on one of its sides, or along its diagonal, in the coordinates of the room.</summary>
    public static List<DrawnFace> FacesOf(Room room, VectorInt2 position, Direction direction)
    {
        var faces = new List<DrawnFace>();

        foreach ((SectorFaceIdentity identity, VertexRange range) in room.RoomGeometry.VertexRangeLookup)
        {
            if (identity.Position == position && identity.Face.IsWall() && identity.Face.GetDirection() == direction)
                faces.Add(new DrawnFace(identity.Face, [.. room.RoomGeometry.VertexPositions.GetRange(range.Start, range.Count)]));
        }

        return faces;
    }

    /// <summary>Gets the sector next to another one.</summary>
    public static VectorInt2 Next(VectorInt2 position, Direction side) => position + side switch
    {
        Direction.PositiveZ => new VectorInt2(0, 1),
        Direction.PositiveX => new VectorInt2(1, 0),
        Direction.NegativeZ => new VectorInt2(0, -1),
        _ => new VectorInt2(-1, 0)
    };

    private static void CheckDiagonals(Room room, VectorInt2 position, List<string> faults)
    {
        Sector sector = room.Sectors[position.X, position.Y];
        List<DrawnFace> faces = FacesOf(room, position, Direction.Diagonal);

        if (sector.Type == SectorType.Wall && sector.Floor.DiagonalSplit != DiagonalSplit.None)
        {
            Check(isCeiling: false, WallKind.DiagonalWall, faces);
            return;
        }

        if (sector.Floor.DiagonalSplit != DiagonalSplit.None)
            Check(isCeiling: false, WallKind.DiagonalFloorStep, [.. faces.Where(static face => face.Face.IsFloorWall())]);

        if (sector.Ceiling.DiagonalSplit != DiagonalSplit.None)
            Check(isCeiling: true, WallKind.DiagonalCeilingStep, [.. faces.Where(static face => face.Face.IsCeilingWall())]);

        void Check(bool isCeiling, WallKind kind, List<DrawnFace> drawn)
        {
            SectorWallData wall = room.GetDiagonalWallData(position.X, position.Y, isCeiling, normalize: false);

            string? fault = kind != WallKind.DiagonalWall && CrossingStepCoverage.Crosses(wall, isFloor: !isCeiling)
                ? CrossingStepCoverage.FindFault(wall, isFloor: !isCeiling, drawn)
                : WallCoverage.FindFault(wall, kind, drawn);

            if (fault is not null)
                faults.Add($"{Name(room, position, Direction.Diagonal)} has {fault}. The sector: {SectorText.Describe(sector)}.");
        }
    }

    private static WallKind KindOf(Room room, VectorInt2 position, Direction side)
    {
        Sector sector = room.Sectors[position.X, position.Y];

        if (sector.WallPortal is { } portal)
        {
            return portal.HasTexturedFaces || (Behind(room, position, portal) is { } behind && IsSolidToward(behind, side))
                ? WallKind.SolidWall
                : WallKind.OpenSector;
        }

        if (IsSolidToward(sector, side))
            return WallKind.SolidWall;

        return sector.Type == SectorType.Wall ? WallKind.OpenSideOfDiagonalWall : WallKind.OpenSector;
    }

    // The sector that continues the room through a wall portal: the one inside the other room at the same place of the level.
    private static Sector? Behind(Room room, VectorInt2 position, PortalInstance portal)
    {
        VectorInt2 inOtherRoom = position + room.SectorPos - portal.AdjoiningRoom.SectorPos;
        return portal.AdjoiningRoom.GetSectorTry(inOtherRoom.X, inOtherRoom.Y);
    }

    // The solid half of a diagonal wall is on the two sides at the corner that its split is named after.
    private static bool IsSolidToward(Sector sector, Direction side)
    {
        if (sector.Type == SectorType.BorderWall)
            return true;

        if (sector.Type != SectorType.Wall)
            return false;

        return sector.Floor.DiagonalSplit switch
        {
            DiagonalSplit.XnZp => side is Direction.NegativeX or Direction.PositiveZ,
            DiagonalSplit.XpZp => side is Direction.PositiveX or Direction.PositiveZ,
            DiagonalSplit.XpZn => side is Direction.PositiveX or Direction.NegativeZ,
            DiagonalSplit.XnZn => side is Direction.NegativeX or Direction.NegativeZ,
            _ => true
        };
    }

    private static SectorWallData Heights(Room room, VectorInt2 position, Direction side) => side switch
    {
        Direction.PositiveZ => room.GetPositiveZWallData(position.X, position.Y, normalize: false),
        Direction.PositiveX => room.GetPositiveXWallData(position.X, position.Y, normalize: false),
        Direction.NegativeZ => room.GetNegativeZWallData(position.X, position.Y, normalize: false),
        _ => room.GetNegativeXWallData(position.X, position.Y, normalize: false)
    };

    private static Direction Opposite(Direction side) => side switch
    {
        Direction.PositiveZ => Direction.NegativeZ,
        Direction.PositiveX => Direction.NegativeX,
        Direction.NegativeZ => Direction.PositiveZ,
        _ => Direction.PositiveX
    };

    private static bool IsInside(Room room, VectorInt2 position)
        => position.X > 0 && position.Y > 0 && position.X < room.NumXSectors - 1 && position.Y < room.NumZSectors - 1;

    private static bool IsCorner(Room room, VectorInt2 position)
        => (position.X == 0 || position.X == room.NumXSectors - 1) && (position.Y == 0 || position.Y == room.NumZSectors - 1);

    private static string Name(Room room, VectorInt2 position, Direction side)
        => $"{room.Name}, sector ({position.X}, {position.Y}), {side} wall";
}
