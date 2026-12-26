#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.SectorGeometry;

/// <summary>
/// The walls of a diagonal step whose halves cross in the middle of the sector. Up to the point where they cross stands the wall that every diagonal step has, which faces the step half
/// and is cut by the extra splits. Beyond it the step half is past the main half, and one face stands there that faces the main half
/// (<see cref="SectorFace.Wall_Diagonal_QA_Reverse"/>, <see cref="SectorFace.Wall_Diagonal_WS_Reverse"/>). The extra splits belong to the wall of the main half, so they do not cut it.
/// Halves that meet at one end and are past each other at the other have only the reverse face.
/// </summary>
public static class CrossingStepWalls
{
	// A line along the diagonal, by its heights at the two ends of the wall. The heights of a ceiling are turned over, so the main half is above the step half where the wall that every
	// diagonal step has stands, on a floor and on a ceiling alike.
	private readonly record struct Line(int Start, int End);

	/// <summary>
	/// Gets the walls of a diagonal step whose step half is past the main half at one end of the diagonal (<see cref="SectorStructs.SectorSurface.HasReverseWall"/>).
	/// </summary>
	/// <param name="wall">The wall of the step, not normalized (<see cref="RoomExtensionMethods.GetDiagonalWallData"/>).</param>
	/// <param name="isFloor">Whether the step is on the floor; otherwise it is on the ceiling.</param>
	/// <returns>The faces; none when the step half is past the main half at no end or at both.</returns>
	public static IReadOnlyList<SectorFaceData> GetFaces(in SectorWallData wall, bool isFloor)
	{
		Line step = isFloor ? new(wall.Start.MinY, wall.End.MinY) : new(-wall.Start.MaxY, -wall.End.MaxY);
		Line main = ToLine(isFloor ? wall.QA : wall.WS, isFloor);
		bool isReverseAtEnd = main.End < step.End;

		if (main.Start < step.Start == isReverseAtEnd)
			return [];

		var faces = new List<SectorFaceData>();
		SectorFace face = isFloor ? SectorFace.Wall_Diagonal_QA : SectorFace.Wall_Diagonal_WS;
		IReadOnlyList<WallSplitData> extraSplits = isFloor ? wall.ExtraFloorSplits : wall.ExtraCeilingSplits;
		Line line = main;

		// Each line draws the part of the wall down to the next one; the last one down to the step half.
		for (int i = 0; i < extraSplits.Count; i++)
		{
			Line next = ToLine(extraSplits[i], isFloor);

			// A split past the line before it does not cut the wall, as on a diagonal step whose halves do not cross.
			if (next.Start > line.Start || next.End > line.End)
				next = line;

			if (next != line)
				AddBand(faces, face, wall, line, next, step, isAtStart: isReverseAtEnd, isFloor);

			line = next;
			face = isFloor ? SectorFaceExtensions.GetExtraFloorSplitFace(Direction.Diagonal, i) : SectorFaceExtensions.GetExtraCeilingSplitFace(Direction.Diagonal, i);
		}

		AddBand(faces, face, wall, line, step, step, isAtStart: isReverseAtEnd, isFloor);

		Vector3 crossing = Crossing(wall, main, step, isFloor);
		SectorFace reverseFace = isFloor ? SectorFace.Wall_Diagonal_QA_Reverse : SectorFace.Wall_Diagonal_WS_Reverse;

		// Seen from the main half, the end of the wall is on the left.
		faces.Add(isReverseAtEnd
			? RightPointed(reverseFace, AtEnd(wall, step.End, isFloor), AtEnd(wall, main.End, isFloor), crossing, isFloor)
			: LeftPointed(reverseFace, AtStart(wall, step.Start, isFloor), AtStart(wall, main.Start, isFloor), crossing, isFloor));

		return faces;
	}

	// Adds the part of the wall between a line and the one below it, from the end where the main half is on its side of the step half to the points where the two lines meet the step half.
	private static void AddBand(List<SectorFaceData> faces, SectorFace face, in SectorWallData wall, Line line, Line next, Line step, bool isAtStart, bool isFloor)
	{
		(int height, int nextHeight, int stepHeight) = isAtStart ? (line.Start, next.Start, step.Start) : (line.End, next.End, step.End);

		if (height <= stepHeight)
			return; // The step half already covers this part

		Vector3 upper = isAtStart ? AtStart(wall, height, isFloor) : AtEnd(wall, height, isFloor);
		Vector3 upperCrossing = Crossing(wall, line, step, isFloor);

		if (nextHeight <= stepHeight)
		{
			Vector3 onStep = isAtStart ? AtStart(wall, stepHeight, isFloor) : AtEnd(wall, stepHeight, isFloor);
			faces.Add(isAtStart ? RightPointed(face, upper, onStep, upperCrossing, isFloor) : LeftPointed(face, upper, onStep, upperCrossing, isFloor));
			return;
		}

		Vector3 nextCrossing = Crossing(wall, next, step, isFloor);

		if (nextHeight == height)
		{
			faces.Add(isAtStart ? LeftPointed(face, upperCrossing, nextCrossing, upper, isFloor) : RightPointed(face, upperCrossing, nextCrossing, upper, isFloor));
			return;
		}

		Vector3 lower = isAtStart ? AtStart(wall, nextHeight, isFloor) : AtEnd(wall, nextHeight, isFloor);
		(Vector3 leftUpper, Vector3 leftLower) = isAtStart ? (upper, lower) : (upperCrossing, nextCrossing);
		(Vector3 rightUpper, Vector3 rightLower) = isAtStart ? (upperCrossing, nextCrossing) : (upper, lower);

		if (!isFloor)
		{
			(leftUpper, leftLower) = (leftLower, leftUpper);
			(rightUpper, rightLower) = (rightLower, rightUpper);
		}

		faces.Add(new SectorFaceData(face, leftUpper, rightUpper, rightLower, leftLower, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)));
	}

	// A triangle with a side on the left and its point on the right. The heights are those of the lines, so on a ceiling the upper point of the side is
	// the lower one in the room.
	private static SectorFaceData RightPointed(SectorFace face, Vector3 upper, Vector3 lower, Vector3 point, bool isFloor)
		=> new(face, isFloor ? upper : lower, point, isFloor ? lower : upper, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), isXEqualYDiagonal: true);

	// A triangle with its point on the left and a side on the right, in the same order.
	private static SectorFaceData LeftPointed(SectorFace face, Vector3 upper, Vector3 lower, Vector3 point, bool isFloor)
		=> new(face, point, isFloor ? upper : lower, isFloor ? lower : upper, new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0), isXEqualYDiagonal: false);

	private static Line ToLine(WallSplitData split, bool isFloor)
		=> isFloor ? new(split.StartY, split.EndY) : new(-split.StartY, -split.EndY);

	private static Vector3 AtStart(in SectorWallData wall, int height, bool isFloor)
		=> new(wall.Start.X * Level.SectorSizeUnit, isFloor ? height : -height, wall.Start.Z * Level.SectorSizeUnit);

	private static Vector3 AtEnd(in SectorWallData wall, int height, bool isFloor)
		=> new(wall.End.X * Level.SectorSizeUnit, isFloor ? height : -height, wall.End.Z * Level.SectorSizeUnit);

	// The point where a line that is above the step half at one end and below it at the other meets the step half.
	private static Vector3 Crossing(in SectorWallData wall, Line line, Line step, bool isFloor)
	{
		float atStart = Math.Abs(line.Start - step.Start);
		float atEnd = Math.Abs(line.End - step.End);

		return Vector3.Lerp(AtStart(wall, step.Start, isFloor), AtEnd(wall, step.End, isFloor), atStart / (atStart + atEnd));
	}
}
