using Nickelony.Toolkit.Windowing;
using System;
using Point = System.Drawing.Point;

namespace TombLib.WPF;

/// <summary>
/// Converts between the position that is remembered for a window and the bounds it opens at. Every value is in the pixels of the
/// virtual desktop, so the conversion is the same on monitors of any scale and runs without real monitors.
/// </summary>
/// <remarks>
/// The position is kept per window kind in a configuration that every running instance of an application shares. A window with an
/// owner keeps its position relative to the frame of the owner: each instance opens the window next to its own owner, and a window
/// that the user keeps beside its owner, on the same monitor or on the next one, opens there again. A window without an owner keeps
/// its position on the desktop. The bounds still have to be fitted to the monitors that exist now, which
/// <see cref="WindowFitPlanner"/> does.
/// </remarks>
public static class RememberedWindowPosition
{
    /// <summary>Gets the position to remember for a window.</summary>
    /// <param name="window">The bounds of the window.</param>
    /// <param name="owner">The frame of the owner on screen, or <see langword="null"/> when the window has no visible owner.</param>
    /// <returns>
    /// The offset of the top-left corner of the window from the top-left corner of the frame of its owner, or the top-left corner of
    /// the window on the desktop when it has no owner.
    /// </returns>
    public static Point Remember(WindowBounds window, WindowBounds? owner)
        => owner is { } frame ? new(window.X - frame.X, window.Y - frame.Y) : new(window.X, window.Y);

    /// <summary>Gets the bounds a window wants at the position remembered for it.</summary>
    /// <param name="remembered">The position that <see cref="Remember"/> returned.</param>
    /// <param name="window">The bounds of the window now, whose size is kept.</param>
    /// <param name="owner">The frame of the owner on screen, or <see langword="null"/> when the window has no visible owner.</param>
    /// <returns>The bounds of the window moved to the remembered position, before they are fitted to the monitors.</returns>
    public static WindowBounds Restore(Point remembered, WindowBounds window, WindowBounds? owner)
    {
        (int originX, int originY) = owner is { } frame ? (frame.X, frame.Y) : (0, 0);

        return window with { X = originX + remembered.X, Y = originY + remembered.Y };
    }

    /// <summary>Moves a window to the position remembered for it, and moves it again when the move changed its display scale.</summary>
    /// <remarks>
    /// A window that the move takes onto a monitor of another scale gets the size it has there from the window system, but it was
    /// fitted with its size on the monitor it came from: on a monitor of a lower scale that size is too tall and pushes the window up,
    /// on one of a higher scale it is too short to keep the window in the work area. So it is fitted again with its size on the
    /// monitor it opens on. That size is made from the size before the first fit when the first fit cut it to the work area: a window
    /// made on a monitor of a higher scale can be too large there and yet fit at the scale it opens at.
    /// </remarks>
    /// <param name="remembered">The position that <see cref="Remember"/> returned.</param>
    /// <param name="owner">The frame of the owner on screen, or <see langword="null"/> when the window has no visible owner.</param>
    /// <param name="readBounds">Reads the bounds of the window now.</param>
    /// <param name="readScale">Reads the display scale of the window now.</param>
    /// <param name="fit">Fits the given bounds to the monitors, moves the window there and returns the plan it followed.</param>
    /// <returns>
    /// The action that fits the window again at the scale it has when the action runs, for a window whose display scale changes only
    /// after the move, when it is shown. Only its first run does anything: at its new size a window that straddles two monitors can
    /// belong to the other one, whose scale gives it the old size back, and the two would take turns for ever.
    /// </returns>
    public static Action Place(Point remembered, WindowBounds? owner, Func<WindowBounds> readBounds, Func<double> readScale, Func<WindowBounds, WindowFitPlan> fit)
    {
        WindowBounds made = readBounds();
        double madeScale = readScale();
        WindowFitPlan first = fit(Restore(remembered, made, owner));
        bool isCut = first.Bounds.Width < made.Width || first.Bounds.Height < made.Height;

        void FitAgain()
        {
            WindowBounds bounds = readBounds();

            if (isCut)
            {
                double ratio = readScale() / madeScale;
                bounds = bounds with { Width = (int)Math.Round(made.Width * ratio), Height = (int)Math.Round(made.Height * ratio) };
            }

            _ = fit(Restore(remembered, bounds, owner));
        }

        if (readScale() != madeScale)
            FitAgain();

        bool isFittedAgain = false;

        return () =>
        {
            if (isFittedAgain)
                return;

            isFittedAgain = true;
            FitAgain();
        };
    }
}
