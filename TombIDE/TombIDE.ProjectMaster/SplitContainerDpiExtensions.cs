using System;
using System.Windows.Forms;

namespace TombIDE.ProjectMaster;

/// <summary>
/// Makes a <see cref="SplitContainer"/> follow the DPI of its monitor (plan phase 5, DPI awareness).
/// </summary>
/// <remarks>
/// WinForms scales the panel minimum sizes and the splitter distance of a split container separately from its own size,
/// so after the first scaling on a high-DPI monitor, or after a DPI change, the panels end up offset and far smaller
/// than the container. The designer therefore leaves the minimum sizes and the splitter distance at their defaults, and this
/// extension sets them in pixels of the current monitor once the control has its handle and after every DPI change.
/// </remarks>
internal static class SplitContainerDpiExtensions
{
	/// <summary>
	/// Sets the panel minimum sizes (given in pixels at 100 percent) and centers the splitter, now and after each DPI change.
	/// </summary>
	/// <param name="splitContainer">The split container.</param>
	/// <param name="panel1MinSize">The minimum size of the first panel at 100 percent.</param>
	/// <param name="panel2MinSize">The minimum size of the second panel at 100 percent.</param>
	public static void ScaleSplitterOnDpiChange(this SplitContainer splitContainer, int panel1MinSize, int panel2MinSize)
	{
		splitContainer.HandleCreated += (_, _) => ApplyLater(splitContainer, panel1MinSize, panel2MinSize);
		splitContainer.DpiChangedAfterParent += (_, _) => ApplyLater(splitContainer, panel1MinSize, panel2MinSize);
	}

	private static void ApplyLater(SplitContainer splitContainer, int panel1MinSize, int panel2MinSize)
	{
		if (splitContainer.IsHandleCreated)
			splitContainer.BeginInvoke(() => Apply(splitContainer, panel1MinSize, panel2MinSize));
	}

	private static void Apply(SplitContainer splitContainer, int panel1MinSize, int panel2MinSize)
	{
		float scale = splitContainer.DeviceDpi / 96.0f;
		int available = splitContainer.Orientation == Orientation.Vertical ? splitContainer.Width : splitContainer.Height;
		int half = (available - splitContainer.SplitterWidth) / 2;

		// A container that is narrower than both minimums gives each panel half of the space instead.
		int minimum1 = Math.Min((int)(panel1MinSize * scale), half);
		int minimum2 = Math.Min((int)(panel2MinSize * scale), half);

		splitContainer.Panel1MinSize = minimum1;
		splitContainer.Panel2MinSize = minimum2;
		splitContainer.SplitterDistance = Math.Clamp(half, minimum1, available - minimum2 - splitContainer.SplitterWidth);
	}
}
