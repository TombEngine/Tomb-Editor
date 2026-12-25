using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

namespace TombEditor.SectorEditing;

/// <summary>Which keys move the point of a <see cref="HalfMarker"/>.</summary>
public enum HalfMarkerKeys
{
    /// <summary>The raise keys of the surface: Q/A for the floor, W/S for the ceiling.</summary>
    Raise,

    /// <summary>The keys for the other diagonal half: Y/H for the floor, U/J for the ceiling.</summary>
    OtherDiagonalHalf
}

/// <summary>
/// A point of a split floor or ceiling that a key moves with the selection arrow: the corner of a half, at the height of that half there.
/// </summary>
/// <param name="X">The X of the sector in the room.</param>
/// <param name="Z">The Z of the sector in the room.</param>
/// <param name="Surface">The floor (<see cref="SectorVerticalPart.QA"/>) or the ceiling (<see cref="SectorVerticalPart.WS"/>).</param>
/// <param name="Corner">The corner of the sector.</param>
/// <param name="Half">The half whose point it is.</param>
/// <param name="Height">The height of the half at the corner, in world units relative to the room.</param>
/// <param name="Keys">The keys that move the point.</param>
public readonly record struct HalfMarker(int X, int Z, SectorVerticalPart Surface, SectorEdge Corner, SurfaceHalf Half, int Height, HalfMarkerKeys Keys);

/// <summary>
/// The points that the keys would move on the split sectors of a selection, so that the 3D view can show them while an edge, corner or diagonal arrow is selected; the arrow tiles show
/// only one picture per half. A whole face needs no markers: the whole half moves. A surface with no split has no halves: its arrow tile shows what the raise keys move.
/// </summary>
public static class HalfMarkers
{
    /// <summary>
    /// How far the 3D view draws a marker in from its corner, along both sides of the sector toward its middle, as a part of the sector's side, so that the markers of neighbouring
    /// sectors do not meet.
    /// </summary>
    public const float Inset = 1.0f / 8.0f;

    /// <summary>
    /// Lists the points that the raise keys and the keys for the other diagonal half move, for each split floor and ceiling of the selection; a selected half lists those of its
    /// surface only. The open floor of a diagonal wall is its step half; the solid half has no surface to show, so it lists nothing.
    /// </summary>
    /// <param name="room">The room of the selection.</param>
    /// <param name="region">The selected sectors, whole or as diagonal halves.</param>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <returns>The points; none for the whole face.</returns>
    public static IEnumerable<HalfMarker> Of(Room room, SectorRegion region, ArrowType arrow)
    {
        if (arrow == ArrowType.EntireFace)
            yield break;

        bool keepsSteps = SectorArrowEdit.KeepsSteps(region);

        foreach (SectorCell cell in region.Resolve(room).Cells)
        {
            if (cell.Position.X < 0 || cell.Position.Y < 0 || cell.Position.X >= room.NumXSectors || cell.Position.Y >= room.NumZSectors)
                continue;

            Sector sector = room.Sectors[cell.Position.X, cell.Position.Y];

            foreach (SectorVerticalPart surface in (SectorVerticalPart[])[SectorVerticalPart.QA, SectorVerticalPart.WS])
            {
                if (cell.Part.IsHalf && cell.Part.Surface != surface)
                    continue;

                SectorSurface heights = surface == SectorVerticalPart.QA ? sector.Floor : sector.Ceiling;

                if (heights.DiagonalSplit == DiagonalSplit.None)
                    continue;

                foreach (HalfMarkerKeys keys in (HalfMarkerKeys[])[HalfMarkerKeys.Raise, HalfMarkerKeys.OtherDiagonalHalf])
                {
                    bool step = SectorHalf.RaisesDiagonalStep(sector, cell.Part, surface, keys == HalfMarkerKeys.OtherDiagonalHalf);
                    SurfaceHalf half = step ? SurfaceHalf.Step : SurfaceHalf.Main;

                    if (half == SurfaceHalf.Main && sector.Type == SectorType.Wall)
                        continue;

                    bool isKept = keepsSteps && keys == HalfMarkerKeys.Raise && sector.Type != SectorType.Wall;
                    SectorCorners moved = isKept
                        ? SectorArrowEdit.MovedCornersOfKeptStep(arrow, heights.DiagonalSplit)
                        : SectorArrowEdit.MovedCorners(arrow, heights.DiagonalSplit, half);

                    for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                    {
                        if ((moved & corner.ToCorners()) != 0)
                            yield return new HalfMarker(cell.Position.X, cell.Position.Y, surface, corner, half, heights.GetHeight(corner, half), keys);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Gets the corners of the step halves of a sector that are detached, for the views that mark them: the own corner of the step half of the floor and of the ceiling.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The floor's corner and the ceiling's corner; <see langword="null"/> for a surface whose step half is not detached.</returns>
    public static (SectorEdge? Floor, SectorEdge? Ceiling) DetachedStepCorners(Sector sector)
    {
        SectorEdge? floor = sector.Floor.StepHalfDetached ? sector.Floor.DiagonalSplit.GetApex() : null;
        SectorEdge? ceiling = sector.Ceiling.StepHalfDetached ? sector.Ceiling.DiagonalSplit.GetApex() : null;
        return (floor, ceiling);
    }
}
