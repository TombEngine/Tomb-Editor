using System.Windows;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// A window that is shown where no screen is, never activated and not in the task bar, for the tests that raise key events on it. No key and no mouse input reaches it.
/// </summary>
internal static class OffscreenWindow
{
    /// <summary>Creates and shows the window.</summary>
    /// <param name="content">The content of the window, set before it is shown, or <see langword="null"/> for none.</param>
    /// <returns>The window, which the caller closes.</returns>
    public static Window Create(UIElement? content = null)
    {
        var window = new Window
        {
            Width = 50,
            Height = 50,
            Left = -10000,
            Top = -10000,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
            Content = content
        };

        window.Show();

        return window;
    }

    /// <summary>Gets the presentation source of a window, which a key event needs.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The source.</returns>
    public static PresentationSource GetSource(Window window)
        => PresentationSource.FromVisual(window) ?? throw new InvalidOperationException("The window has no presentation source.");
}
