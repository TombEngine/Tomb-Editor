#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorGeometry;

/// <summary>
/// Extension methods on <see cref="Room"/> for computing per-sector wall geometry data
/// (<see cref="SectorWallData"/>) on each side of a sector and along its diagonal.
/// <para>
/// Each method gathers the floor/ceiling heights from the sector and its neighbor (or adjoining
/// portal room), applies diagonal split corrections, and optionally normalizes the result to
/// prevent overdraw artifacts.
/// </para>
/// </summary>
public static class RoomExtensionMethods
{
	/// <summary>
	/// Computes the wall data for one of the four edges of sector (<paramref name="x"/>, <paramref name="z"/>), facing toward the neighbor on that side.
	/// On the +Z edge the wall runs from corner (x+1, z+1) to (x, z+1), and the walls on the other edges are that one turned.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="direction">The side of the sector: one of the four cardinal directions.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	/// <exception cref="ArgumentOutOfRangeException">The direction is not a cardinal one.</exception>
	public static SectorWallData GetWallData(this Room room, int x, int z, Direction direction, bool normalize)
	{
		WallSide side = GetSide(direction);

		Sector sector = room.Sectors[x, z];
		Sector neighborSector = room.Sectors[x + side.NeighborX, z + side.NeighborZ];
		Sector? adjoiningSector = null;

		int startMinY = neighborSector.Floor.GetEdgeHeight(side.NeighborDirection, side.NeighborStart),
			startMaxY = neighborSector.Ceiling.GetEdgeHeight(side.NeighborDirection, side.NeighborStart),

			endMinY = neighborSector.Floor.GetEdgeHeight(side.NeighborDirection, side.NeighborEnd),
			endMaxY = neighborSector.Ceiling.GetEdgeHeight(side.NeighborDirection, side.NeighborEnd),

			qaStartY = sector.Floor.GetEdgeHeight(direction, side.Start),
			qaEndY = sector.Floor.GetEdgeHeight(direction, side.End),

			wsStartY = sector.Ceiling.GetEdgeHeight(direction, side.Start),
			wsEndY = sector.Ceiling.GetEdgeHeight(direction, side.End);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), side.Start),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), side.End)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), side.Start),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), side.End)));
		}

		if (sector.WallPortal is not null)
		{
			// Get the adjoining room of the portal
			Room adjoiningRoom = sector.WallPortal.AdjoiningRoom;

			if (room.Alternated &&
				room.AlternateBaseRoom is not null &&
				adjoiningRoom.Alternated &&
				adjoiningRoom.AlternateRoom is not null)
			{
				adjoiningRoom = adjoiningRoom.AlternateRoom;
			}

			// Now get the facing sector on the adjoining room and calculate the correct heights
			adjoiningSector = GetFacingSector(room, adjoiningRoom, x, z, direction);

			int qAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(direction, side.Start) ?? 0);
			int qBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(direction, side.End) ?? 0);

			// A step half of the sector keeps its own heights on its edges.
			if (sector.Floor.HalfOf(direction) == SurfaceHalf.Main)
			{
				qaStartY = qAportal - room.Position.Y;
				qaEndY = qBportal - room.Position.Y;
			}

			int wAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(direction, side.Start) ?? 0);
			int wBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(direction, side.End) ?? 0);

			if (sector.Ceiling.HalfOf(direction) == SurfaceHalf.Main)
			{
				wsStartY = wAportal - room.Position.Y;
				wsEndY = wBportal - room.Position.Y;
			}

			WallSplitData newSplit;

			for (int i = 0; i < adjoiningSector?.ExtraFloorSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), side.Start),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), side.End));

				if (i >= extraFloorSplits.Count)
					extraFloorSplits.Add(newSplit);
				else
					extraFloorSplits[i] = newSplit;
			}

			for (int i = 0; i < adjoiningSector?.ExtraCeilingSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), side.Start),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), side.End));

				if (i >= extraCeilingSplits.Count)
					extraCeilingSplits.Add(newSplit);
				else
					extraCeilingSplits[i] = newSplit;
			}
		}

		(int startX, int startZ) = GetCornerPosition(x, z, side.Start);
		(int endX, int endZ) = GetCornerPosition(x, z, side.End);

		var wall = new SectorWallData
		(
			direction: direction,

			start: new WallEndData
			(
				x: startX,
				z: startZ,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: endX,
				z: endZ,
				minY: endMinY,
				maxY: endMaxY
			),

			qa: new WallSplitData
			(
				startY: qaStartY,
				endY: qaEndY
			),

			ws: new WallSplitData
			(
				startY: wsStartY,
				endY: wsEndY
			),

			extraFloorSplits: extraFloorSplits,
			extraCeilingSplits: extraCeilingSplits,

			canOverdraw: CanOverdraw(sector, direction, adjoiningSector)
		);

		return normalize
			? wall.Normalize(sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit)
			: wall;
	}

	/// <summary>
	/// Computes the wall data for a diagonal edge of sector (<paramref name="x"/>, <paramref name="z"/>).
	/// The diagonal direction is determined by the sector's floor or ceiling <see cref="DiagonalSplit"/>.
	/// The wall stands between the step half, at its own height at each end of the diagonal, and the main half, so it is a triangle where the two halves
	/// meet at one end.
	/// Overdraw is always disabled for diagonal walls since the logic differs from cardinal walls.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="isDiagonalCeiling">If <see langword="true"/>, uses the ceiling's diagonal split;
	/// otherwise uses the floor's diagonal split.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	public static SectorWallData GetDiagonalWallData(this Room room, int x, int z, bool isDiagonalCeiling, bool normalize)
	{
		Sector sector = room.Sectors[x, z];
		DiagonalSplit split = isDiagonalCeiling ? sector.Ceiling.DiagonalSplit : sector.Floor.DiagonalSplit;

		// The wall runs along the diagonal, facing the step half.
		(SectorEdge start, SectorEdge end) = split switch
		{
			DiagonalSplit.XpZn => (SectorEdge.XpZp, SectorEdge.XnZn),
			DiagonalSplit.XnZn => (SectorEdge.XpZn, SectorEdge.XnZp),
			DiagonalSplit.XnZp => (SectorEdge.XnZn, SectorEdge.XpZp),
			DiagonalSplit.XpZp => (SectorEdge.XnZp, SectorEdge.XpZn),
			_ => throw new ArgumentException("The surface of sector (" + x + ", " + z + ") has no diagonal split.", nameof(isDiagonalCeiling))
		};

		// The far side of the wall is the step half: of the surface the wall is built for and, on a diagonal wall, of the other surface too. Otherwise the
		// other surface is read at the corner.
		bool isWall = sector.IsAnyWall;

		int startMinY = isDiagonalCeiling && !isWall ? sector.Floor.GetHeight(start) : GetStepHeight(sector.Floor, split, start),
			endMinY = isDiagonalCeiling && !isWall ? sector.Floor.GetHeight(end) : GetStepHeight(sector.Floor, split, end),
			startMaxY = !isDiagonalCeiling && !isWall ? sector.Ceiling.GetHeight(start) : GetStepHeight(sector.Ceiling, split, start),
			endMaxY = !isDiagonalCeiling && !isWall ? sector.Ceiling.GetHeight(end) : GetStepHeight(sector.Ceiling, split, end);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), start),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), end)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), start),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), end)));
		}

		(int startX, int startZ) = GetCornerPosition(x, z, start);
		(int endX, int endZ) = GetCornerPosition(x, z, end);

		var wall = new SectorWallData
		(
			direction: Direction.Diagonal,

			start: new WallEndData
			(
				x: startX,
				z: startZ,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: endX,
				z: endZ,
				minY: endMinY,
				maxY: endMaxY
			),

			qa: new WallSplitData
			(
				startY: sector.Floor.GetHeight(start),
				endY: sector.Floor.GetHeight(end)
			),

			ws: new WallSplitData
			(
				startY: sector.Ceiling.GetHeight(start),
				endY: sector.Ceiling.GetHeight(end)
			),

			extraFloorSplits: extraFloorSplits,
			extraCeilingSplits: extraCeilingSplits,

			canOverdraw: false // Dismissed for diagonal walls, the logic is different
		);

		return normalize
			? wall.Normalize(sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit)
			: wall;
	}

	/// <summary>
	/// Gets the corners and the neighbor of the wall on one side of a sector.
	/// </summary>
	private static WallSide GetSide(Direction direction) => direction switch
	{
		Direction.PositiveZ => new(SectorEdge.XpZp, SectorEdge.XnZp, 0, 1, Direction.NegativeZ, SectorEdge.XpZn, SectorEdge.XnZn),
		Direction.NegativeZ => new(SectorEdge.XnZn, SectorEdge.XpZn, 0, -1, Direction.PositiveZ, SectorEdge.XnZp, SectorEdge.XpZp),
		Direction.PositiveX => new(SectorEdge.XpZn, SectorEdge.XpZp, 1, 0, Direction.NegativeX, SectorEdge.XnZn, SectorEdge.XnZp),
		Direction.NegativeX => new(SectorEdge.XnZp, SectorEdge.XnZn, -1, 0, Direction.PositiveX, SectorEdge.XpZp, SectorEdge.XpZn),
		_ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Only the four sides of a sector have a neighbor.")
	};

	/// <summary>
	/// Gets the sector of the adjoining room that continues the room through a wall portal: the one inside its border, at the same place of the level.
	/// </summary>
	private static Sector? GetFacingSector(Room room, Room adjoiningRoom, int x, int z, Direction direction)
	{
		int facingX = x + (room.Position.X - adjoiningRoom.Position.X),
			facingZ = z + (room.Position.Z - adjoiningRoom.Position.Z);

		return direction switch
		{
			Direction.PositiveZ => adjoiningRoom.GetSectorTry(facingX, adjoiningRoom.NumZSectors - 2),
			Direction.NegativeZ => adjoiningRoom.GetSectorTry(facingX, 1),
			Direction.PositiveX => adjoiningRoom.GetSectorTry(adjoiningRoom.NumXSectors - 2, facingZ),
			_ => adjoiningRoom.GetSectorTry(1, facingZ)
		};
	}

	/// <summary>
	/// Gets the step half of a surface at a diagonal corner of a split. A diagonal wall builds both its surfaces from the floor's split; when the other
	/// surface has a different split, its stored apex of that split stands for its step half.
	/// </summary>
	private static int GetStepHeight(SectorSurface surface, DiagonalSplit split, SectorEdge corner)
	{
		return surface.DiagonalSplit == split
			? surface.GetHeight(corner, SurfaceHalf.Step)
			: surface.GetHeight(split.GetApex());
	}

	/// <summary>
	/// Gets the grid position of a corner of the sector (<paramref name="x"/>, <paramref name="z"/>).
	/// </summary>
	private static (int X, int Z) GetCornerPosition(int x, int z, SectorEdge corner) => corner switch
	{
		SectorEdge.XnZp => (x, z + 1),
		SectorEdge.XpZp => (x + 1, z + 1),
		SectorEdge.XpZn => (x + 1, z),
		_ => (x, z)
	};

	/// <summary>
	/// Determines whether the wall at the given sector and direction is allowed to "overdraw",
	/// i.e., extend face geometry beyond the strict floor/ceiling bounds.
	/// <para>
	/// Overdraw is allowed when:<br/>
	/// - The sector is not a wall (non-portal case), OR<br/>
	/// - The sector has a wall portal with <see cref="PortalOpacity.None"/>, and the adjoining
	///   sector is not a solid wall (or is a diagonal wall whose split faces toward this direction).
	/// </para>
	/// </summary>
	private static bool CanOverdraw(Sector sector, Direction direction, Sector? adjoiningSector)
	{
		if (sector.WallPortal is not null)
		{
			if (sector.WallPortal.Opacity is not PortalOpacity.None)
				return false; // Do not allow overdraw on textured portals

			if (adjoiningSector is not null)
			{
				DiagonalSplit adjoiningDiagonalSplit = adjoiningSector.Floor.DiagonalSplit;
				bool isAdjoiningSectorADiagonalWall = adjoiningSector.IsAnyWall && adjoiningDiagonalSplit is not DiagonalSplit.None;

				if (isAdjoiningSectorADiagonalWall)
				{
					// Depending on the direction, we need to check the diagonal split of the adjoining sector, as 2 sides of a diagonal wall can be solid
					return direction switch
					{
						Direction.PositiveZ => adjoiningDiagonalSplit is DiagonalSplit.XnZn or DiagonalSplit.XpZn,
						Direction.PositiveX => adjoiningDiagonalSplit is DiagonalSplit.XnZn or DiagonalSplit.XnZp,
						Direction.NegativeZ => adjoiningDiagonalSplit is DiagonalSplit.XpZp or DiagonalSplit.XnZp,
						Direction.NegativeX => adjoiningDiagonalSplit is DiagonalSplit.XpZp or DiagonalSplit.XpZn,
						_ => false
					};
				}

				return !adjoiningSector.IsAnyWall;
			}
		}

		return !sector.IsAnyWall;
	}

	/// <summary>
	/// What the walls of the four directions differ in.
	/// </summary>
	/// <param name="Start">The corner of the sector where the wall starts.</param>
	/// <param name="End">The corner of the sector where the wall ends.</param>
	/// <param name="NeighborX">The way to the neighbor along the X axis.</param>
	/// <param name="NeighborZ">The way to the neighbor along the Z axis.</param>
	/// <param name="NeighborDirection">The side of the neighbor that touches the wall.</param>
	/// <param name="NeighborStart">The corner of the neighbor at the start of the wall.</param>
	/// <param name="NeighborEnd">The corner of the neighbor at the end of the wall.</param>
	private readonly record struct WallSide(SectorEdge Start, SectorEdge End, int NeighborX, int NeighborZ,
		Direction NeighborDirection, SectorEdge NeighborStart, SectorEdge NeighborEnd);
}
