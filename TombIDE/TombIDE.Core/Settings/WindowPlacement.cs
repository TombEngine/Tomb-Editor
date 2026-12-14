using Nickelony.Toolkit.Windowing;
using System;

namespace TombIDE.Core.Settings;

/// <summary>
/// Where the main window was when it closed: the position of its top-left corner in the physical pixels of the virtual desktop, its size in device-independent units (the size that
/// WPF reports, which is the same on a monitor of any scale), and whether it was maximized (the position and the size are those it returns to).
/// </summary>
/// <remarks>
/// The size is kept in device-independent units so that restoring it on a monitor of another scale cannot make the window grow or shrink at each start: the pixels are made from the units
/// at the scale of the monitor that the window opens on.
/// </remarks>
/// <param name="X">The distance of the left edge from the top-left corner of the primary screen; negative for a screen to the left of it. <see langword="null"/> when the position is not known (the size comes from the old IDE): the window is centered.</param>
/// <param name="Y">The distance of the top edge from the top-left corner of the primary screen; negative for a screen above it. <see langword="null"/> when the position is not known.</param>
/// <param name="Width">The width in device-independent units (1/96 inch).</param>
/// <param name="Height">The height in device-independent units (1/96 inch).</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
/// <param name="SizeIsInPixels">Whether <paramref name="Width"/> and <paramref name="Height"/> are device pixels instead of units: the old WinForms IDE saved its size in pixels, and the scale of the monitor that the window opens on is not known when it is imported, so the first restore converts it (<see cref="WithSizeInUnits"/>).</param>
public sealed record WindowPlacement(int? X, int? Y, double Width, double Height, bool IsMaximized, bool SizeIsInPixels = false)
{
	/// <summary>
	/// Gets the placement with its size in device-independent units: a size in pixels (<see cref="SizeIsInPixels"/>) is divided by the scale of the monitor that the window opens on; a size in
	/// units is returned as it is.
	/// </summary>
	/// <param name="dpiScale">The scale of the monitor: 1.0 at 96 dpi, 1.5 at 144 dpi.</param>
	/// <returns>The placement in units.</returns>
	public WindowPlacement WithSizeInUnits(double dpiScale)
		=> SizeIsInPixels && double.IsFinite(dpiScale) && dpiScale > 0.0
			? this with { Width = Math.Round(Width / dpiScale, 2), Height = Math.Round(Height / dpiScale, 2), SizeIsInPixels = false }
			: this;

	/// <summary>
	/// Makes the placement of a window from its bounds in pixels.
	/// </summary>
	/// <param name="bounds">The bounds of the window in the physical pixels of the virtual desktop (those it returns to when it is maximized).</param>
	/// <param name="dpiScale">The scale of the monitor that the window is on: 1.0 at 96 dpi, 1.5 at 144 dpi.</param>
	/// <param name="isMaximized">Whether the window is maximized.</param>
	/// <returns>The placement.</returns>
	public static WindowPlacement Capture(WindowBounds bounds, double dpiScale, bool isMaximized)
		=> new(bounds.X, bounds.Y, Math.Round(bounds.Width / dpiScale, 2), Math.Round(bounds.Height / dpiScale, 2), isMaximized);

	/// <summary>
	/// Gets the size of the window in pixels on a monitor of a scale.
	/// </summary>
	/// <param name="dpiScale">The scale of the monitor: 1.0 at 96 dpi, 1.5 at 144 dpi.</param>
	/// <returns>The width and the height in pixels, at least 1.</returns>
	public (int Width, int Height) GetPixelSize(double dpiScale)
		=> (Math.Max(1, (int)Math.Round(Width * dpiScale)), Math.Max(1, (int)Math.Round(Height * dpiScale)));
}
