#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.Analysis;

/// <summary>Names the places of a room for the texts of the checks: its sectors, and the walls, the corners and the faces of a sector. North is +Z and east is +X, as on the map of the editor.</summary>
internal static class PlaceTexts
{
    private static readonly FindingFormat s_floor = new("Places.Floor", "floor");
    private static readonly FindingFormat s_ceiling = new("Places.Ceiling", "ceiling");
    private static readonly FindingFormat s_secondTriangle = new("Places.SecondTriangle", "second triangle of the {0}");
    private static readonly FindingFormat s_northWall = new("Places.NorthWall", "north wall");
    private static readonly FindingFormat s_southWall = new("Places.SouthWall", "south wall");
    private static readonly FindingFormat s_eastWall = new("Places.EastWall", "east wall");
    private static readonly FindingFormat s_westWall = new("Places.WestWall", "west wall");
    private static readonly FindingFormat s_diagonalWall = new("Places.DiagonalWall", "diagonal wall");
    private static readonly FindingFormat s_northWest = new("Places.NorthWest", "north-west corner");
    private static readonly FindingFormat s_northEast = new("Places.NorthEast", "north-east corner");
    private static readonly FindingFormat s_southEast = new("Places.SouthEast", "south-east corner");
    private static readonly FindingFormat s_southWest = new("Places.SouthWest", "south-west corner");
    private static readonly FindingFormat s_middle = new("Places.MiddlePart", "middle of the {0}");
    private static readonly FindingFormat s_lowerPart = new("Places.LowerPart", "lower part of the {0}");
    private static readonly FindingFormat s_upperPart = new("Places.UpperPart", "upper part of the {0}");
    private static readonly FindingFormat s_floorSplit = new("Places.FloorSubdivision", "floor subdivision {1} of the {0}");
    private static readonly FindingFormat s_ceilingSplit = new("Places.CeilingSubdivision", "ceiling subdivision {1} of the {0}");

    /// <summary>Lists sectors, each of them once.</summary>
    /// <param name="sectors">The sectors.</param>
    /// <param name="maxSectors">How many of them are named; the rest is counted.</param>
    /// <returns>The sectors in words.</returns>
    public static FindingText Sectors(IEnumerable<VectorInt2> sectors, int maxSectors)
        => FindingText.List(sectors.Distinct().Select(static sector => $"({sector.X}, {sector.Y})"), maxSectors);

    /// <summary>Names the side of the room that a portal is at.</summary>
    /// <param name="direction">The direction of the portal.</param>
    /// <returns>The name.</returns>
    public static FindingText Side(PortalDirection direction) => direction switch
    {
        PortalDirection.Floor => s_floor,
        PortalDirection.Ceiling => s_ceiling,
        PortalDirection.WallPositiveZ => s_northWall,
        PortalDirection.WallNegativeZ => s_southWall,
        PortalDirection.WallPositiveX => s_eastWall,
        _ => s_westWall
    };

    /// <summary>Names the floor or the ceiling.</summary>
    /// <param name="floor">Whether it is the floor.</param>
    /// <returns>The name.</returns>
    public static FindingText Surface(bool floor)
        => floor ? s_floor : s_ceiling;

    /// <summary>Names a corner of a sector.</summary>
    /// <param name="corner">The corner.</param>
    /// <returns>The name.</returns>
    public static FindingText Corner(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => s_northWest,
        SectorEdge.XpZp => s_northEast,
        SectorEdge.XpZn => s_southEast,
        _ => s_southWest
    };

    /// <summary>Names faces of a sector.</summary>
    /// <param name="faces">The faces.</param>
    /// <returns>The names.</returns>
    public static FindingText Faces(IEnumerable<SectorFace> faces)
        => FindingText.List(faces.Select(Face));

    /// <summary>Names a face of a sector.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The name.</returns>
    public static FindingText Face(SectorFace face)
    {
        if (face.IsNonWall())
        {
            FindingText surface = Surface(face.IsFloor());

            return face is SectorFace.Floor_Triangle2 or SectorFace.Ceiling_Triangle2 ? s_secondTriangle.With(surface) : surface;
        }

        FindingText wall = face.GetDirection() switch
        {
            Direction.PositiveZ => s_northWall,
            Direction.NegativeZ => s_southWall,
            Direction.PositiveX => s_eastWall,
            Direction.NegativeX => s_westWall,
            _ => s_diagonalWall
        };

        return face.GetVertical() switch
        {
            null => s_middle.With(wall),
            SectorVerticalPart.QA => s_lowerPart.With(wall),
            SectorVerticalPart.WS => s_upperPart.With(wall),
            { } part when part.IsOnFloor() => s_floorSplit.With(wall, part.GetExtraSplitIndex() + 2),
            { } part => s_ceilingSplit.With(wall, part.GetExtraSplitIndex() + 2)
        };
    }
}
