using Nickelony.Toolkit.Windowing;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Settings;

/// <summary>
/// Decides where the main window opens from the placement that it saved and the screens that exist now. The size and the maximized state are never dropped: a rectangle that the
/// screens do not show (the monitor is gone, or the resolution is lower now) is moved onto the nearest work area and shrunk to it, as <see cref="WindowFitPlanner"/> of the Toolkit does
/// for any window, so the title bar can be reached. Only a placement that is not a placement (a size of zero, or a number that no screen can have) is refused.
/// </summary>
public static class WindowPlacementRules
{
	/// <summary>The largest coordinate or size of a saved placement; a number beyond it is a damaged file, not a screen.</summary>
	public const int MaxExtent = 32768;

	/// <summary>
	/// Chooses the bounds that the window opens at.
	/// </summary>
	/// <param name="saved">The placement that was saved, or <see langword="null"/>.</param>
	/// <param name="screens">The screens that exist now.</param>
	/// <param name="dpiScale">The scale of the monitor that the size is turned into pixels at: 1.0 at 96 dpi. A size that was saved in pixels (the old IDE) is turned into units at this scale first.</param>
	/// <param name="minWidth">The least width of the window in device-independent units.</param>
	/// <param name="minHeight">The least height of the window in device-independent units.</param>
	/// <returns>The plan with the bounds in pixels and the screen they are on; <see langword="null"/> when nothing usable was saved: the window opens at its default size, centered.</returns>
	public static WindowFitPlan? Resolve(WindowPlacement? saved, IReadOnlyList<ScreenDescriptor> screens, double dpiScale, double minWidth, double minHeight)
	{
		if (saved is null || screens.Count == 0 || !double.IsFinite(dpiScale) || dpiScale <= 0.0)
			return null;

		saved = saved.WithSizeInUnits(dpiScale);

		if (!double.IsFinite(saved.Width) || !double.IsFinite(saved.Height) || saved.Width <= 0.0 || saved.Height <= 0.0 || saved.Width * dpiScale > MaxExtent || saved.Height * dpiScale > MaxExtent)
			return null;

		(int width, int height) = saved.GetPixelSize(dpiScale);

		if (saved.X is not { } x || saved.Y is not { } y)
			return Center(width, height, screens);

		if (Math.Abs(x) > MaxExtent || Math.Abs(y) > MaxExtent)
			return null;

		return WindowFitPlanner.Plan(new WindowFitRequest
		{
			Bounds = new WindowBounds(x, y, width, height),
			Screens = screens,
			MinWidth = (int)Math.Round(minWidth * dpiScale),
			MinHeight = (int)Math.Round(minHeight * dpiScale)
		});
	}

	// A size without a position (it comes from the old IDE): the window is centered on the primary screen and never larger than its working area.
	private static WindowFitPlan Center(int width, int height, IReadOnlyList<ScreenDescriptor> screens)
	{
		int index = Math.Max(0, screens.ToList().FindIndex(static screen => screen.IsPrimary));
		WindowBounds area = screens[index].WorkingArea;
		int fittedWidth = Math.Min(width, area.Width);
		int fittedHeight = Math.Min(height, area.Height);

		return new WindowFitPlan(new WindowBounds(area.X + ((area.Width - fittedWidth) / 2), area.Y + ((area.Height - fittedHeight) / 2), fittedWidth, fittedHeight), index, WasAdjusted: true);
	}
}
