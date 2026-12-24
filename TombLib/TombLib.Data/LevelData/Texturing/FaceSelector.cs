#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Picks the faces of an area of a room that a <see cref="FaceRule"/> names, from the geometry that the room has built.
/// </summary>
/// <remarks>
/// The floor and the ceiling of a sector are two faces, one for each triangle; a flat or evenly sloped surface is drawn as one quad by the first face, and the second face is
/// not drawn. Without a slope filter both faces of every sector that is not a full wall are taken, drawn or not, as the Texture floor and Texture ceiling commands of the editor
/// do, so a texture stays in place when a quad is split later. With a slope filter a face is taken by the slope that it is drawn with; the second face of a quad goes with the
/// first. A wall face is taken only when the room draws it. The filters by portal and by half look at each triangle (<see cref="SurfaceTriangles"/>); a square that is open only in
/// one triangle but drawn as one face counts as open, because it shows the surface of the portal.
/// </remarks>
public static class FaceSelector
{
    private const float Tolerance = 0.001f;

    private static readonly SectorFace[] s_walls = [.. SectorFaceExtensions.GetWalls()];

    /// <summary>
    /// Picks the faces of an area that a rule names.
    /// </summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="area">The sectors, inside the room.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The faces, sector by sector (X first, then Z), in the order of the face ids within a sector.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The area is not inside the room.</exception>
    public static IReadOnlyList<SectorFaceIdentity> Select(Room room, RectangleInt2 area, FaceRule rule)
    {
        if (area.X0 < 0 || area.Y0 < 0 || area.X1 >= room.NumXSectors || area.Y1 >= room.NumZSectors || area.X0 > area.X1 || area.Y0 > area.Y1)
            throw new ArgumentOutOfRangeException(nameof(area), $"The area {area} is not inside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");

        var faces = new List<SectorFaceIdentity>();

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];

                if (rule.Surfaces.HasFlag(FaceSurfaces.Floor) && !sector.IsFullWall)
                    AddSurface(faces, room, x, z, floor: true, rule);

                if (rule.Surfaces.HasFlag(FaceSurfaces.Ceiling) && !sector.IsFullWall)
                    AddSurface(faces, room, x, z, floor: false, rule);

                if (rule.Surfaces.HasFlag(FaceSurfaces.Wall))
                    faces.AddRange(s_walls.Where(face => IsTaken(face, rule) && room.IsFaceDefined(x, z, face)).Select(face => new SectorFaceIdentity(x, z, face)));
            }
        }

        return faces;
    }

    /// <summary>
    /// Tells the slope of a drawn face from the positions of its vertices.
    /// </summary>
    /// <param name="vertices">The positions of the vertices of the face, at least three, in world units.</param>
    /// <param name="slideRule">The rule of the engine for a slope that Lara slides on (<see cref="Engines.SectorRules.SlideRule"/>).</param>
    /// <returns><see cref="FaceSlope.Flat"/>, <see cref="FaceSlope.Sloped"/> or <see cref="FaceSlope.Steep"/>.</returns>
    /// <exception cref="ArgumentException">There are fewer than three vertices.</exception>
    public static FaceSlope Classify(IReadOnlyList<Vector3> vertices, Sector.SlopeCalculationMode slideRule)
    {
        if (vertices.Count < 3)
            throw new ArgumentException("A face has at least three vertices.", nameof(vertices));

        float lowest = vertices.Min(static vertex => vertex.Y);
        float highest = vertices.Max(static vertex => vertex.Y);

        if (highest - lowest <= Tolerance)
            return FaceSlope.Flat;

        Vector3 normal = Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]);

        if (Math.Abs(normal.Y) <= Tolerance)
            return FaceSlope.Steep;

        // Heights are whole units, so rounding takes the error of the vertex positions off.
        double riseX = Math.Round(normal.X / normal.Y * Level.SectorSizeUnit);
        double riseZ = Math.Round(normal.Z / normal.Y * Level.SectorSizeUnit);

        return SectorSurface.IsSlide(riseX, riseZ, slideRule) ? FaceSlope.Steep : FaceSlope.Sloped;
    }

    /// <summary>
    /// Tells whether a face of a slope matches a slope filter.
    /// </summary>
    /// <param name="slope">The slope of the face: flat, sloped or steep.</param>
    /// <param name="filter">The filter.</param>
    /// <returns><see langword="true"/> when the filter takes the face.</returns>
    public static bool Matches(FaceSlope slope, FaceSlope filter)
    {
        return filter switch
        {
            FaceSlope.Flat => slope == FaceSlope.Flat,
            FaceSlope.Sloped => slope is FaceSlope.Sloped or FaceSlope.Steep,
            FaceSlope.Steep => slope == FaceSlope.Steep,
            _ => true
        };
    }

    private static void AddSurface(List<SectorFaceIdentity> faces, Room room, int x, int z, bool floor, FaceRule rule)
    {
        SectorFace first = floor ? SectorFace.Floor : SectorFace.Ceiling;
        SectorFace second = floor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;
        SurfaceTriangles? triangles = rule.Opening == FaceOpening.Any && rule.Half == FaceHalf.Any ? null : SurfaceTriangles.Of(room, x, z, floor);

        FaceSlope? firstSlope = rule.Slope == FaceSlope.Any ? FaceSlope.Any : ClassifyDrawn(room, x, z, first);
        FaceSlope? secondSlope = rule.Slope == FaceSlope.Any ? FaceSlope.Any : ClassifyDrawn(room, x, z, second) ?? firstSlope;

        if (firstSlope is { } slope && Matches(slope, rule.Slope) && IsTaken(triangles, triangles?.First, rule))
            faces.Add(new SectorFaceIdentity(x, z, first));

        if (secondSlope is { } otherSlope && Matches(otherSlope, rule.Slope) && IsTaken(triangles, triangles?.Second, rule))
            faces.Add(new SectorFaceIdentity(x, z, second));
    }

    // Whether the portal and half filters of a rule take a triangle. Without them the triangles are not read, and every triangle is taken.
    private static bool IsTaken(SurfaceTriangles? triangles, SurfaceTriangle? triangle, FaceRule rule)
    {
        if (triangles is null || triangle is null)
            return true;

        bool isOpen = triangle.Kind == TriangleKind.Portal || (triangles.IsOneFace && triangles.Difference == TriangleDifference.Portal);

        bool matchesOpening = rule.Opening switch
        {
            FaceOpening.Portal => isOpen,
            FaceOpening.Solid => !isOpen && triangle.Kind == TriangleKind.Solid,
            _ => true
        };

        return matchesOpening && rule.Half switch
        {
            FaceHalf.Higher => triangles.Higher == triangle.Face,
            FaceHalf.Lower => triangles.Higher is { } higher && higher != triangle.Face,
            _ => true
        };
    }

    private static FaceSlope? ClassifyDrawn(Room room, int x, int z, SectorFace face)
    {
        if (!room.RoomGeometry.VertexRangeLookup.TryGetValue(new SectorFaceIdentity(x, z, face), out VertexRange range) || range.Count < 3)
            return null;

        return Classify(room.RoomGeometry.VertexPositions.GetRange(range.Start, range.Count), room.Level.Settings.Engine.Sectors.SlideRule);
    }

    private static bool IsTaken(SectorFace face, FaceRule rule)
    {
        WallParts part = face.IsMiddleWall() ? WallParts.Middle : face.IsCeilingWall() ? WallParts.CeilingStep : WallParts.FloorStep;

        WallSides side = face.GetDirection() switch
        {
            Direction.PositiveZ => WallSides.PositiveZ,
            Direction.NegativeZ => WallSides.NegativeZ,
            Direction.PositiveX => WallSides.PositiveX,
            Direction.NegativeX => WallSides.NegativeX,
            _ => WallSides.Diagonal
        };

        return rule.Parts.HasFlag(part) && rule.Sides.HasFlag(side);
    }
}
