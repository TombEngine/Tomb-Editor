#nullable enable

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
/// from its <see cref="Window.WindowStartupLocation"/>, mirroring the previous behavior.
/// The position is in the pixels of the virtual desktop. It is kept on the work area of a monitor, and an
/// owned window only takes it when it lies on the monitor of the owner (see <see cref="RememberedWindowPosition"/>).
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

        // (-1,-1) means the user never moved the window, so the WindowStartupLocation placement stays in effect.
        if (pos is Point p && (p.X != -1 || p.Y != -1))
            RestorePosition(window, p);

        if (max is bool m && m)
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

    // The position is kept in the pixels of the virtual desktop, which mean the same on every monitor whatever its scale.
    private static void RestorePosition(Window window, Point position)
    {
        var remembered = window.GetBounds() with { X = position.X, Y = position.Y };

        if (RememberedWindowPosition.Plan(remembered, window.GetOwnerBounds(), MonitorWorkAreas.Read()) is not { } bounds)
            return;

        // For SizeToContent windows WPF applies CenterOwner/CenterScreen only once the final
        // size is known after Loaded, which would override the position restored here.
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.FitToScreens(bounds);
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

            var bounds = window.GetBounds();
            config.GetType().GetProperty(prefix + "_Position")?.SetValue(config, new Point(bounds.X, bounds.Y));
        }
    }
}
