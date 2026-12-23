using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// A view in an active window, so that its controls take the keyboard focus, with the key, mouse and drag events that a user causes. The events are raised on the element: no mouse and no
/// keyboard is needed.
/// </summary>
internal sealed class ShownView : IDisposable
{
    private readonly Window _window;

    /// <summary>Shows a view.</summary>
    /// <param name="view">The view.</param>
    /// <param name="dataContext">The view model, or <see langword="null"/> when the view made its own.</param>
    /// <param name="width">The width of the window.</param>
    /// <param name="height">The height of the window.</param>
    public ShownView(FrameworkElement view, object? dataContext = null, double width = 900.0, double height = 600.0)
    {
        if (dataContext is not null)
            view.DataContext = dataContext;

        _window = new Window
        {
            Content = view,
            Width = width,
            Height = height,
            Left = 20.0,
            Top = 20.0,
            WindowStartupLocation = WindowStartupLocation.Manual
        };

        _window.Show();
        _window.Activate();
        Pump();
    }

    /// <summary>Runs everything that the dispatcher has queued.</summary>
    public static void Pump()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    /// <summary>Gives the keyboard focus to an element.</summary>
    /// <param name="element">The element.</param>
    public static void Focus(UIElement element)
    {
        Assert.IsTrue(element.Focus(), $"{element.GetType().Name} takes the focus.");
        Pump();
    }

    /// <summary>Presses a key on an element, first as the preview event and then, when nothing took it, as the bubbling one.</summary>
    /// <param name="target">The element with the focus.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers that the event reports.</param>
    /// <returns>Whether something took the key.</returns>
    public static bool Press(UIElement target, Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        PresentationSource source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("The element is not shown.");
        KeyEventArgs preview = SyntheticKeyEvents.KeyDown(source, key, modifiers);

        target.RaiseEvent(preview);

        if (!preview.Handled)
        {
            KeyEventArgs bubble = SyntheticKeyEvents.KeyDown(source, key, modifiers);

            bubble.RoutedEvent = Keyboard.KeyDownEvent;
            target.RaiseEvent(bubble);
            Pump();

            return bubble.Handled;
        }

        Pump();

        return true;
    }

    /// <summary>Presses a mouse button on an element once or several times.</summary>
    /// <param name="target">The element under the mouse.</param>
    /// <param name="clicks">How many presses follow each other.</param>
    public static void Click(UIElement target, int clicks = 1)
    {
        for (int count = 1; count <= clicks; count++)
        {
            foreach (RoutedEvent routed in new[] { UIElement.PreviewMouseDownEvent, UIElement.MouseDownEvent })
            {
                var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routed };

                typeof(MouseButtonEventArgs).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(e, count);
                target.RaiseEvent(e);

                if (e.Handled)
                    break;
            }
        }

        Mouse.Capture(null);
        Pump();
    }

    /// <summary>Raises a drag event on an element.</summary>
    /// <param name="target">The element under the mouse.</param>
    /// <param name="routed">The event, such as <see cref="DragDrop.DragOverEvent"/>; its preview event is raised before it.</param>
    /// <param name="data">What is dragged.</param>
    /// <param name="position">The place of the mouse on the element.</param>
    /// <returns>The effect that the user sees.</returns>
    public static DragDropEffects Drag(UIElement target, RoutedEvent routed, object data, Point position = default)
    {
        RoutedEvent preview = routed == DragDrop.DragEnterEvent ? DragDrop.PreviewDragEnterEvent
            : routed == DragDrop.DragOverEvent ? DragDrop.PreviewDragOverEvent
            : DragDrop.PreviewDropEvent;

        ConstructorInfo constructor = typeof(DragEventArgs).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
        var e = (DragEventArgs)constructor.Invoke([new DataObject(data.GetType(), data), DragDropKeyStates.LeftMouseButton, DragDropEffects.Copy | DragDropEffects.Move, target, position]);

        e.Effects = e.AllowedEffects;

        foreach (RoutedEvent phase in new[] { preview, routed })
        {
            e.RoutedEvent = phase;
            target.RaiseEvent(e);

            if (e.Handled)
                break;
        }

        Pump();

        return e.Effects;
    }

    /// <summary>Finds the elements of a type below an element, parents before children.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="root">The element.</param>
    public static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        => LayoutFit.Descendants(root).OfType<T>();

    /// <inheritdoc/>
    public void Dispose()
    {
        _window.Close();
        Pump();
    }
}
