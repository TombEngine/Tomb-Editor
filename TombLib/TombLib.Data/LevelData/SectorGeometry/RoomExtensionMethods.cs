#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorGeometry;

/// <summary>
/// Extension methods on <see cref="Room"/> for computing per-sector wall geometry data
/// (<see cref="SectorWallData"/>) in each cardinal and diagonal direction.
/// <para>
/// Each method gathers the floor/ceiling heights from the sector and its neighbor (or adjoining
/// portal room), applies diagonal split corrections, and optionally normalizes the result to
/// prevent overdraw artifacts.
/// </para>
/// </summary>
public static class RoomExtensionMethods
{
	/// <summary>
	/// Computes the wall data for the +Z (north-facing) edge of sector (<paramref name="x"/>, <paramref name="z"/>).
	/// The wall runs from corner (x+1, z+1) to (x, z+1), facing toward the +Z neighbor.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	public static SectorWallData GetPositiveZWallData(this Room room, int x, int z, bool normalize)
	{
		Sector sector = room.Sectors[x, z];
		Sector neighborSector = room.Sectors[x, z + 1];
		Sector? adjoiningSector = null;

		int startMinY = neighborSector.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn),
			startMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn),

			endMinY = neighborSector.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn),
			endMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn),

			qaStartY = sector.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp),
			qaEndY = sector.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp),

			wsStartY = sector.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp),
			wsEndY = sector.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZp),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZp)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZp),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZp)));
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
			int facingX = x + (room.Position.X - adjoiningRoom.Position.X);

			adjoiningSector = adjoiningRoom.GetSectorTry(facingX, adjoiningRoom.NumZSectors - 2);

			int qAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp) ?? 0);
			int qBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp) ?? 0);

			// A step half of the sector keeps its own heights on its edges.
			if (sector.Floor.HalfOf(Direction.PositiveZ) == SurfaceHalf.Main)
			{
				qaStartY = qAportal - room.Position.Y;
				qaEndY = qBportal - room.Position.Y;
			}

			int wAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp) ?? 0);
			int wBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp) ?? 0);

			if (sector.Ceiling.HalfOf(Direction.PositiveZ) == SurfaceHalf.Main)
			{
				wsStartY = wAportal - room.Position.Y;
				wsEndY = wBportal - room.Position.Y;
			}

			WallSplitData newSplit;

			for (int i = 0; i < adjoiningSector?.ExtraFloorSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZp),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZp));

				if (i >= extraFloorSplits.Count)
					extraFloorSplits.Add(newSplit);
				else
					extraFloorSplits[i] = newSplit;
			}

			for (int i = 0; i < adjoiningSector?.ExtraCeilingSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZp),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZp));

				if (i >= extraCeilingSplits.Count)
					extraCeilingSplits.Add(newSplit);
				else
					extraCeilingSplits[i] = newSplit;
			}
		}

		var wall = new SectorWallData
		(
			direction: Direction.PositiveZ,

			start: new WallEndData
			(
				x: x + 1,
				z: z + 1,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: x,
				z: z + 1,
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

			canOverdraw: CanOverdraw(sector, Direction.PositiveZ, adjoiningSector)
		);

		return normalize
			? wall.Normalize(sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit)
			: wall;
	}

	/// <summary>
	/// Computes the wall data for the -Z (south-facing) edge of sector (<paramref name="x"/>, <paramref name="z"/>).
	/// The wall runs from corner (x, z) to (x+1, z), facing toward the -Z neighbor.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	public static SectorWallData GetNegativeZWallData(this Room room, int x, int z, bool normalize)
	{
		Sector sector = room.Sectors[x, z];
		Sector neighborSector = room.Sectors[x, z - 1];
		Sector? adjoiningSector = null;

		int startMinY = neighborSector.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp),
			startMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XnZp),

			endMinY = neighborSector.Floor.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp),
			endMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.PositiveZ, SectorEdge.XpZp),

			qaStartY = sector.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn),
			qaEndY = sector.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn),

			wsStartY = sector.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn),
			wsEndY = sector.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZn),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZn)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZn),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZn)));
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
			int facingX = x + (room.Position.X - adjoiningRoom.Position.X);

			adjoiningSector = adjoiningRoom.GetSectorTry(facingX, 1);

			int qAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn) ?? 0);
			int qBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn) ?? 0);

			// A step half of the sector keeps its own heights on its edges.
			if (sector.Floor.HalfOf(Direction.NegativeZ) == SurfaceHalf.Main)
			{
				qaStartY = qAportal - room.Position.Y;
				qaEndY = qBportal - room.Position.Y;
			}

			int wAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XnZn) ?? 0);
			int wBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.NegativeZ, SectorEdge.XpZn) ?? 0);

			if (sector.Ceiling.HalfOf(Direction.NegativeZ) == SurfaceHalf.Main)
			{
				wsStartY = wAportal - room.Position.Y;
				wsEndY = wBportal - room.Position.Y;
			}

			WallSplitData newSplit;

			for (int i = 0; i < adjoiningSector?.ExtraFloorSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZn),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZn));

				if (i >= extraFloorSplits.Count)
					extraFloorSplits.Add(newSplit);
				else
					extraFloorSplits[i] = newSplit;
			}

			for (int i = 0; i < adjoiningSector?.ExtraCeilingSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZn),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZn));

				if (i >= extraCeilingSplits.Count)
					extraCeilingSplits.Add(newSplit);
				else
					extraCeilingSplits[i] = newSplit;
			}
		}

		var wall = new SectorWallData
		(
			direction: Direction.NegativeZ,

			start: new WallEndData
			(
				x: x,
				z: z,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: x + 1,
				z: z,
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

			canOverdraw: CanOverdraw(sector, Direction.NegativeZ, adjoiningSector)
		);

		return normalize
			? wall.Normalize(sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit)
			: wall;
	}

	/// <summary>
	/// Computes the wall data for the +X (east-facing) edge of sector (<paramref name="x"/>, <paramref name="z"/>).
	/// The wall runs from corner (x+1, z) to (x+1, z+1), facing toward the +X neighbor.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	public static SectorWallData GetPositiveXWallData(this Room room, int x, int z, bool normalize)
	{
		Sector sector = room.Sectors[x, z];
		Sector neighborSector = room.Sectors[x + 1, z];
		Sector? adjoiningSector = null;

		int startMinY = neighborSector.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn),
			startMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn),

			endMinY = neighborSector.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp),
			endMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp),

			qaStartY = sector.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn),
			qaEndY = sector.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp),

			wsStartY = sector.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn),
			wsEndY = sector.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZn),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZp)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZn),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZp)));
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
			int facingZ = z + (room.Position.Z - adjoiningRoom.Position.Z);

			adjoiningSector = adjoiningRoom.GetSectorTry(adjoiningRoom.NumXSectors - 2, facingZ);

			int qAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn) ?? 0);
			int qBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp) ?? 0);

			// A step half of the sector keeps its own heights on its edges.
			if (sector.Floor.HalfOf(Direction.PositiveX) == SurfaceHalf.Main)
			{
				qaStartY = qAportal - room.Position.Y;
				qaEndY = qBportal - room.Position.Y;
			}

			int wAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn) ?? 0);
			int wBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp) ?? 0);

			if (sector.Ceiling.HalfOf(Direction.PositiveX) == SurfaceHalf.Main)
			{
				wsStartY = wAportal - room.Position.Y;
				wsEndY = wBportal - room.Position.Y;
			}

			WallSplitData newSplit;

			for (int i = 0; i < adjoiningSector?.ExtraFloorSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZn),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XpZp));

				if (i >= extraFloorSplits.Count)
					extraFloorSplits.Add(newSplit);
				else
					extraFloorSplits[i] = newSplit;
			}

			for (int i = 0; i < adjoiningSector?.ExtraCeilingSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZn),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XpZp));

				if (i >= extraCeilingSplits.Count)
					extraCeilingSplits.Add(newSplit);
				else
					extraCeilingSplits[i] = newSplit;
			}
		}

		var wall = new SectorWallData
		(
			direction: Direction.PositiveX,

			start: new WallEndData
			(
				x: x + 1,
				z: z,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: x + 1,
				z: z + 1,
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

			canOverdraw: CanOverdraw(sector, Direction.PositiveX, adjoiningSector)
		);

		return normalize
			? wall.Normalize(sector.Floor.DiagonalSplit, sector.Ceiling.DiagonalSplit)
			: wall;
	}

	/// <summary>
	/// Computes the wall data for the -X (west-facing) edge of sector (<paramref name="x"/>, <paramref name="z"/>).
	/// The wall runs from corner (x, z+1) to (x, z), facing toward the -X neighbor.
	/// </summary>
	/// <param name="room">The room containing the sector.</param>
	/// <param name="x">Sector X coordinate.</param>
	/// <param name="z">Sector Z coordinate.</param>
	/// <param name="normalize">Whether to normalize splits to prevent overdraw.</param>
	public static SectorWallData GetNegativeXWallData(this Room room, int x, int z, bool normalize)
	{
		Sector sector = room.Sectors[x, z];
		Sector neighborSector = room.Sectors[x - 1, z];
		Sector? adjoiningSector = null;

		int startMinY = neighborSector.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp),
			startMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZp),

			endMinY = neighborSector.Floor.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn),
			endMaxY = neighborSector.Ceiling.GetEdgeHeight(Direction.PositiveX, SectorEdge.XpZn),

			qaStartY = sector.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp),
			qaEndY = sector.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn),

			wsStartY = sector.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp),
			wsEndY = sector.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn);

		List<WallSplitData>
			extraFloorSplits = new(),
			extraCeilingSplits = new();

		for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
		{
			extraFloorSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZp),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZn)));
		}

		for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
		{
			extraCeilingSplits.Add(new WallSplitData(
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZp),
				sector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZn)));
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
			int facingZ = z + (room.Position.Z - adjoiningRoom.Position.Z);

			adjoiningSector = adjoiningRoom.GetSectorTry(1, facingZ);

			int qAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp) ?? 0);
			int qBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Floor.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn) ?? 0);

			// A step half of the sector keeps its own heights on its edges.
			if (sector.Floor.HalfOf(Direction.NegativeX) == SurfaceHalf.Main)
			{
				qaStartY = qAportal - room.Position.Y;
				qaEndY = qBportal - room.Position.Y;
			}

			int wAportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZp) ?? 0);
			int wBportal = adjoiningRoom.Position.Y + (adjoiningSector?.Ceiling.GetEdgeHeight(Direction.NegativeX, SectorEdge.XnZn) ?? 0);

			if (sector.Ceiling.HalfOf(Direction.NegativeX) == SurfaceHalf.Main)
			{
				wsStartY = wAportal - room.Position.Y;
				wsEndY = wBportal - room.Position.Y;
			}

			WallSplitData newSplit;

			for (int i = 0; i < adjoiningSector?.ExtraFloorSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZp),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraFloorSplit(i), SectorEdge.XnZn));

				if (i >= extraFloorSplits.Count)
					extraFloorSplits.Add(newSplit);
				else
					extraFloorSplits[i] = newSplit;
			}

			for (int i = 0; i < adjoiningSector?.ExtraCeilingSplits.Count; i++)
			{
				newSplit = new WallSplitData(adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZp),
					adjoiningRoom.Position.Y - room.Position.Y + adjoiningSector.GetHeight(SectorVerticalPartExtensions.GetExtraCeilingSplit(i), SectorEdge.XnZn));

				if (i >= extraCeilingSplits.Count)
					extraCeilingSplits.Add(newSplit);
				else
					extraCeilingSplits[i] = newSplit;
			}
		}

		var wall = new SectorWallData
		(
			direction: Direction.NegativeX,

			start: new WallEndData
			(
				x: x,
				z: z + 1,
				minY: startMinY,
				maxY: startMaxY
			),

			end: new WallEndData
			(
				x: x,
				z: z,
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

			canOverdraw: CanOverdraw(sector, Direction.NegativeX, adjoiningSector)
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
}
