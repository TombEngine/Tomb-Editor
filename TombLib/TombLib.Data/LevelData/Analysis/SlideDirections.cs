#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorCollision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Tells which way Lara slides on the floor of a sector in the game of the level. The answer comes from the collision that the level compiler writes (<see cref="RoomSectorShape"/>) and not from the
/// drawn floor, so it has the rounding to whole clicks, the ghost block and the steps that an engine cannot hold as they are drawn.
/// </summary>
/// <remarks>
/// Every engine turns her to one of the four axis directions, down the steeper one, and along X when both are alike. The classic engines and TRX compare whole clicks (<c>TestLaraSlide</c>,
/// <c>Lara_Col_TestSlide</c>). TombEngine rounds the tilts to whole sectors first (<c>GetLegacySlideHeadingAngle</c>), so a floor that is steeper along Z can slide along X there.
/// The rule for the original TR1 and TR2 and for the original TRNG library is taken from the later sources (TR3, TR4 and TRX) and is not proven.
/// </remarks>
public static class SlideDirections
{
    // The corners of a surface that is split are 4-bit numbers of clicks above the lowest one in the classic floor data.
    private const int HighestTriangleCorner = 15;

    // The classic engines and TRX take the floor under Lara for flat while she is more than two clicks above the height that the sector has in the level file.
    private const int ReachOfTilt = 2;

    /// <summary>Gets the direction in which Lara slides on each face of the floor of a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <returns>
    /// The directions by face: index 0 is <see cref="SectorFace.Floor"/> and index 1 is <see cref="SectorFace.Floor_Triangle2"/>, which a floor of one face does not have.
    /// <see cref="Direction.None"/> is no slide.
    /// </returns>
    public static Direction[] OfFloor(Room room, VectorInt2 position)
    {
        SectorRules rules = room.Level.Settings.Engine.Sectors;

        if (room.Properties.Type == RoomType.Quicksand && !rules.HasSlidesInQuicksand)
            return [Direction.None, Direction.None];

        if (SurfaceTriangles.Of(room, position.X, position.Y, floor: true) is not { } drawn)
            return [Direction.None, Direction.None]; // A full wall

        bool isTombEngine = rules.SlideRule == Sector.SlopeCalculationMode.TombEngine;
        RoomSectorShape shape = RoomSectorShape.ReadFloor(room, position, isTombEngine ? SectorShapeRules.TombEngine : SectorShapeRules.OfClassic(rules));

        (Direction first, Direction second) = isTombEngine ? OfPlanes(shape) : rules.HasTriangles ? OfCorners(shape) : OfOneSlope(shape);

        // Nothing slides on a wall, or where the floor is open: there the floor of the room below counts.
        bool isOpenAsOne = shape.HasPortal && !rules.HasTriangles;

        if (shape.SplitWallFirst || shape.SplitPortalFirst || isOpenAsOne)
            first = Direction.None;

        if (shape.SplitWallSecond || shape.SplitPortalSecond || isOpenAsOne)
            second = Direction.None;

        return ToFaces(drawn, shape, first, second);
    }

    // The triangles of the shape are the one with a corner of the lower X and the one with a corner of the higher X; the faces have an order of their own (SurfaceTriangles).
    private static Direction[] ToFaces(SurfaceTriangles drawn, RoomSectorShape shape, Direction first, Direction second)
    {
        Direction either = first != Direction.None ? first : second;

        if (drawn.IsOneFace)
            return [either, Direction.None];

        // A ghost block can cut the floor along the other diagonal, so that each face lies over both triangles.
        bool isDrawnAlongXEqualsZ = drawn.First.Corner is SectorEdge.XnZp or SectorEdge.XpZn;

        if (shape.SplitDirectionIsXEqualsZ != isDrawnAlongXEqualsZ)
            return [either, either];

        return drawn.First.Corner is SectorEdge.XnZp or SectorEdge.XnZn ? [first, second] : [second, first];
    }

    // One slope for the whole floor, as TR1 and TR2 have it: it is taken from the three corners beside the one of the lower X and Z.
    private static (Direction First, Direction Second) OfOneSlope(RoomSectorShape shape)
    {
        Direction slide = OfClicks(shape.HeightXpZn - shape.HeightXnZn, shape.HeightXnZp - shape.HeightXnZn);
        return (slide, slide);
    }

    // The corner values and the offsets of the two triangles, as the floor data from TR3 on and the triangles of TRX have them.
    private static (Direction First, Direction Second) OfCorners(RoomSectorShape shape)
    {
        if (!shape.IsSplit)
            return OfOneSlope(shape);

        // The second triangle is written lower by the step, with an offset that raises it again.
        int step = shape.DiagonalStepAtXn;
        int xnZn = shape.HeightXnZn;
        int xnZp = shape.HeightXnZp;
        int xpZn = shape.SplitDirectionIsXEqualsZ ? shape.HeightXpZn - step : shape.HeightXpZn;
        int xpZp = shape.SplitDirectionIsXEqualsZ ? shape.HeightXpZp : shape.HeightXpZp - step;

        int lowest = Math.Min(Math.Min(xnZn, xnZp), Math.Min(xpZn, xpZp));
        int highest = Math.Max(Math.Max(xnZn, xnZp), Math.Max(xpZn, xpZp));

        int lowestOfSecond = step + (shape.SplitDirectionIsXEqualsZ
            ? Math.Min(xpZn, Math.Min(xnZn, xpZp))
            : Math.Min(xpZp, Math.Min(xnZp, xpZn)));

        (xnZn, xnZp, xpZn, xpZp) = (Value(xnZn), Value(xnZp), Value(xpZn), Value(xpZp));

        Direction first = shape.SplitDirectionIsXEqualsZ
            ? OfClicks(xpZp - xnZp, xnZp - xnZn)
            : OfClicks(xpZn - xnZn, xnZp - xnZn);

        Direction second = shape.SplitDirectionIsXEqualsZ
            ? OfClicks(xpZn - xnZn, xpZp - xpZn)
            : OfClicks(xpZp - xnZp, xpZp - xpZn);

        // The height of the sector is that of the highest corner without the step, so a second triangle that is raised far enough is out of reach of its own tilt.
        return (first, lowestOfSecond >= highest + ReachOfTilt ? Direction.None : second);

        int Value(int height) => Math.Min(height - lowest, HighestTriangleCorner);
    }

    // A plane for each triangle, as TombEngine has it.
    private static (Direction First, Direction Second) OfPlanes(RoomSectorShape shape)
    {
        if (!shape.IsSplit)
        {
            Direction slide = OfPlane(shape.GetPlane(roomHeight: 0));
            return (slide, slide);
        }

        bool isFirstAtHighZ = shape.SplitDirectionIsXEqualsZ;
        return (OfPlane(shape.GetSplitPlane(isFirstAtHighZ, roomHeight: 0)), OfPlane(shape.GetSplitPlane(!isFirstAtHighZ, roomHeight: 0)));
    }

    /// <summary>Gets the direction of a slide in the classic engines and TRX.</summary>
    /// <param name="riseX">The rise of the floor over a sector along X, in clicks.</param>
    /// <param name="riseZ">The rise of the floor over a sector along Z, in clicks.</param>
    /// <returns>The direction, or <see cref="Direction.None"/> when she does not slide.</returns>
    internal static Direction OfClicks(int riseX, int riseZ)
        => SectorSurface.IsSlide(Clicks.ToWorld(riseX), Clicks.ToWorld(riseZ), Sector.SlopeCalculationMode.Legacy) ? DownTheSteeperAxis(riseX, riseZ) : Direction.None;

    /// <summary>Gets the direction of a slide in TombEngine.</summary>
    /// <param name="plane">The plane of the floor as the level file has it: how far it falls over one unit along X and along Z (<see cref="RoomSectorShape.GetPlane(int)"/>).</param>
    /// <returns>The direction, or <see cref="Direction.None"/> when she does not slide.</returns>
    /// <remarks>
    /// The engine makes a normal of length 1 of the plane (<c>ConvertFakePlaneToPlane</c>) and the tilts out of the normal again (<c>GetSurfaceTilt</c>), both with single precision. A tilt of one and
    /// a half sectors can come out a little lower and is rounded down then, so the same steps are taken here: a floor that rises 5 clicks along X and 6 along Z slides along X.
    /// </remarks>
    internal static Direction OfPlane(Vector3 plane)
    {
        if (!SectorSurface.IsSlide(plane.X * Level.SectorSizeUnit, plane.Y * Level.SectorSizeUnit, Sector.SlopeCalculationMode.TombEngine))
            return Direction.None;

        float length = MathF.Sqrt(plane.X * plane.X + 1.0f + plane.Y * plane.Y);
        float normalY = -1.0f / length;
        float scale = 1.0f / normalY;

        return DownTheSteeperAxis(RiseInSectors(plane.X), RiseInSectors(plane.Y));

        int RiseInSectors(float slope)
        {
            float normal = slope / length;
            float scaled = normal * scale;

            return (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
        }
    }

    // The sources give the direction as an angle of Lara: along X unless the tilt along Z is the greater one.
    private static Direction DownTheSteeperAxis(int riseX, int riseZ)
    {
        if (Math.Abs(riseZ) > Math.Abs(riseX))
            return riseZ > 0 ? Direction.NegativeZ : Direction.PositiveZ;

        return riseX > 0 ? Direction.NegativeX : Direction.PositiveX;
    }
}
