#nullable enable

using DarkUI.WPF.Extensions;
using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace WadTool.Controls;

/// <summary>Puts the window of a dialog beside a 3D view whose picture changes with the dialog.</summary>
internal static class WindowBesideView
{
    private const int Gap = 8;

    /// <summary>Moves a shown window beside a view.</summary>
    /// <param name="window">The window.</param>
    /// <param name="view">The bounds of the view, in pixels of the virtual desktop.</param>
    public static void Place(Window window, WindowBounds view)
    {
        if (WindowWorkArea.GetPixelsAt(new Point(view.X + (view.Width / 2.0), view.Y + (view.Height / 2.0))) is not { } area)
            return;

        _ = window.FitToScreens(Choose(view, window.GetBounds(), new WindowBounds((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height)));
    }

    /// <summary>Chooses the place of a window: at the right of the view, else at its left, below or above it. Where it has no room anywhere, it goes where it covers the least of the view.</summary>
    /// <param name="view">The bounds of the view.</param>
    /// <param name="window">The bounds of the window, whose size stays.</param>
    /// <param name="screen">The area that the window has to stay in.</param>
    /// <returns>The bounds of the window.</returns>
    public static WindowBounds Choose(WindowBounds view, WindowBounds window, WindowBounds screen)
    {
        IEnumerable<WindowBounds> places =
        [
            window with { X = view.Right + Gap, Y = view.Y },
            window with { X = view.X - Gap - window.Width, Y = view.Y },
            window with { X = view.X, Y = view.Bottom + Gap },
            window with { X = view.X, Y = view.Y - Gap - window.Height }
        ];

        return places.Select(place => KeepInside(place, screen)).MinBy(place => GetSharedArea(place, view));
    }

    private static WindowBounds KeepInside(WindowBounds window, WindowBounds screen)
        => window with
        {
            X = Math.Max(screen.X, Math.Min(window.X, screen.Right - window.Width)),
            Y = Math.Max(screen.Y, Math.Min(window.Y, screen.Bottom - window.Height))
        };

    private static long GetSharedArea(WindowBounds first, WindowBounds second)
        => (long)Math.Max(0, Math.Min(first.Right, second.Right) - Math.Max(first.X, second.X)) * Math.Max(0, Math.Min(first.Bottom, second.Bottom) - Math.Max(first.Y, second.Y));
}
