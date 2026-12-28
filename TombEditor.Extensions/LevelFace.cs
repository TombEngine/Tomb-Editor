using System;

namespace TombEditor.Extensions;

/// <summary>
/// Names a face of a sector. Two names of the same face are equal. A later version can add kinds of faces.
/// </summary>
/// <remarks>
/// The walls between two sectors belong to the sector whose floor is higher or whose ceiling is lower, and stand on its side towards the other one, from where they are seen.
/// </remarks>
public sealed record LevelFace
{
    private LevelFace(LevelFaceKind kind)
        => Kind = kind;

    /// <summary>Gets the whole floor, whether it is one face or two halves.</summary>
    public static LevelFace Floor { get; } = new(LevelFaceKind.Floor);

    /// <summary>Gets the whole ceiling, whether it is one face or two halves.</summary>
    public static LevelFace Ceiling { get; } = new(LevelFaceKind.Ceiling);

    /// <summary>Gets the kind.</summary>
    public LevelFaceKind Kind { get; }

    /// <summary>Gets the corner of the half of a floor or a ceiling, or <see cref="SectorCorner.None"/> for another face.</summary>
    public SectorCorner Half { get; private init; }

    /// <summary>Gets the side of the sector that a wall stands on, or <see langword="null"/> for another face.</summary>
    public SectorSide? Side { get; private init; }

    /// <summary>Gets the part of the side that a wall takes, or <see langword="null"/> for another face.</summary>
    public WallPart? Part { get; private init; }

    /// <summary>Gets the number of extra splits between a wall and its floor or ceiling: 0 for the piece next to it.</summary>
    public int Split { get; private init; }

    /// <summary>Names one half of a floor that is folded or has a diagonal step.</summary>
    /// <param name="corner">The corner of the sector that only this half has.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException">It is no corner.</exception>
    public static LevelFace FloorHalf(SectorCorner corner)
        => new(LevelFaceKind.Floor) { Half = CheckCorner(corner) };

    /// <summary>Names one half of a ceiling that is folded or has a diagonal step.</summary>
    /// <param name="corner">The corner of the sector that only this half has.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException">It is no corner.</exception>
    public static LevelFace CeilingHalf(SectorCorner corner)
        => new(LevelFaceKind.Ceiling) { Half = CheckCorner(corner) };

    /// <summary>Names a wall.</summary>
    /// <param name="side">The side of the sector that it stands on.</param>
    /// <param name="part">The part of the side.</param>
    /// <param name="split">
    /// The number of extra splits between the wall and its floor or ceiling: 0 for the piece next to it, 1 for the one beyond the first split, up to 8. The middle, and the back of a step, have only 0.
    /// </param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException">No sector can have such a wall.</exception>
    public static LevelFace Wall(SectorSide side, WallPart part, int split = 0)
    {
        if (!Enum.IsDefined(side))
            throw new ArgumentOutOfRangeException(nameof(side), side, "It is no side of a sector.");

        if (!Enum.IsDefined(part) || (part == WallPart.Middle && side == SectorSide.DiagonalBack))
            throw new ArgumentOutOfRangeException(nameof(part), part, "The side has no such part.");

        bool isWhole = part == WallPart.Middle || side == SectorSide.DiagonalBack;

        ArgumentOutOfRangeException.ThrowIfNegative(split);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(split, isWhole ? 0 : 8);

        return new LevelFace(LevelFaceKind.Wall) { Side = side, Part = part, Split = split };
    }

    private static SectorCorner CheckCorner(SectorCorner corner)
    {
        if (corner == SectorCorner.None || !Enum.IsDefined(corner))
            throw new ArgumentOutOfRangeException(nameof(corner), corner, "It is no corner of a sector.");

        return corner;
    }
}

/// <summary>
/// The kinds of faces. A later version can add some.
/// </summary>
public enum LevelFaceKind
{
    /// <summary>A floor or a half of it.</summary>
    Floor,

    /// <summary>A ceiling or a half of it.</summary>
    Ceiling,

    /// <summary>A wall.</summary>
    Wall
}

/// <summary>
/// The sides of a sector that a wall can stand on.
/// </summary>
public enum SectorSide
{
    /// <summary>The side of the greater Z.</summary>
    North,

    /// <summary>The side of the greater X.</summary>
    East,

    /// <summary>The side of the smaller Z.</summary>
    South,

    /// <summary>The side of the smaller X.</summary>
    West,

    /// <summary>The diagonal of a step or of a diagonal wall.</summary>
    Diagonal,

    /// <summary>The diagonal of a step whose halves cross, seen from the main half.</summary>
    DiagonalBack
}

/// <summary>
/// The parts of a wall.
/// </summary>
public enum WallPart
{
    /// <summary>Between the floor of the sector and the lower one beside it.</summary>
    BelowFloor,

    /// <summary>Between the floor and the ceiling of the sector beside it, where this sector is a wall.</summary>
    Middle,

    /// <summary>Between the ceiling of the sector and the higher one beside it.</summary>
    AboveCeiling
}

/// <summary>
/// A face and the texture on it.
/// </summary>
/// <param name="Face">The face.</param>
/// <param name="Texture">
/// The texture, one without a file (<see cref="PickedTexture.File"/>) for an invisible face, or <see langword="null"/> for a face without a texture. When the level has a default texture, a face without one gets it the next
/// time that the shape of its room changes.
/// </param>
public sealed record FaceTexture(LevelFace Face, PickedTexture? Texture)
{
    /// <summary>
    /// Gets whether the corners of the texture are those that the face holds, as they are when a level is read. Otherwise an edit fits the texture to the shape of the face, as the brush does: a triangle takes its half of
    /// it, and a wall with a sloped edge the part that it covers. Only one face can hold them, so <see cref="LevelFace.Floor"/> and <see cref="LevelFace.Ceiling"/> mean a surface without halves then.
    /// </summary>
    public bool IsFitted { get; init; }
}
