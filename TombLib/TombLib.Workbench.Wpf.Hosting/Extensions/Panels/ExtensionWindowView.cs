using System.Windows;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Shows the content of an <see cref="ExtensionWindowViewModel"/>.
/// </summary>
public sealed class ExtensionWindowView : DialogView
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionWindowView"/> class.
    /// </summary>
    public ExtensionWindowView()
    {
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is ExtensionWindowViewModel window)
                Show(window);
        };

        // The content of a panel comes back in another window.
        Closed += (_, _) => Content = null;
    }

    private void Show(ExtensionWindowViewModel window)
    {
        WindowResizeMode = window.CanResize ? ResizeMode.CanResize : ResizeMode.NoResize;

        if (window.Size is { } size)
        {
            WindowWidth = size.Width;
            WindowHeight = size.Height;
        }

        Content = window.Content;
    }
}
