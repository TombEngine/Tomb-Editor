using Nickelony.Toolkit.Windowing;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Settings;

/// <summary>
/// Decides whether the placement that the main window saved can be used on the screens of today. A rectangle that no screen shows enough of (the monitor is gone, or the resolution
/// is lower now) is not used: the window opens at its default size, centered, where the user can reach it.
/// </summary>
public static class WindowPlacementRules
{
	/// <summary>The width in pixels of the window that a screen must show, so that the user can grab it.</summary>
	public const int MinVisibleWidth = 120;

	/// <summary>The height in pixels of the window, from its top edge, that a screen must show, so that the title bar can be grabbed.</summary>
	public const int MinVisibleHeight = 40;

	/// <summary>The largest coordinate or size of a saved rectangle; a number beyond it is a damaged file, not a screen.</summary>
	public const int MaxExtent = 32768;

	/// <summary>
	/// Chooses the bounds that the window opens at.
	/// </summary>
	/// <param name="saved">The placement that was saved, or <see langword="null"/>.</param>
	/// <param name="screens">The screens that exist now.</param>
	/// <returns>The saved rectangle when a screen shows enough of it; otherwise <see langword="null"/>: the window opens at its default size, centered.</returns>
	public static WindowBounds? Resolve(WindowPlacement? saved, IReadOnlyList<ScreenDescriptor> screens)
	{
		if (saved is null || screens.Count == 0)
			return null;

		if (saved.Width <= 0 || saved.Height <= 0 || saved.Width > MaxExtent || saved.Height > MaxExtent)
			return null;

		if (saved.X is not { } x || saved.Y is not { } y)
			return Center(saved, screens);

		if (Math.Abs(x) > MaxExtent || Math.Abs(y) > MaxExtent)
			return null;

		var bounds = new WindowBounds(x, y, saved.Width, saved.Height);

		return screens.Any(screen => IsReachable(bounds, screen.WorkingArea)) ? bounds : null;
	}

	// A size without a position (it comes from the old IDE): the window is centered on the primary screen and never larger than its working area.
	private static WindowBounds Center(WindowPlacement saved, IReadOnlyList<ScreenDescriptor> screens)
	{
		WindowBounds area = (screens.FirstOrDefault(static screen => screen.IsPrimary) ?? screens[0]).WorkingArea;
		int width = Math.Min(saved.Width, area.Width);
		int height = Math.Min(saved.Height, area.Height);

		return new WindowBounds(area.X + ((area.Width - width) / 2), area.Y + ((area.Height - height) / 2), width, height);
	}

	/// <summary>
	/// Tells whether a window can be grabbed on a screen: enough of it lies on the working area, and its top edge (the title bar) is on the area too.
	/// </summary>
	/// <param name="window">The rectangle of the window.</param>
	/// <param name="area">The working area of a screen.</param>
	/// <returns><see langword="true"/> when the user can reach the window on that screen.</returns>
	public static bool IsReachable(WindowBounds window, WindowBounds area)
	{
		int width = Math.Min(window.Right, area.Right) - Math.Max(window.X, area.X);
		int height = Math.Min(window.Bottom, area.Bottom) - Math.Max(window.Y, area.Y);

		// A window may start a little above the area (the invisible resize border of a frame), but not with its title bar off the screen.
		bool titleBarShown = window.Y >= area.Y - 16 && window.Y <= area.Bottom - MinVisibleHeight;

		return titleBarShown && width >= Math.Min(MinVisibleWidth, window.Width) && height >= Math.Min(MinVisibleHeight, window.Height);
	}
}
