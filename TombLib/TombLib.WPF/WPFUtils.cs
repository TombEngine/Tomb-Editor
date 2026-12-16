using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using TombLib.Services;

namespace TombLib.WPF;

public static class WPFUtils
{
    private const uint RootAncestor = 2;

    /// <summary>Returns only windows the calling thread owns; from a thread that does not own the application it returns none.</summary>
    internal static IEnumerable<Window> OpenWindows
    {
        get
        {
            if (Application.Current is { } application)
                return application.CheckAccess() ? application.Windows.OfType<Window>() : [];

            return PresentationSource.CurrentSources.OfType<HwndSource>()
                .Where(source => source.CheckAccess())
                .Select(source => source.RootVisual)
                .OfType<Window>()
                .Where(window => window.CheckAccess());
        }
    }

    /// <summary>Gets the active WPF window handle for native dialog ownership.</summary>
    public static IWindowOwner GetWindowOwner()
        => new WindowOwner(GetOwnerWindow(IntPtr.Zero) is { } window ? new WindowInteropHelper(window).Handle : IntPtr.Zero);

    /// <summary>Resolves a native owner handle, falling back to the active or main WPF window.</summary>
    public static Window? GetOwnerWindow(IntPtr handle)
    {
        var rootHandle = handle == IntPtr.Zero ? IntPtr.Zero : GetAncestor(handle, RootAncestor);
        Window? active = null;

        foreach (var window in OpenWindows)
        {
            if (rootHandle != IntPtr.Zero && new WindowInteropHelper(window).Handle == rootHandle)
                return window;

            if (window.IsActive)
                active = window;
        }

        if (active is not null)
            return active;

        return Application.Current is { } application && application.CheckAccess() ? application.MainWindow : null;
    }

    public static IEnumerable<Control> AllSubControls(DependencyObject? depObj)
    {
        if (depObj is null)
            yield break;

        foreach (var child in LogicalTreeHelper.GetChildren(depObj))
        {
            if (child is DependencyObject dpo)
            {
                if (child is Control t)
                    yield return t;

                foreach (Control childOfChild in AllSubControls(dpo))
                    yield return childOfChild;
            }
        }
    }

    private sealed record WindowOwner(IntPtr Handle) : IWindowOwner;

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);
}
