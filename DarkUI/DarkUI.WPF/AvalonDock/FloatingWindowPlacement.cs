using System;
using System.Collections.Generic;
using System.Windows;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Pure geometry that keeps a floating dock window reachable. All rectangles share one coordinate space
/// (the virtual screen in device pixels), so the logic runs without real monitors.
/// </summary>
public static class FloatingWindowPlacement
{
    /// <summary>Height of the window strip that has to stay on a monitor so the caption can be grabbed.</summary>
    public const double CaptionHeight = 24.0;

    /// <summary>Smallest width of the caption strip that has to be on a monitor.</summary>
    public const double MinimumVisibleWidth = 48.0;

    /// <summary>Smallest height of the caption strip that has to be on a monitor.</summary>
    public const double MinimumVisibleHeight = 16.0;

    /// <summary>
    /// Returns <see langword="true"/> when enough of the caption strip of the window lies inside a work area
    /// to grab it with the mouse.
    /// </summary>
    /// <param name="window">The window bounds.</param>
    /// <param name="workAreas">The work area of every monitor.</param>
    public static bool IsReachable(Rect window, IReadOnlyList<Rect> workAreas)
    {
        ArgumentNullException.ThrowIfNull(workAreas);

        if (window.IsEmpty)
            return false;

        var caption = new Rect(window.Left, window.Top, window.Width, Math.Min(CaptionHeight, window.Height));
        double requiredWidth = Math.Min(MinimumVisibleWidth, caption.Width);
        double requiredHeight = Math.Min(MinimumVisibleHeight, caption.Height);

        foreach (Rect workArea in workAreas)
        {
            Rect visible = Rect.Intersect(caption, workArea);

            if (!visible.IsEmpty && visible.Width >= requiredWidth && visible.Height >= requiredHeight)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the bounds a floating window should have: the input when its caption is reachable,
    /// otherwise the same size (reduced to the work area when larger) moved onto the nearest work area.
    /// </summary>
    /// <param name="window">The window bounds.</param>
    /// <param name="workAreas">The work area of every monitor. When empty, the window is left as it is.</param>
    public static Rect Rescue(Rect window, IReadOnlyList<Rect> workAreas)
    {
        ArgumentNullException.ThrowIfNull(workAreas);

        if (workAreas.Count == 0 || window.IsEmpty || IsReachable(window, workAreas))
            return window;

        Rect target = FindNearest(window, workAreas);
        double width = Math.Min(window.Width, target.Width);
        double height = Math.Min(window.Height, target.Height);
        double left = Math.Clamp(window.Left, target.Left, target.Right - width);
        double top = Math.Clamp(window.Top, target.Top, target.Bottom - height);

        return new Rect(left, top, width, height);
    }

    private static Rect FindNearest(Rect window, IReadOnlyList<Rect> workAreas)
    {
        Rect best = workAreas[0];
        double bestGap = double.MaxValue;
        double bestCenter = double.MaxValue;
        var windowCenter = new Point(window.Left + (window.Width / 2.0), window.Top + (window.Height / 2.0));

        foreach (Rect workArea in workAreas)
        {
            double gapX = Math.Max(0.0, Math.Max(workArea.Left - window.Right, window.Left - workArea.Right));
            double gapY = Math.Max(0.0, Math.Max(workArea.Top - window.Bottom, window.Top - workArea.Bottom));
            double gap = Math.Sqrt((gapX * gapX) + (gapY * gapY));

            double centerX = windowCenter.X - (workArea.Left + (workArea.Width / 2.0));
            double centerY = windowCenter.Y - (workArea.Top + (workArea.Height / 2.0));
            double center = Math.Sqrt((centerX * centerX) + (centerY * centerY));

            if (gap < bestGap || (gap == bestGap && center < bestCenter))
            {
                best = workArea;
                bestGap = gap;
                bestCenter = center;
            }
        }

        return best;
    }
}
