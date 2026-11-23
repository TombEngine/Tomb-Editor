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
/// <para>
/// This is the one place that learns about the floating windows of a manager, and the host duties belong to the code
/// that observes here (the key routing and the modeless keyboard interop of a WinForms host, which
/// <c>WorkbenchKeyRouter.AttachFloatingWindows</c> does). The <c>AttachWindow</c> hook of the CodeKit AvalonDock presenter reaches
/// the same windows and must not repeat those duties.
/// </para>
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
    /// <returns>
    /// The handle that stops the observation: it removes the observer and its event handler, so a window that appears afterwards is
    /// no concern of the caller. Disposing it twice does no harm.
    /// </returns>
    public static IDisposable Observe(DockingManager manager, Action<LayoutFloatingWindowControl> onWindow)
    {
        var observer = new Observer(manager, onWindow);

        s_observers.GetOrCreateValue(manager).Add(observer);
        manager.LayoutFloatingWindowControlCreated += observer.HandleCreated;

        foreach (LayoutFloatingWindowControl window in manager.FloatingWindows.ToList())
            observer.Notify(window);

        return observer;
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

    private sealed class Observer(DockingManager manager, Action<LayoutFloatingWindowControl> callback) : IDisposable
    {
        private readonly ConditionalWeakTable<LayoutFloatingWindowControl, object> _seen = new();

        private bool _isDisposed;

        public void HandleCreated(object? sender, LayoutFloatingWindowControlCreatedEventArgs e)
            => Notify(e.LayoutFloatingWindowControl);

        public void Notify(LayoutFloatingWindowControl window)
        {
            if (_isDisposed || _seen.TryGetValue(window, out _))
                return;

            _seen.Add(window, this);
            callback(window);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            manager.LayoutFloatingWindowControlCreated -= HandleCreated;

            if (s_observers.TryGetValue(manager, out List<Observer>? observers))
                observers.Remove(this);
        }
    }
}
