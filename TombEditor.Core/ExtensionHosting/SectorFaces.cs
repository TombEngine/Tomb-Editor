using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the faces of sectors the names that extensions use, and finds the faces of a name.
/// </summary>
public static class SectorFaces
{
    private static readonly Dictionary<LevelFace, SectorFace> s_facesOfWalls = CreateWalls();
    private static readonly Dictionary<SectorFace, LevelFace> s_walls = s_facesOfWalls.ToDictionary(static wall => wall.Value, static wall => wall.Key);

    private static readonly SectorCorner[] s_corners = [SectorCorner.NorthWest, SectorCorner.NorthEast, SectorCorner.SouthEast, SectorCorner.SouthWest];
    private static readonly LevelFace[] s_floorHalves = [.. s_corners.Select(LevelFace.FloorHalf)];
    private static readonly LevelFace[] s_ceilingHalves = [.. s_corners.Select(LevelFace.CeilingHalf)];

    /// <summary>
    /// Gets the name of a face that a room draws.
    /// </summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="drawn">The face.</param>
    /// <param name="face">Which face of its sector it is.</param>
    /// <returns>The name, or <see langword="null"/> for a face that has none.</returns>
    public static LevelFace? GetName(RoomFaces faces, in RoomFace drawn, SectorFace face)
    {
        if (face.IsWall())
            return s_walls.GetValueOrDefault(face);

        if (drawn.Shape == FaceShape.Quad)
            return face.IsFloor() ? LevelFace.Floor : LevelFace.Ceiling;

        return (face.IsFloor() ? s_floorHalves : s_ceilingHalves)[(int)GetHalf(faces, drawn) - (int)SectorCorner.NorthWest];
    }

    /// <summary>Gets the name of a wall.</summary>
    /// <param name="wall">The wall.</param>
    /// <returns>The name.</returns>
    public static LevelFace GetWallName(SectorFace wall)
        => s_walls[wall];

    /// <summary>Finds the wall of a name, whether a sector has it or not.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The wall, or <see langword="null"/> when there is none.</returns>
    public static SectorFace? FindWall(LevelFace name)
        => s_facesOfWalls.TryGetValue(name, out SectorFace wall) ? wall : null;

    /// <summary>
    /// Finds the faces of a sector that a room draws under a name.
    /// </summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="x">The sector along X.</param>
    /// <param name="z">The sector along Z.</param>
    /// <param name="name">The name.</param>
    /// <param name="isOne">Whether the name of a whole floor or ceiling means one face and not two halves.</param>
    /// <returns>The faces, none when the sector does not show it.</returns>
    public static IReadOnlyList<SectorFace> Find(RoomFaces faces, int x, int z, LevelFace name, bool isOne)
    {
        if (name.Kind == LevelFaceKind.Wall)
            return s_facesOfWalls.TryGetValue(name, out SectorFace wall) && faces.Contains(new FaceId(x, z, wall)) ? [wall] : [];

        SectorFace[] candidates = name.Kind == LevelFaceKind.Floor ? [SectorFace.Floor, SectorFace.Floor_Triangle2] : [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

        return [.. candidates.Where(IsMeant)];

        bool IsMeant(SectorFace face)
        {
            if (!faces.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                return false;

            if (name.Half == SectorCorner.None)
                return !isOne || drawn.Shape == FaceShape.Quad;

            return drawn.Shape == FaceShape.Triangle && GetHalf(faces, drawn) == name.Half;
        }
    }

    // The three corners of a half lie on both sides of the middle, two on the side of its own corner along X and along Z.
    private static SectorCorner GetHalf(RoomFaces faces, in RoomFace triangle)
    {
        Vector3 first = faces.Positions[faces.Corner(triangle, 0)];
        Vector3 second = faces.Positions[faces.Corner(triangle, 1)];
        Vector3 third = faces.Positions[faces.Corner(triangle, 2)];
        bool isEast = first.X + second.X + third.X > GetMiddle(first.X, second.X, third.X) * 3;
        bool isNorth = first.Z + second.Z + third.Z > GetMiddle(first.Z, second.Z, third.Z) * 3;

        return (isNorth, isEast) switch
        {
            (true, false) => SectorCorner.NorthWest,
            (true, true) => SectorCorner.NorthEast,
            (false, true) => SectorCorner.SouthEast,
            _ => SectorCorner.SouthWest
        };
    }

    private static float GetMiddle(float first, float second, float third)
        => (float.Min(float.Min(first, second), third) + float.Max(float.Max(first, second), third)) / 2;

    private static Dictionary<LevelFace, SectorFace> CreateWalls()
    {
        var walls = new Dictionary<LevelFace, SectorFace>
        {
            [LevelFace.Wall(SectorSide.DiagonalBack, WallPart.BelowFloor)] = SectorFace.Wall_Diagonal_QA_Reverse,
            [LevelFace.Wall(SectorSide.DiagonalBack, WallPart.AboveCeiling)] = SectorFace.Wall_Diagonal_WS_Reverse
        };

        (Direction Direction, SectorSide Side)[] sides =
        [
            (Direction.PositiveZ, SectorSide.North), (Direction.PositiveX, SectorSide.East), (Direction.NegativeZ, SectorSide.South), (Direction.NegativeX, SectorSide.West),
            (Direction.Diagonal, SectorSide.Diagonal)
        ];

        foreach ((Direction direction, SectorSide side) in sides)
        {
            walls.Add(LevelFace.Wall(side, WallPart.BelowFloor), SectorFaceExtensions.GetQaFace(direction));
            walls.Add(LevelFace.Wall(side, WallPart.Middle), SectorFaceExtensions.GetMiddleFace(direction));
            walls.Add(LevelFace.Wall(side, WallPart.AboveCeiling), SectorFaceExtensions.GetWsFace(direction));

            for (int split = 0; split < Sector.MAX_EXTRA_SPLITS; split++)
            {
                walls.Add(LevelFace.Wall(side, WallPart.BelowFloor, split + 1), SectorFaceExtensions.GetExtraFloorSplitFace(direction, split));
                walls.Add(LevelFace.Wall(side, WallPart.AboveCeiling, split + 1), SectorFaceExtensions.GetExtraCeilingSplitFace(direction, split));
            }
        }

        return walls;
    }
}
