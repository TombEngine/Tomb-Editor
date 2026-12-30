using AvalonDock;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Changes the panels of a dock without taking the keyboard focus from the user. The dock itself makes a panel that is shown the active one, and its floating window would become the active window.
/// </summary>
public static class DockWithoutFocus
{
    /// <summary>
    /// Runs a change and gives the focus back.
    /// </summary>
    /// <param name="dock">The docking manager.</param>
    /// <param name="change">Shows or hides panels.</param>
    public static void Run(DockingManager dock, Action change)
    {
        object? active = dock.ActiveContent;
        IInputElement? focused = Keyboard.FocusedElement;
        Window[] windows = [.. dock.FloatingWindows.Where(static window => window is { IsVisible: false, ShowActivated: true })];

        foreach (Window window in windows)
            window.ShowActivated = false;

        change();

        // WPF shows the window in a turn of its own.
        dock.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            foreach (Window window in windows)
                window.ShowActivated = true;
        });

        dock.ActiveContent = active;

        if (focused is not null && focused != Keyboard.FocusedElement)
            _ = Keyboard.Focus(focused);
    }
}
