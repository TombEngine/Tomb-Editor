using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorServices;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.SectorEditing;

/// <summary>
/// The tools that reshape the heights of a floor or a ceiling over a region: smoothing, random heights, the average, flattening, the step height realignment and the conversion to quads.
/// They change the sectors only; the caller records the undo step and rebuilds the geometry.
/// </summary>
public static class SurfaceHeightEdits
{
    /// <summary>Gets the rooms whose geometry smoothing a region can change, for its undo step: the room and the rooms that the portals of the region and of its ring lead to.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The bounds of the region.</param>
    /// <returns>The rooms.</returns>
    public static IEnumerable<Room> SmoothingRooms(Room room, RectangleInt2 area)
    {
        HashSet<Room> affectedRooms = room.GetAdjoiningRoomsFromArea(area.Inflate(1));
        affectedRooms.Add(room);

        return affectedRooms;
    }

    /// <summary>Smooths each corner of the sectors of a region into the corners that meet it, without the border sectors of the room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="stepHeight">The step height that the heights are rounded to, in world units; zero or less does not round.</param>
    public static void SmoothArea(Room room, SectorRegion region, SectorVerticalPart vertical, int stepHeight)
    {
        RectangleInt2 area = region.Bounds;

        bool isBorder;

        // Iterate through the selected region (excluding border sectors)
        for (int z = area.Y0; z <= area.Y1; z++)
        {
            isBorder = z <= 0 || z >= room.NumZSectors - 1;

            if (isBorder)
                continue;

            for (int x = area.X0; x <= area.X1; x++)
            {
                isBorder = x <= 0 || x >= room.NumXSectors - 1;

                if (isBorder)
                    continue;

                if (!region.Contains(x, z))
                    continue;

                // Smooth all four corners of current sector
                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                    SmoothCorner(room, x, z, edge, vertical, stepHeight);
            }
        }
    }

    /// <summary>
    /// Gives one corner of a sector and the corners of the sectors that meet it the average of their heights, rounded to the step height. Full walls take no part, and a corner that
    /// meets no other corner stays. Sectors behind a wall portal go by their height in the level, because the room there can lie higher or lower.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The X of the sector.</param>
    /// <param name="z">The Z of the sector.</param>
    /// <param name="edge">The corner.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="stepHeight">The step height that the height is rounded to, in world units; zero or less does not round.</param>
    public static void SmoothCorner(Room room, int x, int z, SectorEdge edge, SectorVerticalPart vertical, int stepHeight)
    {
        RoomSectorPair currentSectorPair = room.GetSectorTryThroughPortal(x, z);

        if (currentSectorPair.Sector is null || currentSectorPair.Sector.IsFullWall)
            return;

        // Define the neighboring sectors and their corresponding edges based on the corner we're processing
        ReadOnlySpan<SectorEdgeOffset> neighbors = edge switch
        {
            SectorEdge.XnZp => stackalloc SectorEdgeOffset[] { new(-1,  0, SectorEdge.XpZp), new(-1,  1, SectorEdge.XpZn), new(0,  1, SectorEdge.XnZn) }, // North-west corner
            SectorEdge.XpZp => stackalloc SectorEdgeOffset[] { new( 1,  0, SectorEdge.XnZp), new( 1,  1, SectorEdge.XnZn), new(0,  1, SectorEdge.XpZn) }, // North-east corner
            SectorEdge.XpZn => stackalloc SectorEdgeOffset[] { new( 0, -1, SectorEdge.XpZp), new( 1, -1, SectorEdge.XnZp), new(1,  0, SectorEdge.XnZn) }, // South-east corner
            SectorEdge.XnZn => stackalloc SectorEdgeOffset[] { new(-1,  0, SectorEdge.XpZn), new(-1, -1, SectorEdge.XpZp), new(0, -1, SectorEdge.XnZp) }, // South-west corner
            _ => throw new ArgumentException("Invalid edge") // Handle invalid edge
        };

        // Calculate average height from current corner and surrounding neighbors
        int heightSum = currentSectorPair.Sector.GetHeight(vertical, edge);
        int validCorners = 1;

        // Add heights from valid neighboring corners
        foreach ((int neighborX, int neighborZ, SectorEdge neighborEdge) in neighbors)
        {
            RoomSectorPair sectorPair = currentSectorPair.Room.GetSectorTryThroughPortal(x + neighborX, z + neighborZ);

            if (sectorPair.Sector is null || sectorPair.Sector.IsFullWall)
                continue;

            heightSum += sectorPair.Sector.GetHeight(vertical, neighborEdge) + OffsetOf(sectorPair.Room);
            validCorners++;
        }

        // If there are not enough valid corners, return without making changes
        if (validCorners < 2)
            return;

        int averageHeight = heightSum / validCorners;

        // Round to the nearest step height
        if (stepHeight > 0)
            averageHeight = (int)Math.Round((float)averageHeight / stepHeight) * stepHeight;

        // Apply the average height to the current corner
        currentSectorPair.Sector.SetHeight(vertical, edge, averageHeight);
        currentSectorPair.Sector.FixHeight(edge, vertical);
        DiagonalHalves.KeepFlatStepMeeting(currentSectorPair.Sector, vertical);

        // Apply the same height to neighboring corners
        foreach ((int neighborX, int neighborZ, SectorEdge neighborEdge) in neighbors)
        {
            RoomSectorPair sectorPair = currentSectorPair.Room.GetSectorTryThroughPortal(x + neighborX, z + neighborZ);

            if (sectorPair.Sector is null || sectorPair.Sector.IsFullWall)
                continue;

            sectorPair.Sector.SetHeight(vertical, neighborEdge, averageHeight - OffsetOf(sectorPair.Room));
            sectorPair.Sector.FixHeight(neighborEdge, vertical);
            DiagonalHalves.KeepFlatStepMeeting(sectorPair.Sector, vertical);
        }

        // How much higher the heights of a room start than those of the room of the corner.
        int OffsetOf(Room other)
            => other.Position.Y - currentSectorPair.Room.Position.Y;
    }

    /// <summary>Moves the corners of the sectors of a region by random steps that one noise field over the corners of the bounds gives, so the corners that sectors share move together.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="strengthDirection">The largest move in steps: positive raises, negative lowers.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="rng">The random source.</param>
    /// <param name="step">The step height, in world units.</param>
    public static void SmoothRandom(Room room, SectorRegion region, float strengthDirection, SectorVerticalPart vertical, Random rng, int step)
    {
        RectangleInt2 area = region.Bounds;

        float[,] changes = new float[area.Width + 2, area.Height + 2];

        for (int x = 1; x <= area.Width; x++)
        {
            for (int z = 1; z <= area.Height; z++)
                changes[x, z] = (float)rng.NextDouble() * strengthDirection;
        }

        for (int x = 0; x <= area.Width; x++)
        {
            for (int z = 0; z <= area.Height; z++)
            {
                if (!region.Contains(area.X0 + x, area.Y0 + z))
                    continue;

                for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                {
                    SectorHeights.ChangeCorner(room, area.X0 + x, area.Y0 + z, vertical, edge,
                        (int)Math.Round(changes[x + edge.DirectionX(), z + edge.DirectionZ()]) * step);
                }

                Sector sector = room.Sectors[area.X0 + x, area.Y0 + z];
                sector.FixHeights(vertical);
                DiagonalHalves.KeepFlatStepMeeting(sector, vertical);
            }
        }
    }

    /// <summary>Moves every corner of every sector of a region by a random step of its own.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="strengthDirection">The largest move in steps: positive raises, negative lowers.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="rng">The random source.</param>
    /// <param name="step">The step height, in world units.</param>
    public static void SharpRandom(Room room, SectorRegion region, float strengthDirection, SectorVerticalPart vertical, Random rng, int step)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = 0; x <= area.Width; x++)
        {
            for (int z = 0; z <= area.Height; z++)
            {
                if (!region.Contains(area.X0 + x, area.Y0 + z))
                    continue;

                for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                {
                    SectorHeights.ChangeCorner(room, area.X0 + x, area.Y0 + z, vertical, edge,
                        (int)Math.Round((float)rng.NextDouble() * strengthDirection) * step);
                }

                Sector sector = room.Sectors[area.X0 + x, area.Y0 + z];
                sector.FixHeights(vertical);
                DiagonalHalves.KeepFlatStepMeeting(sector, vertical);
            }
        }
    }

    /// <summary>Gives each sector of a region the average height of its four corners, in whole steps.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increments">The step height, in world units.</param>
    public static void Average(Room room, SectorRegion region, SectorVerticalPart vertical, int increments)
    {
        foreach (VectorInt2 position in region.SectorsWidened())
        {
            Sector sector = room.Sectors[position.X, position.Y];
            int sum = 0;

            for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                sum += sector.GetHeight(vertical, edge);

            sum /= increments;

            for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                sector.SetHeight(vertical, edge, sum / 4 * increments);

            sector.FixHeights(vertical);
        }
    }

    /// <summary>Gives the floor or the ceiling of the sectors of a region one height.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="height">The height in world units, or <see langword="null"/> for the lowest corner of the room (for the floor) or the highest (for the ceiling).</param>
    /// <param name="ceiling">Whether to flatten the ceiling instead of the floor.</param>
    /// <param name="includeWalls">Whether walls are flattened too; otherwise only floor sectors are.</param>
    public static void Flatten(Room room, SectorRegion region, int? height, bool ceiling, bool includeWalls)
    {
        int surfaceHeight = height ?? (ceiling ? room.GetHighestCorner() : room.GetLowestCorner());

        foreach (VectorInt2 position in region.SectorsWidened())
        {
            Sector sector = room.Sectors[position.X, position.Y];

            if (!includeWalls && sector.Type != SectorType.Floor)
                continue;

            if (ceiling)
                sector.Ceiling.SetHeight(surfaceHeight);
            else
                sector.Floor.SetHeight(surfaceHeight);

            sector.FixHeights();
        }
    }

    /// <summary>Moves the corners of a surface of the sectors of a region to the nearest step height.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    /// <returns><see langword="true"/> when a sector of the region was realigned.</returns>
    public static bool RealignToStepHeight(Room room, SectorRegion region, SectorVerticalPart vertical, int stepHeight)
    {
        RectangleInt2 area = region.Bounds;

        return AreaUtils.PerformActionOnArea(area, (x, z) =>
        {
            if (!region.Contains(x, z) || !room.GetSectorTry(x, z, out Sector sector))
                return false;

            sector.FixHeights(vertical, stepHeight);
            return true;
        });
    }

    /// <summary>Converts a surface of the sectors of a region to quads.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    /// <returns><see langword="true"/> when a sector of the region was converted.</returns>
    public static bool ConvertToQuads(Room room, SectorRegion region, SectorVerticalPart vertical, int stepHeight)
    {
        // The conversion works on each sector alone, so the rectangles of the region can be converted one after the other.
        bool success = false;

        foreach (RectangleInt2 rectangle in region.ToRectangles())
            success |= SurfaceToQuadConverter.ConvertAreaToQuads(room, rectangle, vertical, stepHeight);

        return success;
    }
}
