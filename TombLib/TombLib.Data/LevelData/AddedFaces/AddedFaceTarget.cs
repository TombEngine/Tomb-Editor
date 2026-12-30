#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// The face of a sector that added faces belong to: a wall, a floor or a ceiling as a whole, or one half of a floor or a ceiling with a diagonal step.
/// </summary>
/// <remarks>
/// Two triangles of a floor that only folds are one whole. The names of the triangles (<see cref="SectorFace.Floor_Triangle2"/>, <see cref="SectorFace.Ceiling_Triangle2"/>) are not used, because they
/// change places when a sector is turned; a half keeps its name.
/// </remarks>
public readonly record struct AddedFaceTarget
{
    /// <summary>Initializes a new instance of the <see cref="AddedFaceTarget"/> struct for a wall, or for a whole floor or ceiling.</summary>
    /// <param name="face">The wall, <see cref="SectorFace.Floor"/> or <see cref="SectorFace.Ceiling"/>.</param>
    /// <param name="half">The half of a floor or a ceiling with a diagonal step, or <see langword="null"/>.</param>
    /// <exception cref="ArgumentException">There is no such face, or it has no halves.</exception>
    public AddedFaceTarget(SectorFace face, SurfaceHalf? half = null)
    {
        if (!IsValid(face, half))
            throw new ArgumentException($"Added faces cannot belong to the face {face} with the half {half?.ToString() ?? "none"}.", nameof(face));

        Face = face;
        Half = half;
    }

    /// <summary>Gets the wall, <see cref="SectorFace.Floor"/> or <see cref="SectorFace.Ceiling"/>.</summary>
    public SectorFace Face { get; }

    /// <summary>Gets the half of a floor or a ceiling with a diagonal step, or <see langword="null"/> for a wall and for a surface without one.</summary>
    public SurfaceHalf? Half { get; }

    /// <summary>Gets a value indicating whether the face is a wall.</summary>
    public bool IsWall => Face.IsWall();

    /// <summary>Tells whether added faces can belong to a face.</summary>
    /// <param name="face">The face.</param>
    /// <param name="half">The half, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when they can.</returns>
    public static bool IsValid(SectorFace face, SurfaceHalf? half)
    {
        if (face >= SectorFace.Count || face is SectorFace.Floor_Triangle2 or SectorFace.Ceiling_Triangle2)
            return false;

        return half is null || (half <= SurfaceHalf.Step && !face.IsWall());
    }

    /// <summary>Gets the face that this one becomes when its sector is turned and mirrored.</summary>
    /// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
    /// <returns>The face after the change. A half stays the same half, because the diagonal turns with the sector.</returns>
    internal AddedFaceTarget Transform(RectTransformation transformation)
    {
        if (!Face.IsNonDiagonalWall())
            return this;

        Direction direction = Face.GetDirection();

        if (transformation.MirrorX && direction is Direction.PositiveX or Direction.NegativeX)
            direction = direction == Direction.PositiveX ? Direction.NegativeX : Direction.PositiveX;

        for (int i = 0; i < transformation.QuadrantRotation; i++)
        {
            direction = direction switch
            {
                Direction.PositiveX => Direction.PositiveZ,
                Direction.PositiveZ => Direction.NegativeX,
                Direction.NegativeX => Direction.NegativeZ,
                _ => Direction.PositiveX
            };
        }

        return new AddedFaceTarget(GetWall(direction));
    }

    // The wall of the same part on another side.
    private SectorFace GetWall(Direction direction) => Face.GetVertical() switch
    {
        null => SectorFaceExtensions.GetMiddleFace(direction),
        SectorVerticalPart.QA => SectorFaceExtensions.GetQaFace(direction),
        SectorVerticalPart.WS => SectorFaceExtensions.GetWsFace(direction),
        { } part when part.IsExtraFloorSplit() => SectorFaceExtensions.GetExtraFloorSplitFace(direction, part.GetExtraSplitIndex()),
        { } part => SectorFaceExtensions.GetExtraCeilingSplitFace(direction, part.GetExtraSplitIndex())
    };
}
