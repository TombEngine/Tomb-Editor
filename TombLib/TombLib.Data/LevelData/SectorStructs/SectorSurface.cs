#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombLib.LevelData.SectorStructs;

/// <summary>
/// Floor or ceiling surface of a sector.
/// </summary>
/// <remarks>
/// A diagonal split divides the surface into a main half and a step half (<see cref="SurfaceHalf"/>). The four stored corners are the main half and the
/// apex of the step half. The step half has heights of its own at the two diagonal corners only while it is detached (<see cref="StepHalfDetached"/>);
/// otherwise it is flat at the apex.
/// </remarks>
public partial struct SectorSurface
{
	public bool SplitDirectionToggled;
	public DiagonalSplit DiagonalSplit;

	// The step half's own heights at the two diagonal corners; they count only while the flag is set and the surface has a diagonal split. The flag sits
	// in the padding after the split, so it costs no memory.
	private bool _stepHalfDetached;

	/// <summary>
	/// Top-left corner of the split (when viewed on the sector mini-map).
	/// <para>X Negative (left), Z Positive (top).</para>
	/// </summary>
	public int XnZp;

	/// <summary>
	/// Top-right corner of the split (when viewed on the sector mini-map).
	/// <para>X Positive (right), Z Positive (top).</para>
	/// </summary>
	public int XpZp;

	/// <summary>
	/// Bottom-right corner of the split (when viewed on the sector mini-map).
	/// <para>X Positive (right), Z Negative (bottom).</para>
	/// </summary>
	public int XpZn;

	/// <summary>
	/// Bottom-left corner of the split (when viewed on the sector mini-map).
	/// <para>X Negative (left), Z Negative (bottom).</para>
	/// </summary>
	public int XnZn;

	private int _stepAtLowXEnd;
	private int _stepAtHighXEnd;

	/// <summary>
	/// Whether the surface is steep enough for Lara to slide on, by the rule of <see cref="IsSlide"/>.
	/// </summary>
	/// <remarks>A detached step half is a plane of its own, so it counts as well.</remarks>
	public readonly bool HasSlope(bool isUsingClicks = false)
	{
		int maxTilt = isUsingClicks ? 2 : Clicks.ToWorld(2);

		if (IsSlide(XnZp, XpZp, XpZn, XnZn, DiagonalSplit, SplitDirectionIsXEqualsZWithDiagonalSplit, maxTilt))
			return true;

		if (!StepHalfDetached)
			return false;

		// The step half is the main half of the opposite split along the same diagonal.
		DiagonalSplit opposite = DiagonalSplit.GetOpposite();

		return IsSlide(GetHeight(SectorEdge.XnZp, SurfaceHalf.Step), GetHeight(SectorEdge.XpZp, SurfaceHalf.Step),
			GetHeight(SectorEdge.XpZn, SurfaceHalf.Step), GetHeight(SectorEdge.XnZn, SurfaceHalf.Step), opposite, splitXEqualsZ: false, maxTilt);
	}

	/// <summary>
	/// Gets whether a surface is steep enough for Lara to slide on: one of its triangles tilts by more than the limit along X or along Z. This is the tilt
	/// test of the engines (<c>MAX_SLOPE</c> 2 in <c>Lara_Col_TestSlide</c> of TRX; in TombEngine a plane steeper than 36 degrees, which whole clicks give
	/// at the same tilts), so a floor that rises two clicks along X and two along Z is walkable. The flat triangle of a diagonal step or wall does not tilt.
	/// </summary>
	/// <param name="xnZp">The height of the corner of the lower X and the higher Z.</param>
	/// <param name="xpZp">The height of the corner of the higher X and the higher Z.</param>
	/// <param name="xpZn">The height of the corner of the higher X and the lower Z.</param>
	/// <param name="xnZn">The height of the corner of the lower X and the lower Z.</param>
	/// <param name="diagonalSplit">The corner of a diagonal step or wall, or <see cref="DiagonalSplit.None"/>.</param>
	/// <param name="splitXEqualsZ">Whether the diagonal runs from the corner of the lower X and Z to the corner of the higher X and Z.</param>
	/// <param name="maxTilt">The largest tilt across a sector that Lara stands on, in the units of the heights.</param>
	/// <returns><see langword="true"/> when Lara slides on the surface.</returns>
	public static bool IsSlide(int xnZp, int xpZp, int xpZn, int xnZn, DiagonalSplit diagonalSplit, bool splitXEqualsZ, int maxTilt)
	{
		// Each triangle is a plane: its tilt along X is the rise between its two corners on one side of Z, along Z between its two corners on one side of X.
		return diagonalSplit switch
		{
			DiagonalSplit.XnZp => IsTilted(xpZp - xnZp, xnZp - xnZn, maxTilt),
			DiagonalSplit.XpZp => IsTilted(xpZp - xnZp, xpZp - xpZn, maxTilt),
			DiagonalSplit.XpZn => IsTilted(xpZn - xnZn, xpZp - xpZn, maxTilt),
			DiagonalSplit.XnZn => IsTilted(xpZn - xnZn, xnZp - xnZn, maxTilt),
			_ when splitXEqualsZ => IsTilted(xpZp - xnZp, xnZp - xnZn, maxTilt) || IsTilted(xpZn - xnZn, xpZp - xpZn, maxTilt),
			_ => IsTilted(xpZp - xnZp, xpZp - xpZn, maxTilt) || IsTilted(xpZn - xnZn, xnZp - xnZn, maxTilt)
		};

		static bool IsTilted(int tiltX, int tiltZ, int maxTilt)
			=> Math.Abs(tiltX) > maxTilt || Math.Abs(tiltZ) > maxTilt;
	}

	/// <summary>
	/// Whether the surface is a quad that doesn't "fold" diagonally.
	/// </summary>
	public readonly bool IsQuad
		=> DiagonalSplit == DiagonalSplit.None && IsQuad2(XnZp, XpZp, XpZn, XnZn);

	public readonly int IfQuadSlopeX => IsQuad ? XpZp - XnZp : 0;
	public readonly int IfQuadSlopeZ => IsQuad ? XpZp - XpZn : 0;

	/// <summary>
	/// The minimum value of all edges (lowest edge), the detached step half included.
	/// </summary>
	public readonly int Min
	{
		get
		{
			int min = Math.Min(Math.Min(XnZp, XpZp), Math.Min(XpZn, XnZn));
			return StepHalfDetached ? Math.Min(min, Math.Min(_stepAtLowXEnd, _stepAtHighXEnd)) : min;
		}
	}

	/// <summary>
	/// The maximum value of all edges (highest edge), the detached step half included.
	/// </summary>
	public readonly int Max
	{
		get
		{
			int max = Math.Max(Math.Max(XnZp, XpZp), Math.Max(XpZn, XnZn));
			return StepHalfDetached ? Math.Max(max, Math.Max(_stepAtLowXEnd, _stepAtHighXEnd)) : max;
		}
	}

	public bool SplitDirectionIsXEqualsZ
	{
		readonly get
		{
			var p1 = new Vector3(0, XnZp, 0);
			var p2 = new Vector3(1, XpZp, 0);
			var p3 = new Vector3(1, XpZn, 1);
			var p4 = new Vector3(0, XnZn, 1);

			var plane = Plane.CreateFromVertices(p1, p2, p4);
			if (plane.Normal == Vector3.UnitY || plane.Normal == -Vector3.UnitY)
				return !SplitDirectionToggled;

			plane = Plane.CreateFromVertices(p1, p2, p3);
			if (plane.Normal == Vector3.UnitY || plane.Normal == -Vector3.UnitY)
				return SplitDirectionToggled;

			plane = Plane.CreateFromVertices(p2, p3, p4);
			if (plane.Normal == Vector3.UnitY || plane.Normal == -Vector3.UnitY)
				return !SplitDirectionToggled;

			plane = Plane.CreateFromVertices(p3, p4, p1);
			if (plane.Normal == Vector3.UnitY || plane.Normal == -Vector3.UnitY)
				return SplitDirectionToggled;

			// Otherwise
			int min = Math.Min(Math.Min(Math.Min(XnZp, XpZp), XpZn), XnZn);
			int max = Math.Max(Math.Max(Math.Max(XnZp, XpZp), XpZn), XnZn);

			if (XnZp == XpZn && XpZp == XnZn && XpZp != XpZn)
				return SplitDirectionToggled;

			if (min == XnZp && min == XpZn)
				return SplitDirectionToggled;
			if (min == XpZp && min == XnZn)
				return !SplitDirectionToggled;

			if (min == XnZp && max == XpZn)
				return !SplitDirectionToggled;
			if (min == XpZp && max == XnZn)
				return SplitDirectionToggled;
			if (min == XpZn && max == XnZp)
				return !SplitDirectionToggled;
			if (min == XnZn && max == XpZp)
				return SplitDirectionToggled;

			return !SplitDirectionToggled;
		}
		set
		{
			if (value != SplitDirectionIsXEqualsZ)
				SplitDirectionToggled = !SplitDirectionToggled;
		}
	}

	/// <summary>
	/// Checks for DiagonalSplit and takes priority.
	/// </summary>
	public readonly bool SplitDirectionIsXEqualsZWithDiagonalSplit => DiagonalSplit switch
	{
		DiagonalSplit.XnZn or DiagonalSplit.XpZp => false,
		DiagonalSplit.XpZn or DiagonalSplit.XnZp => true,
		DiagonalSplit.None => SplitDirectionIsXEqualsZ,
		_ => throw new ApplicationException("\"DiagonalSplit\" in unknown state."),
	};

	public readonly int GetHeight(SectorEdge edge) => edge switch
	{
		SectorEdge.XnZp => XnZp,
		SectorEdge.XpZp => XpZp,
		SectorEdge.XpZn => XpZn,
		SectorEdge.XnZn => XnZn,
		_ => throw new ArgumentOutOfRangeException(),
	};

	/// <summary>
	/// Returns the lower of the two heights a diagonal corner has when the surface is split (main half and step half); any other corner gives its height.
	/// </summary>
	public readonly int GetActualMin(SectorEdge edge)
	{
		if (DiagonalSplit == DiagonalSplit.None || !DiagonalSplit.IsDiagonalCorner(edge))
			return GetHeight(edge);

		return Math.Min(GetHeight(edge), GetHeight(edge, SurfaceHalf.Step));
	}

	/// <summary>
	/// Returns the higher of the two heights a diagonal corner has when the surface is split (main half and step half); any other corner gives its height.
	/// </summary>
	public readonly int GetActualMax(SectorEdge edge)
	{
		if (DiagonalSplit == DiagonalSplit.None || !DiagonalSplit.IsDiagonalCorner(edge))
			return GetHeight(edge);

		return Math.Max(GetHeight(edge), GetHeight(edge, SurfaceHalf.Step));
	}

	public void SetHeight(SectorEdge edge, int value)
	{
		switch (edge)
		{
			case SectorEdge.XnZp:
				XnZp = value;
				return;

			case SectorEdge.XpZp:
				XpZp = value;
				return;

			case SectorEdge.XpZn:
				XpZn = value;
				return;

			case SectorEdge.XnZn:
				XnZn = value;
				return;

			default:
				throw new ArgumentOutOfRangeException();
		}
	}

	/// <summary>
	/// Makes the surface flat at one height, the detached step half included.
	/// </summary>
	public void SetHeight(int value)
	{
		SetHeight(SectorEdge.XnZn, value);
		SetHeight(SectorEdge.XnZp, value);
		SetHeight(SectorEdge.XpZn, value);
		SetHeight(SectorEdge.XpZp, value);

		if (_stepHalfDetached)
			_stepAtLowXEnd = _stepAtHighXEnd = value;
	}

	public static bool IsQuad2(int hXnZp, int hXpZp, int hXpZn, int hXnZn)
		=> hXpZp - hXpZn == hXnZp - hXnZn
		&& hXpZp - hXnZp == hXpZn - hXnZn;

	public static SectorSurface operator +(SectorSurface first, SectorSurface second)
		=> new() { XpZp = first.XpZp + second.XpZp, XpZn = first.XpZn + second.XpZn, XnZp = first.XnZp + second.XnZp, XnZn = first.XnZn + second.XnZn };

	public static SectorSurface operator -(SectorSurface first, SectorSurface second)
		=> new() { XpZp = first.XpZp - second.XpZp, XpZn = first.XpZn - second.XpZn, XnZp = first.XnZp - second.XnZp, XnZn = first.XnZn - second.XnZn };

	/// <summary>
	/// Converts the coordinates of the sector from world units to click units.
	/// </summary>
	/// <returns>A new <see cref="SectorSurface"/> instance with the coordinates converted to click units.</returns>
	public readonly SectorSurface WorldToClicks() => new()
	{
		SplitDirectionToggled = SplitDirectionToggled,
		DiagonalSplit = DiagonalSplit,
		_stepHalfDetached = _stepHalfDetached,

		XnZp = Clicks.FromWorld(XnZp),
		XpZp = Clicks.FromWorld(XpZp),
		XpZn = Clicks.FromWorld(XpZn),
		XnZn = Clicks.FromWorld(XnZn),

		_stepAtLowXEnd = Clicks.FromWorld(_stepAtLowXEnd),
		_stepAtHighXEnd = Clicks.FromWorld(_stepAtHighXEnd),
	};

	/// <summary>
	/// Rotates and mirrors the surface: its corners, its diagonal split, the step half and the direction of the split of a sloped quad.
	/// </summary>
	/// <param name="transformation">A mirror on X followed by a number of counterclockwise quarter turns.</param>
	public void Transform(RectTransformation transformation)
	{
		bool diagonalChange = transformation.MirrorX != (transformation.QuadrantRotation % 2 != 0);
		bool requiredSplitDirectionIsXEqualsZ = SplitDirectionIsXEqualsZ != diagonalChange;
		DiagonalSplit oldSplit = DiagonalSplit;

		DiagonalSplit = TransformDiagonalSplit(DiagonalSplit, transformation);
		transformation.TransformValueDiagonalQuad(ref XpZp, ref XnZp, ref XnZn, ref XpZn);

		if (_stepHalfDetached && oldSplit != DiagonalSplit.None)
			TransformStepHalf(transformation, oldSplit);

		if (requiredSplitDirectionIsXEqualsZ != SplitDirectionIsXEqualsZ)
			SplitDirectionToggled = !SplitDirectionToggled;
	}

	/// <summary>
	/// Moves the step half's two heights with the corners: they go into a slot per corner, the slots turn like the stored corners, and the new diagonal
	/// corners take them back.
	/// </summary>
	private void TransformStepHalf(RectTransformation transformation, DiagonalSplit oldSplit)
	{
		Span<int> slots = stackalloc int[(int)SectorEdge.Count];
		(SectorEdge oldAtLowXEnd, SectorEdge oldAtHighXEnd) = oldSplit.GetDiagonalCorners();

		slots[(int)oldAtLowXEnd] = _stepAtLowXEnd;
		slots[(int)oldAtHighXEnd] = _stepAtHighXEnd;

		transformation.TransformValueDiagonalQuad(
			ref slots[(int)SectorEdge.XpZp], ref slots[(int)SectorEdge.XnZp], ref slots[(int)SectorEdge.XnZn], ref slots[(int)SectorEdge.XpZn]);

		(SectorEdge atLowXEnd, SectorEdge atHighXEnd) = DiagonalSplit.GetDiagonalCorners();

		_stepAtLowXEnd = slots[(int)atLowXEnd];
		_stepAtHighXEnd = slots[(int)atHighXEnd];
	}

	private static DiagonalSplit TransformDiagonalSplit(DiagonalSplit split, RectTransformation transformation)
	{
		if (transformation.MirrorX)
		{
			split = split switch
			{
				DiagonalSplit.XnZn => DiagonalSplit.XpZn,
				DiagonalSplit.XpZn => DiagonalSplit.XnZn,
				DiagonalSplit.XnZp => DiagonalSplit.XpZp,
				DiagonalSplit.XpZp => DiagonalSplit.XnZp,
				_ => split
			};
		}

		for (int i = 0; i < transformation.QuadrantRotation; ++i)
		{
			split = split switch
			{
				DiagonalSplit.XpZp => DiagonalSplit.XnZp,
				DiagonalSplit.XnZp => DiagonalSplit.XnZn,
				DiagonalSplit.XnZn => DiagonalSplit.XpZn,
				DiagonalSplit.XpZn => DiagonalSplit.XpZp,
				_ => split
			};
		}

		return split;
	}
}
