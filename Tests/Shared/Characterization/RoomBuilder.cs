using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TestSupport;

/// <summary>
/// Shapes the sectors of one room of a <see cref="LevelBuilder"/> and adds its portals and objects. Positions are sector coordinates in the room (the
/// border walls are row and column 0 and the last ones), areas are inclusive, and heights are world units relative to the room (256 is one click).
/// </summary>
/// <remarks>
/// Each method sets the data of the level model and nothing else; the geometry is rebuilt by <see cref="LevelBuilder.Build"/>. The shaping methods return
/// the builder, so the shape of a room reads as one chain.
/// </remarks>
public sealed class RoomBuilder
{
    private readonly Level _level;

    internal RoomBuilder(Level level, Room room)
    {
        _level = level;
        Room = room;
    }

    /// <summary>Gets the room; its properties (type, flags, tags) can be set directly.</summary>
    public Room Room { get; }

    /// <summary>Makes the floor of every sector of an area flat at one height.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="height">The height of the floor.</param>
    public RoomBuilder Floor(RectangleInt2 area, int height)
        => Flat(area, height, floor: true);

    /// <summary>Makes the ceiling of every sector of an area flat at one height.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="height">The height of the ceiling.</param>
    public RoomBuilder Ceiling(RectangleInt2 area, int height)
        => Flat(area, height, floor: false);

    /// <summary>Sets the four corners of the floor of one sector, and its diagonal split.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="xnZp">The height of the corner on negative X and positive Z.</param>
    /// <param name="xpZp">The height of the corner on positive X and positive Z.</param>
    /// <param name="xpZn">The height of the corner on positive X and negative Z.</param>
    /// <param name="xnZn">The height of the corner on negative X and negative Z.</param>
    /// <param name="split">The corner whose triangle a diagonal split separates, or <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="splitToggled">Whether the triangles of a sloped surface are divided along the other diagonal.</param>
    public RoomBuilder FloorCorners(int x, int z, int xnZp, int xpZp, int xpZn, int xnZn, DiagonalSplit split = DiagonalSplit.None, bool splitToggled = false)
        => Corners(x, z, floor: true, new SectorSurface { XnZp = xnZp, XpZp = xpZp, XpZn = xpZn, XnZn = xnZn, DiagonalSplit = split, SplitDirectionToggled = splitToggled });

    /// <summary>Sets the four corners of the ceiling of one sector, and its diagonal split.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="xnZp">The height of the corner on negative X and positive Z.</param>
    /// <param name="xpZp">The height of the corner on positive X and positive Z.</param>
    /// <param name="xpZn">The height of the corner on positive X and negative Z.</param>
    /// <param name="xnZn">The height of the corner on negative X and negative Z.</param>
    /// <param name="split">The corner whose triangle a diagonal split separates, or <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="splitToggled">Whether the triangles of a sloped surface are divided along the other diagonal.</param>
    public RoomBuilder CeilingCorners(int x, int z, int xnZp, int xpZp, int xpZn, int xnZn, DiagonalSplit split = DiagonalSplit.None, bool splitToggled = false)
        => Corners(x, z, floor: false, new SectorSurface { XnZp = xnZp, XpZp = xpZp, XpZn = xpZn, XnZn = xnZn, DiagonalSplit = split, SplitDirectionToggled = splitToggled });

    /// <summary>
    /// Makes the floor of an area one even slope that rises toward a direction: the corners of the first sector on the low side are at
    /// <paramref name="baseHeight"/>, and every sector further toward <paramref name="rising"/> is <paramref name="risePerSector"/> higher.
    /// </summary>
    /// <param name="area">The sectors.</param>
    /// <param name="rising">The direction in which the floor rises (one of the four axis directions).</param>
    /// <param name="risePerSector">How much the floor rises over one sector; a negative value makes it fall.</param>
    /// <param name="baseHeight">The height of the low edge of the area.</param>
    public RoomBuilder FloorSlope(RectangleInt2 area, Direction rising, int risePerSector, int baseHeight = 0)
        => Ramp(area, rising, risePerSector, baseHeight, floor: true, even: false);

    /// <summary>Makes the ceiling of an area one even slope that rises toward a direction, like <see cref="FloorSlope"/>.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="rising">The direction in which the ceiling rises (one of the four axis directions).</param>
    /// <param name="risePerSector">How much the ceiling rises over one sector; a negative value makes it fall.</param>
    /// <param name="baseHeight">The height of the low edge of the area.</param>
    public RoomBuilder CeilingSlope(RectangleInt2 area, Direction rising, int risePerSector, int baseHeight)
        => Ramp(area, rising, risePerSector, baseHeight, floor: false, even: false);

    /// <summary>
    /// Makes the floor of an area a flight of flat steps toward a direction: the first row of sectors is at <paramref name="baseHeight"/>, and every row
    /// further toward <paramref name="rising"/> is <paramref name="stepHeight"/> higher. An area of two sectors is one step.
    /// </summary>
    /// <param name="area">The sectors.</param>
    /// <param name="rising">The direction in which the steps rise (one of the four axis directions).</param>
    /// <param name="stepHeight">The height of one step; a negative value makes the steps go down.</param>
    /// <param name="baseHeight">The height of the first row.</param>
    public RoomBuilder FloorSteps(RectangleInt2 area, Direction rising, int stepHeight, int baseHeight = 0)
        => Ramp(area, rising, stepHeight, baseHeight, floor: true, even: true);

    /// <summary>Makes the ceiling of an area a flight of flat steps toward a direction, like <see cref="FloorSteps"/>.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="rising">The direction in which the steps rise (one of the four axis directions).</param>
    /// <param name="stepHeight">The height of one step; a negative value makes the steps go down.</param>
    /// <param name="baseHeight">The height of the first row.</param>
    public RoomBuilder CeilingSteps(RectangleInt2 area, Direction rising, int stepHeight, int baseHeight)
        => Ramp(area, rising, stepHeight, baseHeight, floor: false, even: true);

    /// <summary>Adds the next extra floor split to a sector.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="split">The heights of the corners of the split.</param>
    public RoomBuilder FloorSplit(int x, int z, SectorSplit split)
    {
        SectorAt(x, z).ExtraFloorSplits.Add(split);
        return this;
    }

    /// <summary>Adds the next extra ceiling split to a sector.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="split">The heights of the corners of the split.</param>
    public RoomBuilder CeilingSplit(int x, int z, SectorSplit split)
    {
        SectorAt(x, z).ExtraCeilingSplits.Add(split);
        return this;
    }

    /// <summary>
    /// Detaches the step half of the diagonal split of a floor or a ceiling of one sector and gives it heights of its own at the two diagonal corners. The
    /// split and the apex are the ones the surface has, so set them first (<see cref="FloorCorners"/>, <see cref="CeilingCorners"/>).
    /// </summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="floor"><see langword="true"/> for the floor, <see langword="false"/> for the ceiling.</param>
    /// <param name="atLowXEnd">The height of the step half at the diagonal corner of the lower X.</param>
    /// <param name="atHighXEnd">The height of the step half at the diagonal corner of the higher X.</param>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public RoomBuilder StepHalf(int x, int z, bool floor, int atLowXEnd, int atHighXEnd)
    {
        Sector sector = SectorAt(x, z);

        if ((floor ? sector.Floor : sector.Ceiling).DiagonalSplit == DiagonalSplit.None)
            throw new InvalidOperationException($"The {(floor ? "floor" : "ceiling")} of the sector ({x}, {z}) has no diagonal split, so it has no step half.");

        if (floor)
            sector.Floor.SetStepDiagonal(atLowXEnd, atHighXEnd);
        else
            sector.Ceiling.SetStepDiagonal(atLowXEnd, atHighXEnd);

        return this;
    }

    /// <summary>
    /// Makes every sector of an area a full wall, the way the editor does: border walls stay as they are, and the diagonal splits of the floor and the
    /// ceiling are removed, so a sector that had one does not become a diagonal wall.
    /// </summary>
    /// <param name="area">The sectors.</param>
    public RoomBuilder Walls(RectangleInt2 area)
    {
        foreach (Sector sector in SectorsIn(area))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.None;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
        }

        return this;
    }

    /// <summary>
    /// Makes one sector a diagonal wall the way the editor stores one: a wall sector whose floor and ceiling have the same diagonal split. The heights of
    /// the corners stay as they are.
    /// </summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="split">The corner of the diagonal split.</param>
    /// <exception cref="ArgumentOutOfRangeException">The split is <see cref="DiagonalSplit.None"/>, or the sector is a border wall, which the editor never makes a diagonal wall.</exception>
    public RoomBuilder DiagonalWall(int x, int z, DiagonalSplit split)
    {
        if (split == DiagonalSplit.None)
            throw new ArgumentOutOfRangeException(nameof(split), split, "A diagonal wall needs a diagonal split.");

        Sector sector = SectorAt(x, z);

        if (sector.Type == SectorType.BorderWall)
            throw new ArgumentOutOfRangeException(nameof(x), new VectorInt2(x, z), $"The sector is a border wall of the room {Room.Name}; the editor never makes one a diagonal wall.");

        sector.Type = SectorType.Wall;
        sector.Floor.DiagonalSplit = split;
        sector.Ceiling.DiagonalSplit = split;
        return this;
    }

    /// <summary>Sets the flags of every sector of an area (monkey swing, the no-pathfinding box, not walkable for enemies, death, climbing), replacing the flags they had.</summary>
    /// <param name="area">The sectors.</param>
    /// <param name="flags">The flags.</param>
    public RoomBuilder Flags(RectangleInt2 area, SectorFlags flags)
    {
        foreach (Sector sector in SectorsIn(area))
            sector.Flags = flags;

        return this;
    }

    /// <summary>Adds a portal to another room, and the opposite portal in that room (and in the flip rooms of both, if they have one).</summary>
    /// <param name="area">The sectors of the portal in this room: for a wall portal the border column or row, for a floor or ceiling portal the sectors it covers.</param>
    /// <param name="direction">The side of this room the portal is on.</param>
    /// <param name="adjoiningRoom">The room on the other side.</param>
    /// <param name="opacity">Whether the faces of the portal are drawn and solid.</param>
    public PortalInstance Portal(RectangleInt2 area, PortalDirection direction, Room adjoiningRoom, PortalOpacity opacity = PortalOpacity.None)
        => Add(new PortalInstance(area, direction, adjoiningRoom) { Opacity = opacity });

    /// <summary>Adds a ghost block to one sector.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="floor">The offsets of the corners of the floor of the ghost block from the floor of the sector.</param>
    /// <param name="ceiling">The offsets of the corners of the ceiling of the ghost block from the ceiling of the sector.</param>
    public GhostBlockInstance GhostBlock(int x, int z, SectorSurface floor, SectorSurface ceiling)
    {
        CheckArea(new RectangleInt2(x, z, x, z));
        return Add(new GhostBlockInstance { Floor = floor, Ceiling = ceiling, SectorPosition = new VectorInt2(x, z) });
    }

    /// <summary>Adds a ghost block with a wall in the main half of its diagonal.</summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="split">The diagonal, whose main half is the wall.</param>
    /// <param name="floorRise">The offset of the floor of the open half.</param>
    public GhostBlockInstance GhostWall(int x, int z, DiagonalSplit split, int floorRise = 0)
    {
        GhostBlockInstance ghostBlock = GhostBlock(x, z, default, default);
        var floor = new SectorSurface { DiagonalSplit = split };
        floor.SetHeight(split.GetApex(), floorRise);
        ghostBlock.SetShape(floor, new SectorSurface { DiagonalSplit = split }, wallHalf: true);

        return ghostBlock;
    }

    /// <summary>Adds an object, a trigger or a volume to the room, the way the editor does.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="instance">The object, which is in no room yet.</param>
    public T Add<T>(T instance) where T : ObjectInstance
    {
        Room.AddObject(_level, instance);
        return instance;
    }

    private RoomBuilder Flat(RectangleInt2 area, int height, bool floor)
    {
        foreach (Sector sector in SectorsIn(area))
        {
            ref SectorSurface surface = ref floor ? ref sector.Floor : ref sector.Ceiling;
            surface.XnZp = surface.XpZp = surface.XpZn = surface.XnZn = height;
        }

        return this;
    }

    private RoomBuilder Corners(int x, int z, bool floor, SectorSurface value)
    {
        Sector sector = SectorAt(x, z);

        if (floor)
            sector.Floor = value;
        else
            sector.Ceiling = value;

        return this;
    }

    private RoomBuilder Ramp(RectangleInt2 area, Direction rising, int rise, int baseHeight, bool floor, bool even)
    {
        CheckArea(area);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                // The number of sectors between this one and the low edge of the area, counted toward the rising direction.
                int index = rising switch
                {
                    Direction.PositiveX => x - area.X0,
                    Direction.NegativeX => area.X1 - x,
                    Direction.PositiveZ => z - area.Y0,
                    Direction.NegativeZ => area.Y1 - z,
                    _ => throw new ArgumentOutOfRangeException(nameof(rising), rising, "A slope or a step rises toward one of the four axis directions.")
                };

                int low = baseHeight + index * rise;
                int high = even ? low : low + rise;
                Sector sector = Room.Sectors[x, z];
                ref SectorSurface surface = ref floor ? ref sector.Floor : ref sector.Ceiling;

                surface.XnZp = HeightAt(rising, SectorEdge.XnZp, low, high);
                surface.XpZp = HeightAt(rising, SectorEdge.XpZp, low, high);
                surface.XpZn = HeightAt(rising, SectorEdge.XpZn, low, high);
                surface.XnZn = HeightAt(rising, SectorEdge.XnZn, low, high);
            }
        }

        return this;
    }

    /// <summary>Gets the height of a corner of a sector that rises from <paramref name="low"/> to <paramref name="high"/> toward a direction.</summary>
    private static int HeightAt(Direction rising, SectorEdge corner, int low, int high)
    {
        bool onRisingSide = rising switch
        {
            Direction.PositiveX => corner is SectorEdge.XpZp or SectorEdge.XpZn,
            Direction.NegativeX => corner is SectorEdge.XnZp or SectorEdge.XnZn,
            Direction.PositiveZ => corner is SectorEdge.XnZp or SectorEdge.XpZp,
            _ => corner is SectorEdge.XpZn or SectorEdge.XnZn
        };

        return onRisingSide ? high : low;
    }

    private Sector SectorAt(int x, int z)
    {
        CheckArea(new RectangleInt2(x, z, x, z));
        return Room.Sectors[x, z];
    }

    private IEnumerable<Sector> SectorsIn(RectangleInt2 area)
    {
        CheckArea(area);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                yield return Room.Sectors[x, z];
        }
    }

    private void CheckArea(RectangleInt2 area)
    {
        if (area.X0 > area.X1 || area.Y0 > area.Y1 || !Room.LocalArea.Contains(area))
            throw new ArgumentOutOfRangeException(nameof(area), area, $"The area is not inside the room {Room.Name} ({Room.NumXSectors} by {Room.NumZSectors} sectors).");
    }
}
