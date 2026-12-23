#nullable enable

using System;
using System.ComponentModel;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>What one triangle of a floor or a ceiling is.</summary>
public enum TriangleKind
{
    /// <summary>A surface that Lara stands under or on.</summary>
    Solid,

    /// <summary>An opening into the room on the other side of a floor or ceiling portal. With textured portal faces it is drawn, as a water surface is.</summary>
    Portal,

    /// <summary>The solid half of a diagonal wall, which has no floor and no ceiling.</summary>
    Wall
}

/// <summary>How the two triangles of a floor or a ceiling differ, the difference that shows most first.</summary>
public enum TriangleDifference
{
    /// <summary>They are alike: both flat, or both sloped, with no step between them, and both solid or both open.</summary>
    None,

    /// <summary>One is the solid half of a diagonal wall.</summary>
    Wall,

    /// <summary>One opens into another room and the other is solid.</summary>
    Portal,

    /// <summary>One is higher than the other, with a step along the diagonal.</summary>
    Step,

    /// <summary>They meet along the diagonal, but one is flat or gentle and the other is a slope or steep.</summary>
    Slope
}

/// <summary>One of the two triangles of the floor or the ceiling of a sector.</summary>
/// <param name="Face">The face that shows it.</param>
/// <param name="Corner">The corner that only this triangle has, away from the diagonal.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Lowest">Its lowest corner, in world units relative to the room.</param>
/// <param name="Highest">Its highest corner.</param>
/// <param name="IsSteep">Whether it tilts so much that Lara slides on it.</param>
public sealed record SurfaceTriangle(
    [property: Description("The face that shows the triangle, the name for textures.apply-faces: floor, floor_Triangle2, ceiling or ceiling_Triangle2.")] SectorFace Face,
    [property: Description("The corner of the sector that only this triangle has, at its right angle: xnZp, xpZp, xpZn or xnZn (n is the negative side, p the positive side of x and z). The two other corners are the ends of the diagonal.")] SectorEdge Corner,
    [property: Description("solid; portal (it opens into the other room of a floor or ceiling portal; drawn only when the portal has textured faces, as a water surface); or wall (the solid half of a diagonal wall, which has no floor and no ceiling).")] TriangleKind Kind,
    [property: Description("Its lowest corner, in units (256 per click), relative to the y of the room.")] int Lowest,
    [property: Description("Its highest corner, in units.")] int Highest,
    [property: Description("Whether it tilts so much that Lara slides on it: by more than 2 clicks across the sector along X or along Z, or in TombEngine by 36 degrees or more.")] bool IsSteep);

/// <summary>
/// The two triangles of the floor or the ceiling of a sector, as the room geometry draws them: each is a face with a texture of its own, and each can have its own height and slope, or
/// open into another room alone.
/// </summary>
/// <param name="First">The triangle of the first face (<see cref="SectorFace.Floor"/> or <see cref="SectorFace.Ceiling"/>).</param>
/// <param name="Second">The triangle of the second face (<see cref="SectorFace.Floor_Triangle2"/> or <see cref="SectorFace.Ceiling_Triangle2"/>).</param>
/// <param name="Difference">How they differ.</param>
/// <param name="IsOneFace">
/// Whether the room draws both as one square with the first face, so that both show its texture: a flat plane with no diagonal split. The surface of a portal with textured faces is
/// drawn so even where only one of its triangles is open.
/// </param>
/// <param name="Higher">
/// The face of the triangle that is higher than the other one, by the middle of each, or <see langword="null"/> when they are as high, when they are one face, and on a diagonal wall.
/// </param>
public sealed record SurfaceTriangles(
    [property: Description("The triangle of the first face (floor or ceiling).")] SurfaceTriangle First,
    [property: Description("The triangle of the second face (floor_Triangle2 or ceiling_Triangle2).")] SurfaceTriangle Second,
    [property: Description("How they differ: portal (one opens into another room, the other is solid), step (one is higher), slope (one is flat and the other sloped, or only one is steep), wall (one is the solid half of a diagonal wall) or none.")] TriangleDifference Difference,
    [property: Description("Whether the room draws both triangles as one square with the first face, so that one texture covers both. With the difference portal that is a water surface that also covers the solid triangle: split the surface with sectors.set-diagonal to texture the two apart.")] bool IsOneFace,
    [property: Description("The face of the higher triangle; null when neither is higher.")] SectorFace? Higher)
{
    /// <summary>Reads the two triangles of the floor or the ceiling of a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X, in the room.</param>
    /// <param name="z">The sector on Z, in the room.</param>
    /// <param name="floor"><see langword="true"/> for the floor, <see langword="false"/> for the ceiling.</param>
    /// <returns>The triangles, or <see langword="null"/> for a full wall, which has neither floor nor ceiling.</returns>
    public static SurfaceTriangles? Of(Room room, int x, int z, bool floor)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.IsFullWall)
            return null;

        SectorSurface surface = floor ? sector.Floor : sector.Ceiling;
        var position = new VectorInt2(x, z);
        Room.RoomConnectionInfo connection = floor ? room.GetFloorRoomConnectionInfo(position) : room.GetCeilingRoomConnectionInfo(position);
        bool isSplit = surface.DiagonalSplit != DiagonalSplit.None;
        bool alongXEqualsZ = AlongXEqualsZ(surface, connection.AnyType);

        // A diagonal split has its first face at the corner of the higher Z; a surface that is only cut along X = Z has it at the corner of the higher X.
        SectorEdge firstCorner = !alongXEqualsZ ? SectorEdge.XpZp : isSplit ? SectorEdge.XnZp : SectorEdge.XpZn;
        SectorEdge secondCorner = Opposite(firstCorner);

        (SurfaceTriangle first, Corners firstHeights) = Read(floor ? SectorFace.Floor : SectorFace.Ceiling, firstCorner);
        (SurfaceTriangle second, Corners secondHeights) = Read(floor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2, secondCorner);

        bool isOneFace = !isSplit && surface.IsQuad && connection.VisualType is Room.RoomConnectionType.NoPortal or Room.RoomConnectionType.FullPortal;

        bool hasHigher = !isOneFace && first.Kind != TriangleKind.Wall && second.Kind != TriangleKind.Wall && firstHeights.Sum != secondHeights.Sum;
        SectorFace? higher = !hasHigher ? null : firstHeights.Sum > secondHeights.Sum ? first.Face : second.Face;

        return new SurfaceTriangles(first, second, Compare(first, second, firstHeights, secondHeights), isOneFace, higher);

        (SurfaceTriangle, Corners) Read(SectorFace face, SectorEdge corner)
        {
            SurfaceHalf half = surface.HalfOf(face);
            (SectorEdge atLowX, SectorEdge atHighX) = alongXEqualsZ ? (SectorEdge.XnZn, SectorEdge.XpZp) : (SectorEdge.XnZp, SectorEdge.XpZn);
            var heights = new Corners(surface.GetHeight(corner, half), surface.GetHeight(atLowX, half), surface.GetHeight(atHighX, half));

            TriangleKind kind = sector.Type == SectorType.Wall && isSplit && corner == surface.DiagonalSplit.GetMainCorner() ? TriangleKind.Wall
                : IsOpen(connection.AnyType, corner) ? TriangleKind.Portal
                : TriangleKind.Solid;

            return (new SurfaceTriangle(face, corner, kind, heights.Lowest, heights.Highest, heights.IsSlide(room.Level.Settings.Engine.Sectors.SlideRule)), heights);
        }
    }

    // The diagonal that the room geometry cuts the surface along. A flat surface with a portal in one triangle is cut along the edge of the portal.
    private static bool AlongXEqualsZ(SectorSurface surface, Room.RoomConnectionType connection)
    {
        if (surface.DiagonalSplit != DiagonalSplit.None || !surface.IsQuad)
            return surface.SplitDirectionIsXEqualsZWithDiagonalSplit;

        return connection switch
        {
            Room.RoomConnectionType.TriangularPortalXnZp or Room.RoomConnectionType.TriangularPortalXpZn => true,
            Room.RoomConnectionType.TriangularPortalXpZp or Room.RoomConnectionType.TriangularPortalXnZn => false,
            _ => surface.SplitDirectionIsXEqualsZ
        };
    }

    private static bool IsOpen(Room.RoomConnectionType connection, SectorEdge corner)
    {
        return connection switch
        {
            Room.RoomConnectionType.FullPortal => true,
            Room.RoomConnectionType.TriangularPortalXnZn => corner == SectorEdge.XnZn,
            Room.RoomConnectionType.TriangularPortalXpZn => corner == SectorEdge.XpZn,
            Room.RoomConnectionType.TriangularPortalXnZp => corner == SectorEdge.XnZp,
            Room.RoomConnectionType.TriangularPortalXpZp => corner == SectorEdge.XpZp,
            _ => false
        };
    }

    private static TriangleDifference Compare(SurfaceTriangle first, SurfaceTriangle second, Corners firstHeights, Corners secondHeights)
    {
        if (first.Kind == TriangleKind.Wall || second.Kind == TriangleKind.Wall)
            return TriangleDifference.Wall;

        if (first.Kind != second.Kind)
            return TriangleDifference.Portal;

        if (firstHeights.AtLowX != secondHeights.AtLowX || firstHeights.AtHighX != secondHeights.AtHighX)
            return TriangleDifference.Step;

        return first.IsSteep != second.IsSteep || firstHeights.IsFlat != secondHeights.IsFlat ? TriangleDifference.Slope : TriangleDifference.None;
    }

    /// <summary>Gets the corner across a sector: the one that the triangle at <paramref name="corner"/> does not have.</summary>
    /// <param name="corner">The corner.</param>
    /// <returns>The opposite corner.</returns>
    internal static SectorEdge Opposite(SectorEdge corner)
    {
        return corner switch
        {
            SectorEdge.XnZp => SectorEdge.XpZn,
            SectorEdge.XpZp => SectorEdge.XnZn,
            SectorEdge.XpZn => SectorEdge.XnZp,
            _ => SectorEdge.XpZp
        };
    }

    // The heights of the three corners of a triangle: the one that it has alone, and the two on the diagonal.
    private readonly record struct Corners(int Own, int AtLowX, int AtHighX)
    {
        public int Lowest => Math.Min(Own, Math.Min(AtLowX, AtHighX));

        public int Highest => Math.Max(Own, Math.Max(AtLowX, AtHighX));

        public int Sum => Own + AtLowX + AtHighX;

        public bool IsFlat => Lowest == Highest;

        // The two sides at the own corner run along X and along Z, and the rule treats both axes alike.
        public bool IsSlide(Sector.SlopeCalculationMode rule) => SectorSurface.IsSlide(AtLowX - Own, AtHighX - Own, rule);
    }
}
