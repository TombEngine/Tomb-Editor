using Nickelony.Toolkit.Windowing;
using System;
using System.Collections.Generic;

namespace TombLib.WPF;

/// <summary>
/// Decides whether a window opens at the position it was closed at. Every value is in the pixels of the virtual desktop, so the decision
/// is the same on monitors of any scale and runs without real monitors.
/// </summary>
/// <remarks>
/// The position is kept per window kind in a configuration that every running instance of an application shares. An instance on another
/// monitor would open its dialogs where the other instance last closed them, so an owned window only takes the position when it lies on
/// the monitor of its owner.
/// </remarks>
public static class RememberedWindowPosition
{
    /// <summary>Plans where a window with a remembered position opens.</summary>
    /// <param name="remembered">The window at the remembered position, with its current size.</param>
    /// <param name="owner">The frame of the owner on screen, or <see langword="null"/> when the window has no visible owner.</param>
    /// <param name="workAreas">The work area (without the taskbar) of every monitor.</param>
    /// <returns>
    /// The bounds to open at: the remembered position moved onto the work area of the monitor that the window covers most, or of the
    /// nearest one when it covers none, with the size unchanged. A window larger than the work area starts at its top-left corner.
    /// <see langword="null"/> when the window has an owner and the remembered position is not on the monitor of the owner, or when no
    /// monitor is known, so the window keeps its start location, such as the center of the owner.
    /// </returns>
    public static WindowBounds? Plan(WindowBounds remembered, WindowBounds? owner, IReadOnlyList<WindowBounds> workAreas)
    {
        if (workAreas.Count == 0)
            return null;

        int screen = FindScreen(remembered, workAreas, out bool isCovered);

        if (owner is { } ownerBounds && (!isCovered || FindScreen(ownerBounds, workAreas, out _) != screen))
            return null;

        WindowBounds area = workAreas[screen];
        int x = Math.Clamp(remembered.X, area.X, Math.Max(area.X, area.Right - remembered.Width));
        int y = Math.Clamp(remembered.Y, area.Y, Math.Max(area.Y, area.Bottom - remembered.Height));

        return remembered with { X = x, Y = y };
    }

    // The monitor whose work area the bounds cover most; the nearest one when they cover none.
    private static int FindScreen(WindowBounds bounds, IReadOnlyList<WindowBounds> workAreas, out bool isCovered)
    {
        int best = 0;
        long bestOverlap = 0;
        double bestGap = double.MaxValue;

        for (int index = 0; index < workAreas.Count; index++)
        {
            WindowBounds area = workAreas[index];
            long overlap = Overlap(area, bounds);

            if (overlap > bestOverlap)
            {
                best = index;
                bestOverlap = overlap;
            }
            else if (bestOverlap == 0 && overlap == 0)
            {
                double gap = Gap(area, bounds);

                if (gap < bestGap)
                {
                    best = index;
                    bestGap = gap;
                }
            }
        }

        isCovered = bestOverlap > 0;
        return best;
    }

    private static long Overlap(WindowBounds area, WindowBounds bounds)
    {
        long width = Math.Min(area.Right, bounds.Right) - (long)Math.Max(area.X, bounds.X);
        long height = Math.Min(area.Bottom, bounds.Bottom) - (long)Math.Max(area.Y, bounds.Y);

        return width > 0 && height > 0 ? width * height : 0;
    }

    private static double Gap(WindowBounds area, WindowBounds bounds)
    {
        double gapX = Math.Max(0.0, Math.Max(area.X - (double)bounds.Right, bounds.X - (double)area.Right));
        double gapY = Math.Max(0.0, Math.Max(area.Y - (double)bounds.Bottom, bounds.Y - (double)area.Bottom));

        return Math.Sqrt((gapX * gapX) + (gapY * gapY));
    }
}
