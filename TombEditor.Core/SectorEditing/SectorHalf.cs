using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.SectorEditing;

/// <summary>
/// The diagonal halves of split floors and ceilings as the selection and the tools see them: which half a picked face is, and what an edit of one surface does with the part of a sector that
/// a selection holds. A half moves and takes textures only by the rules that the engines already know for a diagonal step; every other edit takes the whole sector.
/// </summary>
public static class SectorHalf
{
    /// <summary>
    /// Gets the part of a sector that a picked face selects: the half of a split floor or ceiling that the face draws, the solid half of a diagonal wall for its diagonal faces (that half
    /// draws no floor or ceiling of its own), and the whole sector for any other face, including both triangles of a surface that is not flat but has no diagonal split.
    /// </summary>
    /// <param name="sector">The sector of the face.</param>
    /// <param name="face">The picked face.</param>
    /// <returns><see cref="SectorPart.Whole"/> or a half.</returns>
    public static SectorPart FromFace(Sector sector, SectorFace face)
    {
        if (face.IsNonWall())
        {
            SectorVerticalPart surface = face.IsFloor() ? SectorVerticalPart.QA : SectorVerticalPart.WS;
            DiagonalSplit split = SplitOf(sector, surface);

            return split == DiagonalSplit.None ? SectorPart.Whole : SectorPart.Half(split.GetOwnCorner(split.GetHalfOf(face)), surface);
        }

        if (face.IsDiagonal() && sector.Type == SectorType.Wall)
        {
            // The middle of the wall belongs to the floor, as the raise keys of a wall do.
            SectorVerticalPart surface = face.IsCeilingWall() ? SectorVerticalPart.WS : SectorVerticalPart.QA;
            DiagonalSplit split = SplitOf(sector, surface);

            if (split != DiagonalSplit.None)
                return SectorPart.Half(split.GetMainCorner(), surface);
        }

        return SectorPart.Whole;
    }

    /// <summary>
    /// Gets whether a face belongs to the step half of a split floor or ceiling: it draws that half, or it is a wall on one of the two sides of it. The wall along the diagonal and the middle of a wall
    /// belong to no half.
    /// </summary>
    /// <param name="sector">The sector of the face.</param>
    /// <param name="face">The face.</param>
    /// <returns><see langword="true"/> when the face belongs to the step half.</returns>
    public static bool IsOnStepHalf(Sector sector, SectorFace face)
    {
        SectorSurface surface = face.IsOnFloor() ? sector.Floor : sector.Ceiling;

        if (face.IsNonWall())
            return surface.HalfOf(face) == SurfaceHalf.Step;

        return (face.IsFloorWall() || face.IsCeilingWall()) && !face.IsDiagonal() && surface.HalfOf(face.GetDirection()) == SurfaceHalf.Step;
    }

    /// <summary>
    /// Gets the diagonal step flag of <see cref="SectorHeights.RaiseStepWise"/> for a raise of the whole face of a sector: a half raises that half (the level half is the diagonal step), and the
    /// key for the other diagonal half raises the other one. Without a half the flag is the key's, as before.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="part">The part of the sector that the selection holds.</param>
    /// <param name="surface">The surface that the raise changes.</param>
    /// <param name="otherDiagonalHalf">Whether the key for the other diagonal half was used.</param>
    /// <returns>Whether the raise moves the level half of the diagonal step.</returns>
    public static bool RaisesDiagonalStep(Sector sector, SectorPart part, SectorVerticalPart surface, bool otherDiagonalHalf)
    {
        if (part.HalfOn(sector, surface) is not { } half)
            return otherDiagonalHalf;

        return (half == SurfaceHalf.Step) != otherDiagonalHalf;
    }

    /// <summary>
    /// Gets the diagonal step flag of <see cref="SectorHeights.RaiseStepWise"/> for a drag of the whole face, which grabbed one triangle of a sector: a half moves itself, whichever triangle
    /// the drag grabbed, and any other part moves the triangle that matches the grabbed one, as before.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="part">The part of the sector that the selection holds.</param>
    /// <param name="surface">The surface that the drag changes.</param>
    /// <param name="grabbedDiagonalStep">Whether the drag grabbed the level half of a diagonal step (or a wall on its side), which moves the level half of a sector held whole.</param>
    /// <returns>Whether the drag moves the level half of the diagonal step.</returns>
    public static bool DragRaisesDiagonalStep(Sector sector, SectorPart part, SectorVerticalPart surface, bool grabbedDiagonalStep)
        => part.HalfOn(sector, surface) is { } half ? half == SurfaceHalf.Step : grabbedDiagonalStep;

    /// <summary>
    /// Gets whether texturing a floor or a ceiling of a sector applies to one of its two triangles: a half takes only its own triangle, anything else both.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="part">The part of the sector that the selection holds.</param>
    /// <param name="face">One of the faces <see cref="SectorFace.Floor"/>, <see cref="SectorFace.Floor_Triangle2"/>, <see cref="SectorFace.Ceiling"/> and <see cref="SectorFace.Ceiling_Triangle2"/>.</param>
    /// <returns><see langword="true"/> when the face takes the texture.</returns>
    public static bool TexturesFace(Sector sector, SectorPart part, SectorFace face)
    {
        SectorVerticalPart surface = face.IsFloor() ? SectorVerticalPart.QA : SectorVerticalPart.WS;

        if (part.HalfOn(sector, surface) is not { } half)
            return true;

        return SplitOf(sector, surface).GetHalfOf(face) == half;
    }

    private static DiagonalSplit SplitOf(Sector sector, SectorVerticalPart surface)
        => surface == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
}
