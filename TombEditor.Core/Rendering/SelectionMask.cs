using System;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;

namespace TombEditor.Rendering;

/// <summary>
/// The selected sectors of a selection of any shape as the room shader reads them: one byte per sector of the bounds of the selection, row by row (Z, then X, both from the lowest), four
/// sectors to a word, the lowest byte first. The byte holds the part of the sector: <see cref="Selected"/>, and for a half also <see cref="Half"/>, <see cref="Ceiling"/> and its corner
/// (<see cref="CornerShift"/>), plus <see cref="DiagonalFaces"/> for the solid half of a diagonal wall, which the shader finds on the diagonal faces of the sector, and
/// <see cref="MovesWhole"/> when the arrow of the selection moves the half whole. In the geometry view an edge or a corner arrow moves the corners that both halves share, so there a half
/// is drawn as its whole sector, as the edit takes it.
/// </summary>
/// <remarks>
/// A face of a selected half is selected when it draws that half: in the geometry view the shader reads the half from the arrow index of the face (the halves of split floors and ceilings
/// have tiles of their own), in the texture views from <see cref="FaceHalfCode"/>, which the mesh keeps in the high bits of the blend mode byte.
/// </remarks>
internal static class SelectionMask
{
    /// <summary>The sectors in one word of the mask.</summary>
    public const int SectorsPerWord = 4;

    /// <summary>The sector is selected, whole or as a half.</summary>
    public const uint Selected = 1u;

    /// <summary>Only one diagonal half of the sector is selected.</summary>
    public const uint Half = 2u;

    /// <summary>The half is a half of the ceiling.</summary>
    public const uint Ceiling = 4u;

    /// <summary>Where the corner of the half (<see cref="SectorEdge"/>, two bits) starts.</summary>
    public const int CornerShift = 3;

    /// <summary>The half is the solid half of a diagonal wall, which has no floor or ceiling of its own: its diagonal faces show it.</summary>
    public const uint DiagonalFaces = 32u;

    /// <summary>
    /// The arrow of the selection is the whole face, which moves a selected half whole (<see cref="SectorHalf.RaisesDiagonalStep"/>): the half shows the plain selection colour instead of
    /// the picture of its tile, which tells what the whole face does to a sector that is selected whole.
    /// </summary>
    public const uint MovesWhole = 64u;

    /// <summary>The value of <see cref="FaceHalfCode"/> for a diagonal face.</summary>
    public const uint DiagonalFaceCode = 9u;

    /// <summary>
    /// Packs the sectors of a region.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <param name="room">The room of the region, to read its halves (<see cref="SectorRegion.Resolve"/>); <see langword="null"/> draws every half as its whole sector.</param>
    /// <param name="geometryArrow">
    /// The arrow of the selection in the geometry view, which draws a half as its whole sector for an edge or a corner arrow; <see langword="null"/> for the texture views, which draw
    /// every half as the half that texturing takes.
    /// </param>
    /// <returns>The words of the mask; at least one, so the buffer that holds them is never empty.</returns>
    public static uint[] Pack(SectorRegion region, Room? room, ArrowType? geometryArrow)
    {
        RectangleInt2 bounds = region.Bounds;

        if (region.IsEmpty)
            return [0u];

        int width = bounds.X1 - bounds.X0 + 1;
        int size = width * (bounds.Y1 - bounds.Y0 + 1);
        uint[] words = new uint[Math.Max(1, (size + SectorsPerWord - 1) / SectorsPerWord)];
        SectorRegion resolved = room is null ? region.Widened() : region.Resolve(room);

        foreach (SectorCell cell in resolved.Cells)
        {
            int index = (cell.Position.Y - bounds.Y0) * width + (cell.Position.X - bounds.X0);
            uint part = room is not null && cell.Part.IsHalf ? HalfByte(room.Sectors[cell.Position.X, cell.Position.Y], cell.Part, geometryArrow) : Selected;
            words[index / SectorsPerWord] |= part << (index % SectorsPerWord * 8);
        }

        return words;
    }

    /// <summary>
    /// Gets which half a face draws, as the texture views keep it in the mesh: 0 for a face that draws no half, 1 plus the half (bit 0 the ceiling, bits 1-2 the corner) for a floor or
    /// ceiling triangle of a split surface, and <see cref="DiagonalFaceCode"/> for a diagonal face.
    /// </summary>
    /// <param name="sector">The sector of the face.</param>
    /// <param name="face">The face.</param>
    /// <returns>The code, at most 15.</returns>
    public static uint FaceHalfCode(Sector sector, SectorFace face)
    {
        if (face.IsDiagonal())
            return DiagonalFaceCode;

        if (!face.IsNonWall())
            return 0u;

        SectorPart part = SectorHalf.FromFace(sector, face);

        if (!part.IsHalf)
            return 0u;

        return 1u + (part.Surface == SectorVerticalPart.WS ? 1u : 0u) + ((uint)part.Corner << 1);
    }

    // The byte of a selected half, which Resolve has checked against its sector.
    private static uint HalfByte(Sector sector, SectorPart part, ArrowType? geometryArrow)
    {
        if (geometryArrow is { } arrow && arrow != ArrowType.EntireFace)
            return Selected;

        uint value = Selected | Half | (part.Surface == SectorVerticalPart.WS ? Ceiling : 0u) | ((uint)part.Corner << CornerShift);

        if (geometryArrow == ArrowType.EntireFace)
            value |= MovesWhole;

        if (sector.Type == SectorType.Wall && SectorHalf.On(sector, part, part.Surface) == SplitHalf.Sloped)
            value |= DiagonalFaces;

        return value;
    }
}
