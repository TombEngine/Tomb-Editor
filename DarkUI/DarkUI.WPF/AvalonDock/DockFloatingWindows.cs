using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;

namespace DarkUI.WPF.AvalonDock;

/// <summary>
/// Tells a host about every floating window of a <see cref="DockingManager"/>, however the window came to be.
/// </summary>
/// <remarks>
/// <see cref="DockingManager.LayoutFloatingWindowControlCreated"/> is raised for a window the user drags out,
/// but not for one that a restored layout brings back. The second source is the <c>Loaded</c> event of the
/// window itself (a class handler, so it needs no cooperation from the window): every floating window is shown
/// once, restored or not, and raises it.
/// </remarks>
public static class DockFloatingWindows
{
    private static readonly ConditionalWeakTable<DockingManager, List<Observer>> s_observers = new();

    static DockFloatingWindows()
    {
        EventManager.RegisterClassHandler(typeof(LayoutFloatingWindowControl), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnWindowLoaded));
    }

    /// <summary>
    /// Calls <paramref name="onWindow"/> once for every floating window the manager has now and every one it gets
    /// later, as early as the window can be reached (before it is shown when the manager says so, otherwise when it
    /// is loaded). A window that goes away and comes back as a new window is reported again.
    /// </summary>
    /// <param name="manager">The docking manager whose floating windows are watched.</param>
    /// <param name="onWindow">The action to run for each window.</param>
    public static void Observe(DockingManager manager, Action<LayoutFloatingWindowControl> onWindow)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(onWindow);

        var observer = new Observer(onWindow);
        s_observers.GetOrCreateValue(manager).Add(observer);

        manager.LayoutFloatingWindowControlCreated += (_, e) => observer.Notify(e.LayoutFloatingWindowControl);

        foreach (LayoutFloatingWindowControl window in manager.FloatingWindows.ToList())
            observer.Notify(window);
    }

    private static void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not LayoutFloatingWindowControl { Model.Root.Manager: { } manager } window)
            return;

        if (!s_observers.TryGetValue(manager, out List<Observer>? observers))
            return;

        foreach (Observer observer in observers.ToList())
            observer.Notify(window);
    }

    private sealed class Observer(Action<LayoutFloatingWindowControl> callback)
    {
        private readonly ConditionalWeakTable<LayoutFloatingWindowControl, object> _seen = new();

        public void Notify(LayoutFloatingWindowControl window)
        {
            if (_seen.TryGetValue(window, out _))
                return;

            _seen.Add(window, this);
            callback(window);
        }
    }
}
