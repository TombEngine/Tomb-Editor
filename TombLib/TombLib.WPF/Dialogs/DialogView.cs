using Nickelony.Toolkit.Modal;
using System;
using System.Windows;
using System.Windows.Controls;

namespace TombLib.WPF.Dialogs;

/// <summary>
/// The base of the view of an editor dialog: the content that the window of the dialog service shows, which knows when that window closes and where
/// the keyboard focus starts.
/// </summary>
/// <remarks>
/// A dialog view is content and never a window, because the dialog service supplies the window. A view that has to react to the end of its dialog,
/// such as one that releases a rendering panel, handles <see cref="Closed"/>.
/// </remarks>
public class DialogView : UserControl, IModalContent
{
    private Window? _host;

    /// <summary>Creates a view that follows the window that shows it once it is loaded.</summary>
    public DialogView()
        => Loaded += HandleLoaded;

    /// <summary>Occurs when the window that shows the view has closed.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets the window that shows the view, or <see langword="null"/> before it is shown.</summary>
    protected Window? HostWindow
        => Window.GetWindow(this);

    /// <inheritdoc/>
    /// <remarks>The element that <see cref="System.Windows.Input.FocusManager.FocusedElement"/> names on the view takes the focus, as it did in the window.</remarks>
    bool IModalContent.TryFocusInitial()
        => System.Windows.Input.FocusManager.GetFocusedElement(this) is { } element && element.Focus();

    /// <inheritdoc/>
    void IModalContent.OnAccepting() { }

    private void HandleLoaded(object sender, RoutedEventArgs e)
    {
        if (_host is not null || HostWindow is not { } host)
            return;

        _host = host;
        host.Closed += HandleHostClosed;
    }

    private void HandleHostClosed(object? sender, EventArgs e)
    {
        if (_host is { } host)
            host.Closed -= HandleHostClosed;

        _host = null;

        Closed?.Invoke(this, e);
    }
}
