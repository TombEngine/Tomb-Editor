#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorCollision;

/// <summary>
/// The collision shape of a floor or ceiling of a sector, as both compilers read it: the heights with the ghost block, the diagonal the surface is split
/// along, and which of its two triangles are a portal or a wall. The heights are those of the first triangle at its three corners and of the second
/// triangle at its own corner; at the two corners on the diagonal the second triangle is higher by <see cref="DiagonalStepAtXn"/> and
/// <see cref="DiagonalStepAtXp"/>. Heights are in the unit of the <see cref="SectorShapeRules"/> the shape was read with, which also decide the shape of
/// the step half of a diagonal step, detached or not. The encoders of the engines (classic floor data words, TombEngine collision planes) build on this.
/// </summary>
internal readonly struct RoomSectorShape
{
    public readonly bool SplitDirectionIsXEqualsZ;
    public readonly bool SplitPortalFirst;
    public readonly bool SplitPortalSecond;
    public readonly bool SplitWallFirst;
    public readonly bool SplitWallSecond;
    public readonly int HeightXnZn;
    public readonly int HeightXnZp;
    public readonly int HeightXpZn;
    public readonly int HeightXpZp;

    /// <summary>Gets how much higher the second triangle is than the first at the corner of the diagonal on negative X.</summary>
    public readonly int DiagonalStepAtXn;

    /// <summary>Gets how much higher the second triangle is than the first at the corner of the diagonal on positive X.</summary>
    public readonly int DiagonalStepAtXp;

    /// <summary>
    /// Gets how the collision of the step half of a diagonal step differs from its drawn shape, because the engine's encoding cannot write that shape: under
    /// the classic rules the two triangles share the corner values on the diagonal, so they have one step for both ends of it.
    /// </summary>
    public readonly StepHalfApproximation StepHalfApproximation;

    /// <summary>
    /// Gets whether the surface is a diagonal step or wall whose step half has heights of its own (see <see cref="SectorSurface.StepHalfHasOwnHeights"/>).
    /// </summary>
    public readonly bool StepHalfHasOwnHeights;

    /// <summary>
    /// Gets whether the surface is a diagonal step whose step half has heights of its own and crosses the main half in the middle of the sector (<see cref="SectorSurface.HalvesCross"/>).
    /// A flat step half that a sloped main half crosses is a shape of older levels, whose warning is that of <see cref="StepHalfApproximation"/>. The halves of a diagonal wall do
    /// not cross, and a surface that is all portal has no collision to get wrong.
    /// </summary>
    public readonly bool HalvesCross;

    /// <summary>
    /// Gets whether the surface is a diagonal step whose halves cross exactly in the middle of the sector (<see cref="SectorSurface.HalvesCrossInTheMiddle"/>). A flat step half that a sloped
    /// main half crosses counts too: it makes the same planes.
    /// </summary>
    public readonly bool HalvesCrossInTheMiddle;

    /// <summary>Gets whether the diagonal is the one of a ghost block instead of a drawn one (<see cref="GhostBlockInstance.HasActingDiagonal"/>).</summary>
    public readonly bool IsGhostBlockDiagonal;

    /// <summary>Gets whether a fold or a step is drawn along the other line, which the diagonal of the ghost block replaces in the collision.</summary>
    public readonly bool ReplacesDrawnDiagonal;

    /// <summary>Reads a floor or ceiling of a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="floor">Whether to read the floor instead of the ceiling.</param>
    /// <param name="portalType">The traversable portal through the surface.</param>
    /// <param name="wall">Whether the sector is drawn as a wall.</param>
    /// <param name="rules">The rules of the engine.</param>
    public RoomSectorShape(Sector sector, bool floor, RoomConnectionType portalType, bool wall, SectorShapeRules rules)
    {
        IsGhostBlockDiagonal = sector.GhostBlock?.HasActingDiagonal(floor) == true;
        ReplacesDrawnDiagonal = sector.GhostBlock?.ReplacesDrawnDiagonal(floor) == true;

        // With a diagonal of the ghost block the surface of the collision is a step or a wall of its own, written as a drawn one of that shape is. Otherwise the offsets of the ghost block are
        // added to the drawn surface, which keeps its shape.
        bool isCollisionWall = wall || (IsGhostBlockDiagonal && sector.HasCollisionWall);
        SectorSurface collision = IsGhostBlockDiagonal ? sector.GetCollisionSurface(floor) : floor ? sector.Floor : sector.Ceiling;
        SectorSurface surface = rules.ToEngineUnits(collision);
        SectorSurface ghost = sector.HasGhostBlock && !IsGhostBlockDiagonal ? rules.ToEngineUnits(sector.GhostBlock.GetActingOffsets(floor)) : default;

        var heights = new ShapeHeights(surface.XnZn + ghost.XnZn, surface.XnZp + ghost.XnZp, surface.XpZn + ghost.XpZn, surface.XpZp + ghost.XpZp,
            StepAtXn: 0, StepAtXp: 0, StepHalfApproximation.None);

        SplitDirectionIsXEqualsZ = surface.SplitDirectionIsXEqualsZWithDiagonalSplit;

        switch (portalType)
        {
            case RoomConnectionType.NoPortal:
                SplitPortalFirst = false;
                SplitPortalSecond = false;
                break;
            case RoomConnectionType.FullPortal:
                SplitPortalFirst = true;
                SplitPortalSecond = true;
                break;
            case RoomConnectionType.TriangularPortalXnZn:
                SplitPortalFirst = true;
                SplitPortalSecond = false;
                SplitDirectionIsXEqualsZ = false;
                break;
            case RoomConnectionType.TriangularPortalXnZp:
                SplitPortalFirst = true;
                SplitPortalSecond = false;
                SplitDirectionIsXEqualsZ = true;
                break;
            case RoomConnectionType.TriangularPortalXpZp:
                SplitPortalFirst = false;
                SplitPortalSecond = true;
                SplitDirectionIsXEqualsZ = false;
                break;
            case RoomConnectionType.TriangularPortalXpZn:
                SplitPortalFirst = false;
                SplitPortalSecond = true;
                SplitDirectionIsXEqualsZ = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(portalType));
        }

        // The wall half of a diagonal wall is the triangle with the split corner: the first triangle when that corner is on negative X.
        switch (surface.DiagonalSplit)
        {
            case DiagonalSplit.None:
                SplitWallFirst = wall;
                SplitWallSecond = wall;
                break;
            case DiagonalSplit.XnZn:
            case DiagonalSplit.XnZp:
                SplitWallFirst = isCollisionWall;
                SplitWallSecond = false;
                heights = rules.ReadDiagonalStep(heights, surface, ghost, isCollisionWall);
                break;
            case DiagonalSplit.XpZn:
            case DiagonalSplit.XpZp:
                SplitWallFirst = false;
                SplitWallSecond = isCollisionWall;
                heights = rules.ReadDiagonalStep(heights, surface, ghost, isCollisionWall);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(sector));
        }

        HeightXnZn = heights.XnZn;
        HeightXnZp = heights.XnZp;
        HeightXpZn = heights.XpZn;
        HeightXpZp = heights.XpZp;
        DiagonalStepAtXn = heights.StepAtXn;
        DiagonalStepAtXp = heights.StepAtXp;
        StepHalfApproximation = heights.StepHalfApproximation;
        StepHalfHasOwnHeights = surface.StepHalfHasOwnHeights;

        bool hasCollisionStep = !isCollisionWall && !(SplitPortalFirst && SplitPortalSecond);
        HalvesCross = hasCollisionStep && collision.StepHalfDetached && collision.HalvesCross;
        HalvesCrossInTheMiddle = hasCollisionStep && collision.HalvesCrossInTheMiddle;
    }

    /// <summary>Reads the floor and the ceiling of a sector that is not a complete wall, each with the traversable portal through it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the sector in the room.</param>
    /// <param name="rules">The rules of the engine.</param>
    public static (RoomSectorShape Floor, RoomSectorShape Ceiling) Read(Room room, VectorInt2 position, SectorShapeRules rules)
    {
        Sector sector = room.GetSector(position);
        RoomConnectionType ceilingPortalType = PortalConnections.OfCeiling(room, position, true).TraversableType;

        return (ReadFloor(room, position, rules), new RoomSectorShape(sector, false, ceilingPortalType, sector.IsAnyWall, rules));
    }

    /// <summary>Reads the floor of a sector with the traversable portal through it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the sector in the room.</param>
    /// <param name="rules">The rules of the engine.</param>
    public static RoomSectorShape ReadFloor(Room room, VectorInt2 position, SectorShapeRules rules)
    {
        Sector sector = room.GetSector(position);
        return new RoomSectorShape(sector, true, PortalConnections.OfFloor(room, position, true).TraversableType, sector.IsAnyWall, rules);
    }

    /// <summary>Names the diagonal of the surface for a warning of a compiler.</summary>
    /// <param name="isCeiling">Whether the shape is that of the ceiling.</param>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the sector in the room.</param>
    public string DescribeStep(bool isCeiling, Room room, VectorInt2 position)
        => $"Diagonal {(isCeiling ? "ceiling" : "floor")} step {(IsGhostBlockDiagonal ? "of the ghost block " : string.Empty)}in room '{room}' at {position}";

    /// <summary>
    /// Describes a diagonal of a ghost block that a drawn one does not fit (<see cref="ReplacesDrawnDiagonal"/>), or gets <see langword="null"/>. It is no fault: the collision is the one of the
    /// ghost block.
    /// </summary>
    /// <param name="isCeiling">Whether the shape is that of the ceiling.</param>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the sector in the room.</param>
    public string? DescribeReplacedDiagonal(bool isCeiling, Room room, VectorInt2 position)
        => !ReplacesDrawnDiagonal ? null : $"The ghost block in room '{room}' at {position} cuts the {(isCeiling ? "ceiling" : "floor")} along the other diagonal than the drawn one. " +
            "The collision has one diagonal, which is the one of the ghost block, so the drawn fold or step is not in it.";

    /// <summary>Gets whether a traversable portal leads through the surface, through both triangles or one of them.</summary>
    public bool HasPortal => SplitPortalFirst || SplitPortalSecond;

    public int Max => Math.Max(Math.Max(HeightXnZn, HeightXnZp), Math.Max(HeightXpZn, HeightXpZp));
    public int Min => Math.Min(Math.Min(HeightXnZn, HeightXnZp), Math.Min(HeightXpZn, HeightXpZp));

    /// <summary>
    /// Gets the height that the classic engines have for the whole sector in the level file: the highest corner of a floor, or the lowest corner of a ceiling. On a diagonal step the second
    /// triangle counts as if it met the first one on the diagonal, because the file has the step between them as an offset.
    /// </summary>
    /// <param name="isCeiling">Whether the shape is that of the ceiling.</param>
    public int GetSectorHeight(bool isCeiling)
    {
        // The classic rules give both corners on the diagonal the same step.
        int heightXpZn = SplitDirectionIsXEqualsZ ? HeightXpZn - DiagonalStepAtXn : HeightXpZn;
        int heightXpZp = SplitDirectionIsXEqualsZ ? HeightXpZp : HeightXpZp - DiagonalStepAtXn;

        return isCeiling
            ? Math.Min(Math.Min(HeightXnZn, HeightXnZp), Math.Min(heightXpZn, heightXpZp))
            : Math.Max(Math.Max(HeightXnZn, HeightXnZp), Math.Max(heightXpZn, heightXpZp));
    }

    public bool IsFlat => HeightXnZp == HeightXnZn && HeightXpZn == HeightXnZn && HeightXpZp == HeightXnZn &&
        DiagonalStepAtXn == 0 && DiagonalStepAtXp == 0 && SplitPortalSecond == SplitPortalFirst && SplitWallFirst == SplitWallSecond;
    public bool IsSplit => HeightXnZn - HeightXnZp != HeightXpZn - HeightXpZp || HeightXnZn - HeightXpZn != HeightXnZp - HeightXpZp ||
        DiagonalStepAtXn != 0 || DiagonalStepAtXp != 0 || SplitPortalSecond != SplitPortalFirst || SplitWallFirst != SplitWallSecond;

    /// <summary>
    /// Gets the collision plane of a surface that is not split, in the form TombEngine reads: the tilt on X, the tilt on Z and the height at the middle of
    /// the sector, in engine coordinates (Y points down). The heights are read as world units, as the TombEngine rules give them.
    /// </summary>
    /// <param name="roomHeight">The height of the room, in world units.</param>
    public Vector3 GetPlane(int roomHeight)
    {
        return GetPlane(
            new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZp, Level.HalfSectorSizeUnit),
            new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZp, Level.HalfSectorSizeUnit),
            new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZn, -Level.HalfSectorSizeUnit));
    }

    /// <summary>
    /// Gets the collision plane of one triangle of a split surface, in the form TombEngine reads: the tilt on X, the tilt on Z and the height at the
    /// middle of the sector, in engine coordinates (Y points down). The heights are read as world units, as the TombEngine rules give them.
    /// </summary>
    /// <param name="positiveZ">Whether to get the triangle on the positive Z side of the diagonal (the first plane of the sector) instead of the
    /// one on the negative Z side (the second plane).</param>
    /// <param name="roomHeight">The height of the room, in world units.</param>
    public Vector3 GetSplitPlane(bool positiveZ, int roomHeight)
    {
        if (SplitDirectionIsXEqualsZ)
        {
            if (positiveZ)
            {
                return GetPlane(
                    new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZp, Level.HalfSectorSizeUnit),
                    new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZp, Level.HalfSectorSizeUnit),
                    new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZn, -Level.HalfSectorSizeUnit));
            }

            return GetPlane(
                new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZn, -Level.HalfSectorSizeUnit),
                new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZn - DiagonalStepAtXn, -Level.HalfSectorSizeUnit),
                new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZp - DiagonalStepAtXp, Level.HalfSectorSizeUnit));
        }

        if (positiveZ)
        {
            return GetPlane(
                new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZp, Level.HalfSectorSizeUnit),
                new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZn - DiagonalStepAtXp, -Level.HalfSectorSizeUnit),
                new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZp - DiagonalStepAtXn, Level.HalfSectorSizeUnit));
        }

        return GetPlane(
            new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZn, -Level.HalfSectorSizeUnit),
            new Vector3(-Level.HalfSectorSizeUnit, -roomHeight - HeightXnZp, Level.HalfSectorSizeUnit),
            new Vector3(Level.HalfSectorSizeUnit, -roomHeight - HeightXpZn, -Level.HalfSectorSizeUnit));
    }

    // The plane through three points as the tilt on X, the tilt on Z and the height at the origin, in engine coordinates.
    private static Vector3 GetPlane(Vector3 p1, Vector3 p2, Vector3 p3)
    {
        var plane = Plane.CreateFromVertices(p1, p2, p3);
        return new Vector3(-plane.Normal.X, -plane.Normal.Z, Vector3.Dot(plane.Normal, p1)) / plane.Normal.Y;
    }
}
