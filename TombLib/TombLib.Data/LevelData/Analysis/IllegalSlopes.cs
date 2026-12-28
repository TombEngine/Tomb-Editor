#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>Finds slopes that Lara can get stuck on. This is a rule of the editor and not of an engine.</summary>
public static class IllegalSlopes
{
    /// <summary>
    /// Tells whether the floor of a sector lets Lara slide against something that does not let her go on: a wall, a step, a low ceiling, or another slope that faces it. A floor that is not steep is never
    /// illegal, and nothing is in a water room.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns><see langword="true"/> when the slope is illegal.</returns>
    public static bool IsAt(Room room, int x, int z)
    {
        Sector sector = room.GetSectorTry(x, z);
        Sector.SlopeCalculationMode slideRule = room.Level.Settings.Engine.Sectors.SlideRule;

        if (room.Properties.Type == RoomType.Water || sector == null || sector.IsAnyWall || !sector.Floor.HasSlope(slideRule))
            return false;

        const int lowestPassableHeight = 4 * Level.FullClickHeight;
        const int lowestPassableStep = 2 * Level.FullClickHeight;  // Lara still can bug out of 2-click step heights

        var normals = sector.GetFloorTriangleNormals();
        var slopeDirections = SlideDirections.OfFloor(room, new VectorInt2(x, z));

        if (slopeDirections[0] != Direction.None && slopeDirections[1] != Direction.None &&
            slopeDirections[0] != slopeDirections[1])
        {
            var diff = normals[0] - normals[1];
            if (Math.Atan2(diff.X, diff.Z) < 0)
                return true;
        }

        // Main illegal slope calculation takes two adjacent corner heights (heightsToCheck[0-1]) from lookup sector
        // and looks if they are higher than any slope's lower heights (heightsToCompare[0-1]). Also it checks if
        // lookup sector's adjacent ceiling heights (heightsToCheck[2-3]) is lower than minimum passable height.
        // If lookup sector contains floor or ceiling diagonal splits, resolve algorithm is diverted (look further).

        bool slopeIsIllegal = false;

        for (int i = 0; i < 2; i++)
        {
            if (slopeIsIllegal)
                continue;

            RoomSectorPair lookupSector;
            SectorEdge[] heightsToCompare;
            SectorEdge[] heightsToCheck;

            switch (slopeDirections[i])
            {
                case Direction.PositiveZ:
                    lookupSector = room.GetSectorTryThroughPortal(x, z + 1);
                    heightsToCompare = new SectorEdge[2] { SectorEdge.XnZp, SectorEdge.XpZp };
                    heightsToCheck = new SectorEdge[2] { SectorEdge.XnZn, SectorEdge.XpZn };
                    break;

                case Direction.NegativeZ:
                    lookupSector = room.GetSectorTryThroughPortal(x, z - 1);
                    heightsToCompare = new SectorEdge[2] { SectorEdge.XpZn, SectorEdge.XnZn };
                    heightsToCheck = new SectorEdge[2] { SectorEdge.XpZp, SectorEdge.XnZp };
                    break;

                // We only need to override east and west diagonal split HeightsToCompare[1] cases, because
                // slanted diagonal splits are always 45 degrees, hence these are only two slide directions possible.

                case Direction.PositiveX:
                    lookupSector = room.GetSectorTryThroughPortal(x + 1, z);
                    heightsToCompare = new SectorEdge[2] { SectorEdge.XpZp, sector.Floor.DiagonalSplit == DiagonalSplit.XnZp ? SectorEdge.XpZp : SectorEdge.XpZn };
                    heightsToCheck = new SectorEdge[2] { SectorEdge.XnZp, SectorEdge.XnZn };
                    break;

                case Direction.NegativeX:
                    lookupSector = room.GetSectorTryThroughPortal(x - 1, z);
                    heightsToCompare = new SectorEdge[2] { SectorEdge.XnZn, sector.Floor.DiagonalSplit == DiagonalSplit.XpZn ? SectorEdge.XnZn : SectorEdge.XnZp };
                    heightsToCheck = new SectorEdge[2] { SectorEdge.XpZn, SectorEdge.XpZp };
                    break;
                default:
                    continue;
            }

            // Diagonal split resolver

            if (lookupSector.Sector.IsAnyWall && lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.None)
            {
                // If lookup sector contains non-diagonal wall, we mark slope as illegal in any case.

                slopeIsIllegal = true;
                continue;
            }
            else if (lookupSector.Sector.Floor.DiagonalSplit != DiagonalSplit.None)
            {
                // If lookup sector has diagonal splits...
                // For floor diagonal steps and diagonal walls, only steps/walls that are facing away
                // from split are always treated as potentially illegal, because steps facing towards
                // split are resolved by engine position corrector nicely.

                // Since in Tomb Editor diagonal steps are made that way so only single corner height
                // is used for setting step height, we copy one of lookup sector's heightsToCheck to
                // another.

                switch (slopeDirections[i])
                {
                    case Direction.PositiveZ:
                        if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZn ||
                            lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZn)
                        {
                            if (lookupSector.Sector.IsAnyWall)
                            {
                                slopeIsIllegal = true;
                                continue;
                            }
                        }
                        else if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZp)
                            heightsToCheck[0] = SectorEdge.XpZn;
                        else
                            heightsToCheck[1] = SectorEdge.XnZn;
                        break;
                    case Direction.PositiveX:
                        if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZn ||
                            lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZp)
                        {
                            if (lookupSector.Sector.IsAnyWall)
                            {
                                slopeIsIllegal = true;
                                continue;
                            }
                        }
                        else if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZp)
                            heightsToCheck[0] = SectorEdge.XnZn;
                        else
                            heightsToCheck[1] = SectorEdge.XnZp;
                        break;
                    case Direction.NegativeZ:
                        if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZp ||
                            lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZp)
                        {
                            if (lookupSector.Sector.IsAnyWall)
                            {
                                slopeIsIllegal = true;
                                continue;
                            }
                        }
                        else if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZn)
                            heightsToCheck[0] = SectorEdge.XnZp;
                        else
                            heightsToCheck[1] = SectorEdge.XpZp;
                        break;
                    case Direction.NegativeX:
                        if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZp ||
                            lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZn)
                        {
                            if (lookupSector.Sector.IsAnyWall)
                            {
                                slopeIsIllegal = true;
                                continue;
                            }
                        }
                        else if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZn)
                            heightsToCheck[0] = SectorEdge.XpZp;
                        else
                            heightsToCheck[1] = SectorEdge.XpZn;
                        break;
                }
            }

            int heightAdjust = room.Position.Y - lookupSector.Room.Position.Y;
            int absoluteLowestPassableHeight = lowestPassableHeight + heightAdjust;
            int absoluteLowestPassableStep = lowestPassableStep + heightAdjust;

            // Main comparer

            if (lookupSector.Sector.FloorPortal == null)
            {
                if (lookupSector.Sector.Floor.GetHeight(heightsToCheck[0]) - sector.Floor.GetHeight(heightsToCompare[0]) > absoluteLowestPassableStep ||
                    lookupSector.Sector.Floor.GetHeight(heightsToCheck[1]) - sector.Floor.GetHeight(heightsToCompare[1]) > absoluteLowestPassableStep)
                    slopeIsIllegal = true;
                else
                {
                    var lookupSectorSlopeDirections = SlideDirections.OfFloor(lookupSector.Room, lookupSector.SectorPosition);

                    for (int j = 0; j < 2; j++)
                    {
                        // If both current and lookup sector triangle split direction is the same, ignore far opposite triangles.
                        // FIXME: works only for normal sectors. Diagonal steps are broken!

                        if (!sector.Floor.IsQuad && !lookupSector.Sector.Floor.IsQuad)
                        {
                            var sectorSplitDirection = sector.Floor.DiagonalSplit == DiagonalSplit.None ? sector.Floor.SplitDirectionIsXEqualsZ : (int)sector.Floor.DiagonalSplit % 2 != 0;
                            var lookupSplitDirection = lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.None ? lookupSector.Sector.Floor.SplitDirectionIsXEqualsZ : (int)lookupSector.Sector.Floor.DiagonalSplit % 2 != 0;

                            if (sectorSplitDirection == lookupSplitDirection)
                            {
                                if (sector.Floor.DiagonalSplit != DiagonalSplit.None && lookupSector.Sector.Floor.DiagonalSplit != DiagonalSplit.None)
                                    continue;

                                if (sectorSplitDirection)
                                {
                                    if ((slopeDirections[i] == Direction.PositiveZ || slopeDirections[i] == Direction.NegativeX) && i == 0 && j == 1 ||
                                        (slopeDirections[i] == Direction.PositiveX || slopeDirections[i] == Direction.NegativeZ) && i == 1 && j == 0)
                                        continue;
                                }
                                else
                                {
                                    if (slopeDirections[i] < Direction.NegativeZ && i == 1 && j == 0 ||
                                        slopeDirections[i] >= Direction.NegativeZ && i == 0 && j == 1)
                                        continue;
                                }
                            }
                        }

                        // This code is needed to get REAL triangle index for diagonal step cases, because for some reason, triangle indices are inverted in this case.

                        var realTriangleIndex = j;

                        if (lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XpZn || lookupSector.Sector.Floor.DiagonalSplit == DiagonalSplit.XnZp)
                            realTriangleIndex = realTriangleIndex == 0 ? 1 : 0;

                        // Triangle is considered illegal only if its lowest point lies lower than lowest passable step height compared to opposite triangle minimum point.
                        // Triangle is NOT considered illegal, if its slide direction is perpendicular to opposite triangle slide direction.

                        var heightDifference = sector.GetTriangleMinimumFloorPoint(i) - (lookupSector.Sector.GetTriangleMinimumFloorPoint(realTriangleIndex) - heightAdjust);

                        if (heightsToCheck[0] != heightsToCheck[1] && heightDifference <= lowestPassableStep || // Ordinary cases
                            heightsToCheck[0] == heightsToCheck[1] && heightDifference <= 0 && heightDifference > -lowestPassableStep)  // Diagonal step cases
                        {

                            if (lookupSectorSlopeDirections[j] != Direction.None && lookupSectorSlopeDirections[j] != slopeDirections[i])
                                if ((int)lookupSectorSlopeDirections[j] % 2 == (int)slopeDirections[i] % 2)
                                    slopeIsIllegal = true;
                        }
                    }
                }
            }

            if (lookupSector.Sector.CeilingPortal == null)
            {
                if (lookupSector.Sector.Ceiling.GetHeight(heightsToCheck[0]) - sector.Floor.GetHeight(heightsToCompare[0]) < absoluteLowestPassableHeight ||
                    lookupSector.Sector.Ceiling.GetHeight(heightsToCheck[1]) - sector.Floor.GetHeight(heightsToCompare[1]) < absoluteLowestPassableHeight ||
                    lookupSector.Sector.Ceiling.GetHeight(heightsToCheck[0]) - lookupSector.Sector.Floor.GetHeight(heightsToCheck[0]) < lowestPassableHeight ||
                    lookupSector.Sector.Ceiling.GetHeight(heightsToCheck[1]) - lookupSector.Sector.Floor.GetHeight(heightsToCheck[1]) < lowestPassableHeight)
                    slopeIsIllegal = true;
            }
        }

        return slopeIsIllegal;
    }
}
