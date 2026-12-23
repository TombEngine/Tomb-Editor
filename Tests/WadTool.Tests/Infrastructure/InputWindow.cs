using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;

namespace WadTool.Tests.Infrastructure;

/// <summary>
/// Shows a view in an active window and gives it keys and clicks as routed events, so a test sees which control has the keyboard focus and who takes a key.
/// </summary>
internal sealed class InputWindow : IDisposable
{
    private readonly Window _window;

    /// <summary>Shows a view.</summary>
    /// <param name="view">The view.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="height">The height of the window.</param>
    public InputWindow(FrameworkElement view, double width = 800.0, double height = 600.0)
    {
        _window = new Window { Content = view, Width = width, Height = height, Left = 0.0, Top = 0.0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false };
        _window.Show();
        _window.Activate();
        Flush();
    }

    /// <summary>Runs an action while the views that it makes are design time views, whose 3D panels start no rendering device.</summary>
    /// <param name="action">The action.</param>
    public static void WithoutRendering(Action action)
    {
        LicenseContext previous = LicenseManager.CurrentContext;
        LicenseManager.CurrentContext = new DesigntimeLicenseContext();

        try
        {
            action();
        }
        finally
        {
            LicenseManager.CurrentContext = previous;
        }
    }

    /// <summary>Finds the elements of a type below an element.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="parent">The element.</param>
    /// <returns>The elements, from the top to the bottom.</returns>
    public static IEnumerable<T> Find<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);

            if (child is T match)
                yield return match;

            foreach (T inner in Find<T>(child))
                yield return inner;
        }
    }

    /// <summary>Lets the window lay itself out and run what waits.</summary>
    public static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Gives an element the keyboard focus.</summary>
    /// <param name="element">The element.</param>
    public static void Focus(UIElement element)
    {
        Keyboard.Focus(element);
        Flush();

        Assert.IsTrue(element.IsKeyboardFocusWithin, "The element has the keyboard focus.");
    }

    /// <summary>Presses a key on the control that has the keyboard focus.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers that are held.</param>
    /// <returns><see langword="true"/> when the view took the key before the control got it.</returns>
    public bool Press(Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        // A window of an earlier test that closes late can take the keyboard away.
        if (!_window.IsKeyboardFocusWithin)
        {
            _window.Activate();
            Flush();
        }

        Assert.IsTrue(_window.IsKeyboardFocusWithin, "The window has the keyboard.");

        KeyEventArgs e = SyntheticKeyEvents.KeyDown(PresentationSource.FromVisual(_window)!, key, modifiers);

        Keyboard.FocusedElement.RaiseEvent(e);
        Flush();

        return e.Handled;
    }

    /// <summary>Presses a mouse button on an element: the preview, and the press itself when nothing took it.</summary>
    /// <param name="element">The element.</param>
    /// <param name="button">The button.</param>
    public static void Click(UIElement element, MouseButton button = MouseButton.Left)
    {
        var preview = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        element.RaiseEvent(preview);

        if (!preview.Handled)
            element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button) { RoutedEvent = Mouse.MouseDownEvent });

        Mouse.Capture(null);
        Flush();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _window.Close();
        Flush();
    }
}
