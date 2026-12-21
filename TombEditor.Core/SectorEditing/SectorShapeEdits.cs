using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.SectorEditing;

/// <summary>
/// The edits of the shape of the sectors of a region: the split diagonal of a floor or a ceiling, the diagonal steps and the diagonal walls, and whether a sector is a floor or a wall. They
/// change the sectors only; the caller records the undo step, rebuilds the geometry and announces the change.
/// </summary>
public static class SectorShapeEdits
{
    /// <summary>Turns the split diagonal of the floor of the sectors of a region that have no diagonal step; a quad floor whose ghost block floor is a quad too stays.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void FlipFloorSplit(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Floor.DiagonalSplit == DiagonalSplit.None &&
                    (!room.Sectors[x, z].Floor.IsQuad || !(room.Sectors[x, z].HasGhostBlock && room.Sectors[x, z].GhostBlock.Floor.IsQuad)))
                {
                    room.Sectors[x, z].Floor.SplitDirectionToggled = !room.Sectors[x, z].Floor.SplitDirectionToggled;
                }
            }
        }
    }

    /// <summary>Turns the split diagonal of the ceiling of the sectors of a region that have no diagonal step; a quad ceiling whose ghost block ceiling is a quad too stays.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void FlipCeilingSplit(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Ceiling.DiagonalSplit == DiagonalSplit.None &&
                    (!room.Sectors[x, z].Ceiling.IsQuad || !(room.Sectors[x, z].HasGhostBlock && room.Sectors[x, z].GhostBlock.Ceiling.IsQuad)))
                {
                    room.Sectors[x, z].Ceiling.SplitDirectionToggled = !room.Sectors[x, z].Ceiling.SplitDirectionToggled;
                }
            }
        }
    }

    /// <summary>
    /// Gives the floor of the sectors of a region a diagonal step at its highest corner, or turns an existing step by a quarter on a floor sector. The sectors become floors; border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetDiagonalFloorSplit(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Type == SectorType.BorderWall)
                    continue;

                if (room.Sectors[x, z].Floor.DiagonalSplit != DiagonalSplit.None)
                {
                    if (room.Sectors[x, z].Type == SectorType.Floor)
                        room.Sectors[x, z].Transform(new RectTransformation { QuadrantRotation = -1 }, true);
                }
                else
                {
                    // Now try to guess the floor split
                    int maxHeight = int.MinValue;
                    byte theCorner = 0;

                    if (room.Sectors[x, z].Floor.XnZp > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XnZp;
                        theCorner = 0;
                    }

                    if (room.Sectors[x, z].Floor.XpZp > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XpZp;
                        theCorner = 1;
                    }

                    if (room.Sectors[x, z].Floor.XpZn > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XpZn;
                        theCorner = 2;
                    }

                    if (room.Sectors[x, z].Floor.XnZn > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XnZn;
                        theCorner = 3;
                    }

                    switch(theCorner)
                    {
                        case 0:
                            room.Sectors[x, z].Floor.XpZp = maxHeight;
                            room.Sectors[x, z].Floor.XnZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XnZp;
                            break;
                        case 1:
                            room.Sectors[x, z].Floor.XnZp = maxHeight;
                            room.Sectors[x, z].Floor.XpZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XpZp;
                            break;
                        case 2:
                            room.Sectors[x, z].Floor.XpZp = maxHeight;
                            room.Sectors[x, z].Floor.XnZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XpZn;
                            break;
                        case 3:
                            room.Sectors[x, z].Floor.XnZp = maxHeight;
                            room.Sectors[x, z].Floor.XpZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XnZn;
                            break;
                    }
                    room.Sectors[x, z].Floor.JoinStepHalf();
                    room.Sectors[x, z].Floor.SplitDirectionToggled = false;
                    room.Sectors[x, z].FixHeights();
                }
                room.Sectors[x, z].Type = SectorType.Floor;
            }
    }

    /// <summary>
    /// Gives the ceiling of the sectors of a region a diagonal step at its lowest corner, or turns an existing step by a quarter on a floor sector. The sectors become floors; border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetDiagonalCeilingSplit(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Type == SectorType.BorderWall)
                    continue;

                if (room.Sectors[x, z].Ceiling.DiagonalSplit != DiagonalSplit.None)
                {
                    if (room.Sectors[x, z].Type == SectorType.Floor)
                        room.Sectors[x, z].Transform(new RectTransformation { QuadrantRotation = -1 }, false);
                }
                else
                {
                    // Now try to guess the floor split
                    int minHeight = int.MaxValue;
                    byte theCorner = 0;

                    if (room.Sectors[x, z].Ceiling.XnZp < minHeight)
                    {
                        minHeight = room.Sectors[x, z].Ceiling.XnZp;
                        theCorner = 0;
                    }

                    if (room.Sectors[x, z].Ceiling.XpZp < minHeight)
                    {
                        minHeight = room.Sectors[x, z].Ceiling.XpZp;
                        theCorner = 1;
                    }

                    if (room.Sectors[x, z].Ceiling.XpZn < minHeight)
                    {
                        minHeight = room.Sectors[x, z].Ceiling.XpZn;
                        theCorner = 2;
                    }

                    if (room.Sectors[x, z].Ceiling.XnZn < minHeight)
                    {
                        minHeight = room.Sectors[x, z].Ceiling.XnZn;
                        theCorner = 3;
                    }

                    switch(theCorner)
                    {
                        case 0:
                            room.Sectors[x, z].Ceiling.XpZp = minHeight;
                            room.Sectors[x, z].Ceiling.XnZn = minHeight;
                            room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.XnZp;
                            break;
                        case 1:
                            room.Sectors[x, z].Ceiling.XnZp = minHeight;
                            room.Sectors[x, z].Ceiling.XpZn = minHeight;
                            room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.XpZp;
                            break;
                        case 2:
                            room.Sectors[x, z].Ceiling.XpZp = minHeight;
                            room.Sectors[x, z].Ceiling.XnZn = minHeight;
                            room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.XpZn;
                            break;
                        case 3:
                            room.Sectors[x, z].Ceiling.XnZp = minHeight;
                            room.Sectors[x, z].Ceiling.XpZn = minHeight;
                            room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
                            break;
                    }
                    room.Sectors[x, z].Ceiling.JoinStepHalf();
                    room.Sectors[x, z].Ceiling.SplitDirectionToggled = false;
                    room.Sectors[x, z].FixHeights();
                }
                room.Sectors[x, z].Type = SectorType.Floor;
            }
    }

    /// <summary>
    /// Makes the sectors of a region diagonal walls along the step of their floor, at the highest floor corner when the floor has no step, or turns an existing diagonal wall by a quarter.
    /// Border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetDiagonalWall(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Type == SectorType.BorderWall)
                    continue;

                if (room.Sectors[x, z].Floor.DiagonalSplit != DiagonalSplit.None)
                {
                    if (room.Sectors[x, z].Type == SectorType.Wall)
                        room.Sectors[x, z].Transform(new RectTransformation { QuadrantRotation = -1 }, null);
                    else
                    {
                        if (room.Sectors[x, z].Ceiling.DiagonalSplit != room.Sectors[x, z].Floor.DiagonalSplit)
                            room.Sectors[x, z].Ceiling.JoinStepHalf();

                        room.Sectors[x, z].Ceiling.DiagonalSplit = room.Sectors[x, z].Floor.DiagonalSplit;
                    }
                }
                else
                {
                    // Now try to guess the floor split
                    int maxHeight = int.MinValue;
                    byte theCorner = 0;

                    if (room.Sectors[x, z].Floor.XnZp > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XnZp;
                        theCorner = 0;
                    }

                    if (room.Sectors[x, z].Floor.XpZp > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XpZp;
                        theCorner = 1;
                    }

                    if (room.Sectors[x, z].Floor.XpZn > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XpZn;
                        theCorner = 2;
                    }

                    if (room.Sectors[x, z].Floor.XnZn > maxHeight)
                    {
                        maxHeight = room.Sectors[x, z].Floor.XnZn;
                        theCorner = 3;
                    }

                    switch(theCorner)
                    {
                        case 0:
                            room.Sectors[x, z].Floor.XpZp = maxHeight;
                            room.Sectors[x, z].Floor.XnZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XnZp;
                            break;
                        case 1:
                            room.Sectors[x, z].Floor.XnZp = maxHeight;
                            room.Sectors[x, z].Floor.XpZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XpZp;
                            break;
                        case 2:
                            room.Sectors[x, z].Floor.XpZp = maxHeight;
                            room.Sectors[x, z].Floor.XnZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XpZn;
                            break;
                        case 3:
                            room.Sectors[x, z].Floor.XnZp = maxHeight;
                            room.Sectors[x, z].Floor.XpZn = maxHeight;
                            room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.XnZn;
                            break;
                    }
                    room.Sectors[x, z].Floor.JoinStepHalf();
                    room.Sectors[x, z].Ceiling.JoinStepHalf();
                    room.Sectors[x, z].Ceiling.DiagonalSplit = room.Sectors[x, z].Floor.DiagonalSplit;
                }
                room.Sectors[x, z].Type = SectorType.Wall;
            }
    }

    /// <summary>Makes the sectors of a region walls without diagonal steps. Border walls stay.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetWall(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Type == SectorType.BorderWall)
                    continue;
                room.Sectors[x, z].Type = SectorType.Wall;
                room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.None;
                room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.None;
                room.Sectors[x, z].Floor.JoinStepHalf();
                room.Sectors[x, z].Ceiling.JoinStepHalf();
            }
    }

    /// <summary>Makes the sectors of a region floor sectors and takes the diagonal step off their floor or their ceiling. Border walls stay.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether the ceiling loses its step instead of the floor.</param>
    public static void SetSurface(Room room, SectorRegion region, bool ceiling)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].Type == SectorType.BorderWall)
                    continue;

                room.Sectors[x, z].Type = SectorType.Floor;

                if (ceiling)
                {
                    room.Sectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.None;
                    room.Sectors[x, z].Ceiling.JoinStepHalf();
                }
                else
                {
                    room.Sectors[x, z].Floor.DiagonalSplit = DiagonalSplit.None;
                    room.Sectors[x, z].Floor.JoinStepHalf();
                }
            }
    }
}
