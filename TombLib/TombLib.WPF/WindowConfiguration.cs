#nullable enable

using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using System;
using System.Windows;
using System.Windows.Interop;

namespace TombLib.WPF;

/// <summary>
/// WPF counterpart of <see cref="TombLib.Utils.ConfigurationBase"/>'s
/// <c>Configuration.ConfigureWindow(Form, ConfigurationBase)</c>.
/// Persists a <see cref="Window"/>'s size, position and maximized flag into
/// <see cref="ConfigurationBase"/> properties named <c>Window_&lt;key&gt;_Size / _Position / _Maximized</c>.
/// A position of (-1,-1) (the config default) means "never moved": the window keeps the placement
/// from its <see cref="Window.WindowStartupLocation"/>, mirroring the previous behavior; an owned window
/// that was closed exactly at that offset from its owner opens at its start location too.
/// The position is in the pixels of the virtual desktop, relative to the frame of the owner for an owned window
/// (see <see cref="RememberedWindowPosition"/>), and the restored window is kept on the monitors that exist now.
/// </summary>
public static class WindowConfiguration
{
    /// <summary>
    /// Load size/position/maximized state from <paramref name="config"/> onto <paramref name="window"/>,
    /// then hook <see cref="Window.Closing"/> to save it back. Pass <paramref name="key"/> when the
    /// previous form name differs from the WPF window's class name, so existing user configs
    /// keep applying.
    /// </summary>
    public static void ConfigureWindow(Window window, ConfigurationBase config, string? key = null)
    {
        if (window is null || config is null)
            return;

        var effectiveKey = key ?? window.GetType().Name;
        LoadWindowProperties(window, config, effectiveKey);
        window.Closing += (_, _) => SaveWindowProperties(window, config, effectiveKey);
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

    private static void LoadWindowProperties(Window window, ConfigurationBase config, string key)
    {
        var prefix = "Window_" + key;
        var size = config.GetType().GetProperty(prefix + "_Size")?.GetValue(config);
        var pos = config.GetType().GetProperty(prefix + "_Position")?.GetValue(config);
        var max = config.GetType().GetProperty(prefix + "_Maximized")?.GetValue(config);

        // Auto-sized dialogs must keep their measured size: applying a persisted size (e.g. one
        // saved by the previous form) would leave a dead band beyond the content.
        if (window.SizeToContent == SizeToContent.Manual && size is Size s)
        {
            window.Width = s.Width;
            window.Height = s.Height;

            // Re-center after resizing: ConfigureWindow runs on Loaded, after CenterOwner has already
            // positioned the (differently sized) window, so changing the size would leave it off-center.
            RecenterOnOwner(window);
        }

        bool isMaximized = max is true;

        // (-1,-1) means the user never moved the window, so the WindowStartupLocation placement stays in effect.
        if (pos is Point position && (position.X != -1 || position.Y != -1))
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
            RestorePlacement(window, position, isMaximized);
            return;
        }

        // Moving the window needs its native handle. Creating it now would run ahead of the start-up of the window, such as the
        // viewports a main window builds after it is configured, so the placement waits until Show creates the handle, which is
        // still before the window appears.
        void RestoreWhenCreated(object? sender, EventArgs e)
        {
            window.SourceInitialized -= RestoreWhenCreated;
            RestorePlacement(window, position, isMaximized);
        }

        window.SourceInitialized += RestoreWhenCreated;
    }

    // The position is kept in the pixels of the virtual desktop, which mean the same on every monitor whatever its scale.
    private static void RestorePlacement(Window window, Point position, bool isMaximized)
    {
        if (TryGetOwnerFrame(window, out var ownerFrame))
        {
            // For SizeToContent windows WPF applies CenterOwner/CenterScreen only once the final
            // size is known after Loaded, which would override the position restored here.
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.FitToScreens(RememberedWindowPosition.Restore(position, window.GetBounds(), ownerFrame));
        }

        // A maximized window is maximized on the monitor it was moved to.
        if (isMaximized)
            window.WindowState = WindowState.Maximized;
    }

    // The frame of the owner that the position of an owned window is relative to, or null for a window without a visible owner.
    // A minimized owner has no frame on screen, so a position cannot be taken from it or given to it.
    private static bool TryGetOwnerFrame(Window window, out WindowBounds? ownerFrame)
    {
        ownerFrame = window.GetOwnerBounds();
        return ownerFrame is not null || window.GetVisibleOwner() is null;
    }

    private static void SaveWindowProperties(Window window, ConfigurationBase config, string key)
    {
        if (window.WindowState == WindowState.Minimized)
            return;

        var prefix = "Window_" + key;
        config.GetType().GetProperty(prefix + "_Maximized")?.SetValue(config, window.WindowState == WindowState.Maximized);

        if (window.WindowState != WindowState.Maximized)
        {
            // Auto-sized dialogs get their size from their content. See LoadWindowProperties.
            if (window.SizeToContent == SizeToContent.Manual)
                config.GetType().GetProperty(prefix + "_Size")?.SetValue(config, new Size((int)window.Width, (int)window.Height));

            if (TryGetOwnerFrame(window, out var ownerFrame))
                config.GetType().GetProperty(prefix + "_Position")?.SetValue(config, RememberedWindowPosition.Remember(window.GetBounds(), ownerFrame));
        }
    }
}
