#nullable enable

using Nickelony.Toolkit.QuickPick.Wpf;
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TombLib.Extensions.Hosting;
using TombLib.Icons;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Features.CommandPalette;

/// <summary>
/// Shows the command palette over the main window, and gives the keyboard focus back to the 3D view when the palette closes.
/// </summary>
/// <remarks>
/// <para>
/// The window attaches itself once (<see cref="Attach"/>). The popup is made on the first <see cref="Show"/>, so a session that never opens the palette pays for none of it. It hangs from the
/// content of the window and is centered on it, just below the row that the window names, and the palette lists the interactive commands of the command host
/// in the command mode (<see cref="PaletteModes.Commands"/>), with the shortcut that each command has now. The theme of the Nickelony controls (<c>NickelonyThemeBridge</c>) is registered when the
/// application starts, as in TombIDE.
/// </para>
/// <para>
/// <b>Focus.</b> The popup gives the keyboard focus back to the element that held it, which covers the panels of the window. The 3D view is a native window (<see cref="RenderingPanel"/>): the popup
/// returns the WPF focus to it, and it takes the focus of the native window with <see cref="RenderingPanel.Focus"/>, which the keys of the 3D view need, so it is asked to do that once the
/// popup is gone. A command that the palette ran may have put the focus where it works (the search box of a panel), and it keeps it.
/// </para>
/// </remarks>
public sealed class CommandPaletteLauncher : IDisposable
{
    private static readonly DrawingImage s_noIcon = CreateEmptyIcon();

    private readonly PaletteHost _host;
    private readonly ExtensionIcons? _extensionIcons;

    private Window? _window;
    private Func<double>? _getTopOffset;
    private WorkbenchPalettePresenter? _presenter;
    private IInputElement? _focusBeforeOpen;
    private bool _wasOpen;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandPaletteLauncher"/> class.
    /// </summary>
    /// <param name="host">The palette.</param>
    /// <param name="extensionIcons">The icons of the commands of the extensions, or <see langword="null"/> for none.</param>
    public CommandPaletteLauncher(PaletteHost host, ExtensionIcons? extensionIcons = null)
    {
        _host = host;
        _extensionIcons = extensionIcons;
    }

    /// <summary>Gets the box of the popup, or <see langword="null"/> before the first <see cref="Show"/>.</summary>
    internal QuickPickBox? Box => _presenter?.Box;

    /// <summary>
    /// Attaches the launcher to the window that it shows the palette over. The window does it once, when it is loaded; a second call moves the palette to the new window.
    /// </summary>
    /// <param name="window">The window. The popup hangs from its content.</param>
    /// <param name="getTopOffset">Returns the distance between the top of the content and the popup, which the launcher reads on every open (the height of the menu row).</param>
    public void Attach(Window window, Func<double> getTopOffset)
    {
        Detach();

        _window = window;
        _getTopOffset = getTopOffset;
    }

    /// <summary>
    /// Opens the palette over the attached window, which comes forward first: the key also works in a floating dock window, and a popup over an inactive window would close at once.
    /// Nothing happens before the window is attached.
    /// </summary>
    public void Show()
    {
        if (_window is not { Content: UIElement content } window || _getTopOffset is null)
            return;

        if (!window.IsActive)
            _ = window.Activate();

        WorkbenchPalettePresenter presenter = _presenter ?? Start(content);

        presenter.Box.TopOffset = _getTopOffset();

        if (!_host.IsOpen)
            _focusBeforeOpen = Keyboard.FocusedElement;

        _ = _host.Open(PaletteModes.Commands);
    }

    /// <summary>
    /// Lets go of the window and closes the popup. The window does it when it closes, on the UI thread, so the end of the container that disposes the launcher touches no control.
    /// </summary>
    public void Detach()
    {
        _window = null;
        _getTopOffset = null;

        if (_presenter is null)
            return;

        _host.Controller.Changed -= HandleChanged;
        _presenter.Dispose();
        _presenter = null;
    }

    /// <inheritdoc />
    public void Dispose()
        => Detach();

    private WorkbenchPalettePresenter Start(UIElement placementTarget)
    {
        var presenter = new WorkbenchPalettePresenter(_host, placementTarget, new QuickPickPresenterHooks { ResolveIcon = ResolveIcon });

        _presenter = presenter;
        _host.Controller.Changed += HandleChanged;

        return presenter;
    }

    // The palette asks for the icon of a row when it first shows the row. The images are shared with the menu and the toolbar and follow the theme.
    private ImageSource ResolveIcon(string key)
    {
        if (key == CommandPaletteRows.NoIconKey)
            return s_noIcon;

        return ExtensionCommands.IsExtensionCommand(key) ? _extensionIcons?.Find(key) ?? s_noIcon : IconSources.LoadLive(key);
    }

    private static DrawingImage CreateEmptyIcon()
    {
        var image = new DrawingImage(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0.0, 0.0, 16.0, 16.0))));

        image.Freeze();

        return image;
    }

    private void HandleChanged(object? sender, EventArgs e)
    {
        if (_host.IsOpen)
        {
            _wasOpen = true;

            return;
        }

        if (!_wasOpen)
            return;

        _wasOpen = false;

        IInputElement? previous = _focusBeforeOpen;

        _focusBeforeOpen = null;

        if (previous is RenderingPanel panel)
            _ = panel.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ReturnFocus(panel));
    }

    private static void ReturnFocus(RenderingPanel panel)
    {
        if (!panel.IsLoaded || !panel.IsOwnerActive)
            return;

        if (Keyboard.FocusedElement is null || ReferenceEquals(Keyboard.FocusedElement, panel))
            _ = panel.Focus();
    }
}
