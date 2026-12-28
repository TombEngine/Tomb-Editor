#nullable enable

using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TombLib.WPF;

/// <summary>
/// Restores the size, the position and the maximized state of a <see cref="Window"/> from an <see cref="IWindowPlacementStore"/> and keeps them there when the window
/// closes. A position of (-1,-1) means "never moved": the window keeps the placement of its <see cref="Window.WindowStartupLocation"/>, as an owned window that
/// was closed exactly at that offset from its owner does too. The position is in the pixels of the virtual desktop, relative to the frame of the owner for an owned
/// window (see <see cref="RememberedWindowPosition"/>), and the restored window is kept on the monitors that exist now.
/// </summary>
public static class WindowConfiguration
{
    /// <summary>
    /// Restores a window from the properties <c>Window_&lt;key&gt;_Size</c>, <c>_Position</c> and <c>_Maximized</c> of a configuration
    /// (<see cref="ConfigurationWindowPlacementStore"/>) and keeps it there when it closes.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="key">The key of the window, or <see langword="null"/> for the name of its class.</param>
    public static void ConfigureWindow(Window window, ConfigurationBase config, string? key = null)
    {
        if (window is null || config is null)
            return;

        ConfigureWindow(window, new ConfigurationWindowPlacementStore(config), key ?? window.GetType().Name);
    }

    /// <summary>
    /// Restores a window from a store and hooks <see cref="Window.Closing"/> of the window and of its owners to keep it there. Call it once the window has its owner.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="store">Where the places of the windows are kept.</param>
    /// <param name="key">The key of the window in the store.</param>
    public static void ConfigureWindow(Window window, IWindowPlacementStore store, string key)
    {
        LoadWindowProperties(window, store.Read(key));
        window.Closing += (_, _) => SaveWindowProperties(window, store, key);

        // A window that closes with its owner gets no Closing of its own, and has no place any more when it is closed.
        Window[] owners = [.. GetOwners(window)];

        foreach (Window owner in owners)
            owner.Closing += HandleOwnerClosing;

        window.Closed += (_, _) =>
        {
            foreach (Window owner in owners)
                owner.Closing -= HandleOwnerClosing;
        };

        void HandleOwnerClosing(object? sender, CancelEventArgs e)
            => SaveWindowProperties(window, store, key);
    }

    /// <summary>
    /// Applies <see cref="ConfigureWindow(Window, ConfigurationBase, string?)"/> to the window of the dialog service that shows a dialog view.
    /// </summary>
    /// <remarks>
    /// Call it once the view is loaded. A dialog whose view sets <see cref="Dialogs.DialogView.WindowWidth"/> and
    /// <see cref="Dialogs.DialogView.WindowHeight"/> has a window of a set size, so its size is restored and saved as well; a dialog that is sized by its
    /// view keeps its measured size, so only its position is.
    /// </remarks>
    public static void ConfigureWindow(FrameworkElement view, ConfigurationBase config, string? key = null)
    {
        if (Window.GetWindow(view) is { } window)
            ConfigureWindow(window, config, key);
    }

    /// <summary>
    /// Applies <see cref="ConfigureWindow(Window, IWindowPlacementStore, string)"/> to the window of the dialog service that shows a dialog view; call it once the
    /// view is loaded.
    /// </summary>
    /// <param name="view">The view of the dialog.</param>
    /// <param name="store">Where the places of the windows are kept.</param>
    /// <param name="key">The key of the window in the store.</param>
    public static void ConfigureWindow(FrameworkElement view, IWindowPlacementStore store, string key)
    {
        if (Window.GetWindow(view) is { } window)
            ConfigureWindow(window, store, key);
    }

    private static IEnumerable<Window> GetOwners(Window window)
    {
        for (Window? owner = GetOwner(window); owner is not null; owner = GetOwner(owner))
            yield return owner;
    }

    // The window that the dialog service opens over the main window has its owner as a handle only.
    private static Window? GetOwner(Window window)
        => window.Owner ?? (new WindowInteropHelper(window).Owner is var handle and not 0 ? HwndSource.FromHwnd(handle)?.RootVisual as Window : null);

    private static void LoadWindowProperties(Window window, StoredWindowPlacement placement)
    {
        // Auto-sized dialogs must keep their measured size: applying a persisted size (e.g. one
        // saved by the previous form) would leave a dead band beyond the content.
        if (window.SizeToContent == SizeToContent.Manual && placement.Size is { } s)
        {
            window.Width = s.Width;
            window.Height = s.Height;

            // Re-center after resizing: ConfigureWindow runs on Loaded, after CenterOwner has already
            // positioned the (differently sized) window, so changing the size would leave it off-center.
            RecenterOnOwner(window);
        }

        bool isMaximized = placement.IsMaximized is true;

        // (-1,-1) means the user never moved the window, so the WindowStartupLocation placement stays in effect.
        if (placement.Position is { } position && (position.X != -1 || position.Y != -1))
            RestorePlacementOnceCreated(window, position, isMaximized);
        else if (isMaximized)
            window.WindowState = WindowState.Maximized;
    }

    private static void RecenterOnOwner(Window window)
    {
        if (window.WindowStartupLocation != WindowStartupLocation.CenterOwner)
            return;

        // A shown window, such as the one of the dialog service, centers on its WPF or native owner in device pixels.
        if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
        {
            _ = window.TryCenterOverOwner();
            return;
        }

        if (window.Owner is null)
            return;

        // A maximized owner reports its restored Left and Top, so use its real screen position.
        var owner = window.Owner;
        var ownerOrigin = owner.WindowState == WindowState.Normal || PresentationSource.FromVisual(owner) is not { } source
            ? new System.Windows.Point(owner.Left, owner.Top)
            : source.CompositionTarget.TransformFromDevice.Transform(owner.PointToScreen(new System.Windows.Point(0.0, 0.0)));

        window.Left = ownerOrigin.X + (owner.ActualWidth - window.Width) / 2.0;
        window.Top = ownerOrigin.Y + (owner.ActualHeight - window.Height) / 2.0;
    }

    private static void RestorePlacementOnceCreated(Window window, Point position, bool isMaximized)
    {
        if (new WindowInteropHelper(window).Handle != IntPtr.Zero)
        {
            _ = RestorePlacement(window, position, isMaximized);
            return;
        }

        // Moving the window needs its native handle. Creating it now would run ahead of the start-up of the window, such as the
        // viewports a main window builds after it is configured, so the placement waits until Show creates the handle, which is
        // still before the window appears.
        void RestoreWhenCreated(object? sender, EventArgs e)
        {
            window.SourceInitialized -= RestoreWhenCreated;

            var normalSize = new System.Windows.Size(window.Width, window.Height);

            if (RestorePlacement(window, position, isMaximized) is { } fitAgain)
                FitAgainWhenShownAtAnotherScale(window, normalSize, fitAgain);
        }

        window.SourceInitialized += RestoreWhenCreated;
    }

    // A hidden window that was moved onto a monitor of another scale may learn of the scale only when it is shown.
    private static void FitAgainWhenShownAtAnotherScale(Window window, System.Windows.Size normalSize, Action fitAgain)
    {
        // WPF gives the window its size at the new scale after it raised the event, so the fit waits for that.
        void HandleDpiChanged(object sender, DpiChangedEventArgs e)
            => window.Dispatcher.BeginInvoke(() =>
            {
                if (window.WindowState == WindowState.Normal)
                {
                    fitAgain();
                }
                else if (window.WindowState == WindowState.Maximized && window.SizeToContent == SizeToContent.Manual)
                {
                    // A move would take the window out of the maximized state. WPF gives a size that is set now to the window when it is restored.
                    window.Width = normalSize.Width;
                    window.Height = normalSize.Height;
                }
            });

        // From here on a change of the scale means that the user moved the window.
        void HandleContentRendered(object? sender, EventArgs e)
        {
            window.DpiChanged -= HandleDpiChanged;
            window.ContentRendered -= HandleContentRendered;
        }

        window.DpiChanged += HandleDpiChanged;
        window.ContentRendered += HandleContentRendered;
    }

    // The position is kept in the pixels of the virtual desktop, which mean the same on every monitor whatever its scale. The answer fits the window there again, or is null when it was not placed.
    private static Action? RestorePlacement(Window window, Point position, bool isMaximized)
    {
        Action? fitAgain = null;

        if (TryGetOwnerFrame(window, out var ownerFrame))
        {
            // For SizeToContent windows WPF applies CenterOwner/CenterScreen only once the final
            // size is known after Loaded, which would override the position restored here.
            window.WindowStartupLocation = WindowStartupLocation.Manual;

            fitAgain = RememberedWindowPosition.Place(position, ownerFrame, window.GetBounds, () => VisualTreeHelper.GetDpi(window).PixelsPerDip, bounds => window.FitToScreens(bounds));
        }

        // A maximized window is maximized on the monitor it was moved to.
        if (isMaximized)
            window.WindowState = WindowState.Maximized;

        return fitAgain;
    }

    // The frame of the owner that the position of an owned window is relative to, or null for a window without a visible owner.
    // A minimized owner has no frame on screen, so a position cannot be taken from it or given to it.
    private static bool TryGetOwnerFrame(Window window, out WindowBounds? ownerFrame)
    {
        ownerFrame = window.GetOwnerBounds();
        return ownerFrame is not null || window.GetVisibleOwner() is null;
    }

    private static void SaveWindowProperties(Window window, IWindowPlacementStore store, string key)
    {
        if (window.WindowState == WindowState.Minimized)
            return;

        bool isMaximized = window.WindowState == WindowState.Maximized;
        Size? size = null;
        Point? position = null;

        if (!isMaximized)
        {
            // Auto-sized dialogs get their size from their content. See LoadWindowProperties.
            if (window.SizeToContent == SizeToContent.Manual)
                size = new Size((int)window.Width, (int)window.Height);

            if (TryGetOwnerFrame(window, out var ownerFrame))
                position = RememberedWindowPosition.Remember(window.GetBounds(), ownerFrame);
        }

        store.Write(key, new StoredWindowPlacement(position, size, isMaximized));
    }
}
