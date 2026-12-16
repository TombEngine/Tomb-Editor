using System;

namespace TombIDE.Core;

/// <summary>
/// The arithmetic of a progress that is made of steps: each step covers a part of the whole bar.
/// </summary>
internal static class ProgressMath
{
	/// <summary>
	/// Maps the fraction of a step onto the part of the whole bar that the step covers. A fraction of 1 ends exactly at <paramref name="end"/>, whatever the rounding of the floating
	/// point numbers says, so that the next step starts where this one ended and the bar never goes back.
	/// </summary>
	/// <param name="start">Where the step starts on the whole bar, from 0 to 1.</param>
	/// <param name="end">Where the step ends on the whole bar.</param>
	/// <param name="fraction">How far the step is, from 0 to 1.</param>
	/// <returns>The position on the whole bar.</returns>
	public static double Scale(double start, double end, double fraction)
		=> Math.Min(end, start + ((end - start) * fraction));
}
