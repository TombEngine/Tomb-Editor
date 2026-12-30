using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace TestSupport;

/// <summary>
/// Shows the content of a window that a test does not want to start (its handlers read the files of the user, or need a graphics device) in a plain window outside of the screen, so
/// that the parts that wait for a real window, such as the docking manager, lay themselves out.
/// </summary>
internal sealed class ShownContent : IDisposable
{
    private readonly Window _source;
    private readonly Window _window;

    // Windows keeps a window to the size of the screen, which is smaller than the content on some machines, so the content has a size of its own.
    private readonly Border _frame;

    /// <summary>Moves the content of a window to a plain window and shows that.</summary>
    /// <param name="source">The window, which has not been shown.</param>
    /// <param name="width">The width of the content.</param>
    /// <param name="height">The height of the content.</param>
    public ShownContent(Window source, double width, double height, double left = -10000)
    {
        _source = source;

        object content = source.Content;

        source.Content = null;

        _frame = new Border { Width = width, Height = height, Child = (UIElement)content };

        _window = new Window
        {
            Content = new Canvas { Children = { _frame } },
            DataContext = source.DataContext,
            Resources = source.Resources,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Width = width,
            Height = height,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = left,
            Top = left,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        _window.Show();
        Settle();
    }

    /// <summary>Gets the content.</summary>
    public FrameworkElement Content => (FrameworkElement)_frame.Child;

    /// <summary>Gives the content another size.</summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    public void Resize(double width, double height)
    {
        _window.Width = _frame.Width = width;
        _window.Height = _frame.Height = height;
        Settle();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        UIElement content = _frame.Child;

        _frame.Child = null;
        _window.Close();

        // The parts hear that they left the window while what they read is still there.
        Pump();
        _source.Content = content;
    }

    private void Settle()
    {
        for (int pass = 0; pass < 3; pass++)
        {
            _window.UpdateLayout();
            Pump();
        }
    }

    private static void Pump()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.Background);
}
