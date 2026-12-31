#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Rendering
{
    public enum SectorTexture
    {
        None,
        arrow_up,
        arrow_down,
        arrow_up_down,
        arrow_left,
        arrow_right,
        arrow_ne,
        arrow_nw,
        arrow_se,
        arrow_sw,
        arrow_ne_se,
        arrow_nw_se,
        arrow_nw_sw,
        arrow_sw_ne,
        cross,
        illegal_slope,
        slide_east,
        slide_east_flip,
        slide_north,
        slide_north_flip,
        slide_south,
        slide_south_flip,
        slide_west,
        slide_west_flip,
        texture_coord_out_of_bounds,
        texture_unavailable
    }

    public enum SelectionType
    {
        None,
        Selected,
        Highlight
    }

    public delegate SectorTextureResult SectorTextureGetDelegate(Room room, int x, int z, SectorFace face);

    public struct SectorTextureResult
    {
        public Vector4 Color;
        public Vector4 Overlay;
        public SectorTexture SectorTexture;
        public bool Selected;
        public bool Highlighted;
        public bool Dimmed;
        public bool Hidden;
    }

    public class SectorTextureDefault
    {
        public static SectorTextureDefault Default { get; } = new SectorTextureDefault();
        public SectorColoringInfo ColoringInfo = SectorColoringInfo.Default;
        public RectangleInt2 SelectionArea = new RectangleInt2(-1, -1, -1, -1);
        public RectangleInt2 HighlightArea = new RectangleInt2(-1, -1, -1, -1);
        public ArrowType SelectionArrow = ArrowType.EntireFace;
        public bool ProbeAttributesThroughPortals = true;
        public bool DrawIllegalSlopes = true;
        public bool DrawSeamCracks = false;
        public bool DrawSlideDirections = true;
        public bool HideHiddenRooms = true;

        // How much of the seam crack color a face takes: enough to be seen beside the others, and the color that the face has says still what it is.
        private const float SeamCrackTint = 0.35f;

        /// <summary>Gets the T-junctions of the rooms, checked again only when the geometry of a room or of a room beyond its portals changes.</summary>
        public SeamCache SeamCracks { get; } = new SeamCache();

        public static readonly HashSet<SectorColoringType> IgnoredHighlights = new HashSet<SectorColoringType>
        {
            SectorColoringType.Portal,
            SectorColoringType.BorderWall,
            SectorColoringType.Wall,
            SectorColoringType.Beetle,
            SectorColoringType.TriggerTriggerer
        };

        public static readonly HashSet<SectorColoringType> IgnoredHighlightsForFloor = new HashSet<SectorColoringType>
        {
            SectorColoringType.Portal,
            SectorColoringType.CeilingPortal,
            SectorColoringType.BorderWall,
            SectorColoringType.Wall,
            SectorColoringType.Beetle,
            SectorColoringType.TriggerTriggerer
        };

        public static readonly HashSet<SectorColoringType> IgnoredHighlightsForCeiling = new HashSet<SectorColoringType>
        {
            SectorColoringType.Portal,
            SectorColoringType.FloorPortal,
            SectorColoringType.BorderWall,
            SectorColoringType.Wall,
            SectorColoringType.Beetle,
            SectorColoringType.TriggerTriggerer
        };

        public SectorTextureResult Get(Room room, int x, int z, SectorFace face)
        {
            SectorTexture SectorTexture = SectorTexture.None;
            Vector4 Color;
            Vector4 Overlay = new Vector4();
            bool Dimmed = false;

            // Choose base color
            if (face.IsFloorWall())
            {
                Color = ColoringInfo.SectorColorScheme.ColorWallLower;

                if (room.Sectors[x, z].WallPortal != null)
                    Color = ColoringInfo.SectorColorScheme.ColorPortalFace;
            }
            else if (face.IsMiddleWall())
            {
                Color = ColoringInfo.SectorColorScheme.ColorWall;

                if (room.Sectors[x, z].WallPortal != null)
                    Color = ColoringInfo.SectorColorScheme.ColorPortalFace;
            }
            else if (face.IsCeilingWall())
            {
                Color = ColoringInfo.SectorColorScheme.ColorWallUpper;

                if (room.Sectors[x, z].WallPortal != null)
                    Color = ColoringInfo.SectorColorScheme.ColorPortalFace;
            }
            else if (face.IsFloor())
            {
                Color = ColoringInfo.GetFaceColor(room, x, z, ProbeAttributesThroughPortals, IgnoredHighlightsForFloor);

                if (room.Sectors[x, z].Floor.DiagonalSplit != DiagonalSplit.None)
                {
                    if ((room.Sectors[x, z].Floor.DiagonalSplit > DiagonalSplit.XpZp && face == SectorFace.Floor) ||
                        (room.Sectors[x, z].Floor.DiagonalSplit <= DiagonalSplit.XpZp && face == SectorFace.Floor_Triangle2))
                        Dimmed = true;
                }
            }
            else if (face.IsCeiling())
            {
                Color = ColoringInfo.GetFaceColor(room, x, z, ProbeAttributesThroughPortals, IgnoredHighlightsForCeiling);

                if (room.Sectors[x, z].Ceiling.DiagonalSplit != DiagonalSplit.None)
                {
                    if ((room.Sectors[x, z].Ceiling.DiagonalSplit > DiagonalSplit.XpZp && face == SectorFace.Ceiling) ||
                        (room.Sectors[x, z].Ceiling.DiagonalSplit <= DiagonalSplit.XpZp && face == SectorFace.Ceiling_Triangle2))
                        Dimmed = true;
                }
            }
            else
                throw new ArgumentOutOfRangeException($"Unknown {nameof(SectorFace)} encountered.");

            // Draw climbable walls
            Direction direction = face.GetDirection();
            RoomSectorPair lookupSector;

            switch (direction)
            {
                case Direction.PositiveZ:
                    lookupSector = room.ProbeLowestSector(x, z + 1, ProbeAttributesThroughPortals);
                    if (lookupSector.Sector != null && lookupSector.Sector.HasFlag(SectorFlags.ClimbNegativeZ))
                        Color = ColoringInfo.SectorColorScheme.ColorClimb;
                    break;
                case Direction.PositiveX:
                    lookupSector = room.ProbeLowestSector(x + 1, z, ProbeAttributesThroughPortals);
                    if (lookupSector.Sector != null && lookupSector.Sector.HasFlag(SectorFlags.ClimbNegativeX))
                        Color = ColoringInfo.SectorColorScheme.ColorClimb;
                    break;
                case Direction.NegativeZ:
                    lookupSector = room.ProbeLowestSector(x, z - 1, ProbeAttributesThroughPortals);
                    if (lookupSector.Sector != null && lookupSector.Sector.HasFlag(SectorFlags.ClimbPositiveZ))
                        Color = ColoringInfo.SectorColorScheme.ColorClimb;
                    break;
                case Direction.NegativeX:
                    lookupSector = room.ProbeLowestSector(x - 1, z, ProbeAttributesThroughPortals);
                    if (lookupSector.Sector != null && lookupSector.Sector.HasFlag(SectorFlags.ClimbPositiveX))
                        Color = ColoringInfo.SectorColorScheme.ColorClimb;
                    break;
            }

            // Draw seam cracks: a tint for the face whose edge a T-junction splits. The renderer draws the edge itself.
            if (DrawSeamCracks && SeamCracks.FacesOf(room).Contains(new SectorFaceIdentity(x, z, face)))
                Color = Vector4.Lerp(Color, ColoringInfo.SectorColorScheme.ColorSeamCrack, SeamCrackTint);

            // Draw slopes
            if (DrawSlideDirections && face.IsFloor())
            {
                var slopeDirection = SlideDirections.OfFloor(room, new VectorInt2(x, z))[face == SectorFace.Floor ? 0 : 1];
                bool flipped = room.Sectors[x, z].Floor.SplitDirectionIsXEqualsZWithDiagonalSplit;
                switch (slopeDirection)
                {
                    case Direction.PositiveX:
                        SectorTexture = flipped ? SectorTexture.slide_east_flip : SectorTexture.slide_east;
                        break;
                    case Direction.NegativeX:
                        SectorTexture = flipped ? SectorTexture.slide_west_flip : SectorTexture.slide_west;
                        break;
                    case Direction.PositiveZ:
                        SectorTexture = flipped ? SectorTexture.slide_north_flip : SectorTexture.slide_north;
                        break;
                    case Direction.NegativeZ:
                        SectorTexture = flipped ? SectorTexture.slide_south_flip : SectorTexture.slide_south;
                        break;
                }

                if (slopeDirection != Direction.None)
                    Overlay = ColoringInfo.SectorColorScheme.ColorSlideDirection;
            }

            // Draw illegal slopes
            if (DrawIllegalSlopes)
                if (face == SectorFace.Floor || face == SectorFace.Floor_Triangle2)
                    if (IllegalSlopes.IsAt(room, x, z))
                    {
                        SectorTexture = SectorTexture.illegal_slope;
                        Overlay = ColoringInfo.SectorColorScheme.ColorIllegalSlope;
                    }

            // Draw selection
            if (SelectionArea.Contains(new VectorInt2(x, z)))
            {
                Color = ColoringInfo.SectorColorScheme.ColorSelection; // Selection color
                Overlay = Color; // Overlay is the same as color if sector is selected

                var faceType = direction == Direction.None ? default : face.GetFaceType();
                SectorTexture = GetSelectionTexture(SelectionArrow, direction, faceType, room.Sectors[x, z].Floor.DiagonalSplit);
            }

            return new SectorTextureResult
            {
                Color = Color,
                Overlay = Overlay,
                SectorTexture = SectorTexture,
                Dimmed = Dimmed,
                Hidden = room.Properties.Hidden && HideHiddenRooms,
                Selected = (SelectionArea.Contains(new VectorInt2(x, z))),
                Highlighted = (HighlightArea.Contains(new VectorInt2(x, z)))
            };
        }

        /// <summary>Maps a selection handle to the overlay on a horizontal, vertical or diagonal face.</summary>
        public static SectorTexture GetSelectionTexture(ArrowType arrow, Direction direction, SectorFaceType faceType, DiagonalSplit split)
        {
            if (arrow is ArrowType.DiagonalNWSE or ArrowType.DiagonalNESW)
                return GetDiagonalSelectionTexture(arrow, direction, faceType, split);

            var texture = SectorTexture.None;

            if (direction == Direction.None)
            {
                switch (arrow)
                {
                    case ArrowType.EdgeN: texture = SectorTexture.arrow_up; break;
                    case ArrowType.EdgeE: texture = SectorTexture.arrow_right; break;
                    case ArrowType.EdgeS: texture = SectorTexture.arrow_down; break;
                    case ArrowType.EdgeW: texture = SectorTexture.arrow_left; break;
                    case ArrowType.CornerNW: texture = SectorTexture.arrow_nw; break;
                    case ArrowType.CornerNE: texture = SectorTexture.arrow_ne; break;
                    case ArrowType.CornerSE: texture = SectorTexture.arrow_se; break;
                    case ArrowType.CornerSW: texture = SectorTexture.arrow_sw; break;
                }
            }
            else
            {
                switch (direction)
                {
                    case Direction.PositiveZ:
                        switch (faceType)
                        {
                            case SectorFaceType.Floor:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_up; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;

                            case SectorFaceType.Ceiling:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_down; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;

                            case SectorFaceType.Wall:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_up_down; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;
                        }
                        break;

                    case Direction.PositiveX:
                        switch (faceType)
                        {
                            case SectorFaceType.Floor:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_up; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;

                            case SectorFaceType.Ceiling:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_down; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;

                            case SectorFaceType.Wall:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_up_down; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                }
                                break;
                        }
                        break;

                    case Direction.NegativeZ:
                        switch (faceType)
                        {
                            case SectorFaceType.Floor:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_up; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_nw; break;
                                }
                                break;

                            case SectorFaceType.Ceiling:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_down; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_sw; break;
                                }
                                break;

                            case SectorFaceType.Wall:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_up_down; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_nw_sw; break;
                                }
                                break;
                        }
                        break;

                    case Direction.NegativeX:
                        switch (faceType)
                        {
                            case SectorFaceType.Floor:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_ne; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_up; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_nw; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_ne; break;
                                }
                                break;

                            case SectorFaceType.Ceiling:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_se; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_down; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_sw; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_se; break;
                                }
                                break;

                            case SectorFaceType.Wall:
                                switch (arrow)
                                {
                                    case ArrowType.EdgeN: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.EdgeE: texture = SectorTexture.cross; break;
                                    case ArrowType.EdgeS: texture = SectorTexture.arrow_ne_se; break;
                                    case ArrowType.EdgeW: texture = SectorTexture.arrow_up_down; break;
                                    case ArrowType.CornerNW: texture = SectorTexture.arrow_nw_sw; break;
                                    case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                    case ArrowType.CornerSW: texture = SectorTexture.arrow_ne_se; break;
                                }
                                break;
                        }
                        break;

                    case Direction.Diagonal:
                        switch (faceType)
                        {
                            case SectorFaceType.Floor:
                                switch (split)
                                {
                                    case DiagonalSplit.XnZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_nw; break;
                                        }
                                        break;

                                    case DiagonalSplit.XnZn: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZn: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_ne; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_nw; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_ne; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;
                                }
                                break;

                            case SectorFaceType.Ceiling:
                                switch (split)
                                {
                                    case DiagonalSplit.XnZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_sw; break;
                                        }
                                        break;

                                    case DiagonalSplit.XnZn: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZn: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_se; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN:
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.EdgeS:
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_sw; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_se; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;
                                }
                                break;

                            case SectorFaceType.Wall:
                                switch (split)
                                {
                                    case DiagonalSplit.XnZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeS: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_nw_sw; break;
                                        }
                                        break;

                                    case DiagonalSplit.XnZn: //OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeS: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZn: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeS: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.arrow_ne_se; break;
                                        }
                                        break;

                                    case DiagonalSplit.XpZp: // OK
                                        switch (arrow)
                                        {
                                            case ArrowType.EdgeN: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.EdgeE: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeS: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.EdgeW: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.CornerNW: texture = SectorTexture.arrow_nw_sw; break;
                                            case ArrowType.CornerNE: texture = SectorTexture.cross; break;
                                            case ArrowType.CornerSE: texture = SectorTexture.arrow_ne_se; break;
                                            case ArrowType.CornerSW: texture = SectorTexture.cross; break;
                                        }
                                        break;
                                }
                                break;
                        }
                        break;
                }
            }

            return texture;
        }

        // A diagonal arrow moves two opposite corners. The face of a whole sector shows the double arrow along that diagonal; a side wall has one of the two corners, so it shows what the
        // arrow of that corner shows; a diagonal wall face shows the whole face when its ends are the two corners, and the cross when they are not.
        private static SectorTexture GetDiagonalSelectionTexture(ArrowType arrow, Direction direction, SectorFaceType faceType, DiagonalSplit split)
        {
            bool northWestToSouthEast = arrow == ArrowType.DiagonalNWSE;

            switch (direction)
            {
                case Direction.None:
                    return northWestToSouthEast ? SectorTexture.arrow_nw_se : SectorTexture.arrow_sw_ne;

                case Direction.Diagonal:
                    // The splits XpZp and XnZn cut along the diagonal from the north-west to the south-east corner.
                    bool sameDiagonal = (split is DiagonalSplit.XpZp or DiagonalSplit.XnZn) == northWestToSouthEast;
                    return sameDiagonal ? SectorTexture.None : SectorTexture.cross;

                default:
                    bool northOrWest = direction is Direction.PositiveZ or Direction.NegativeX;
                    bool northOrEast = direction is Direction.PositiveZ or Direction.PositiveX;
                    ArrowType corner = northWestToSouthEast
                        ? (northOrWest ? ArrowType.CornerNW : ArrowType.CornerSE)
                        : (northOrEast ? ArrowType.CornerNE : ArrowType.CornerSW);

                    return GetSelectionTexture(corner, direction, faceType, split);
            }
        }
    }
}
