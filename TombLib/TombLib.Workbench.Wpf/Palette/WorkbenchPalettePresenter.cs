using System;
using System.Windows;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombLib.Workbench.Palette;

namespace TombLib.Workbench.Wpf.Palette;

/// <summary>
/// Shows the palette of a <see cref="PaletteHost"/> in a popup near the top of a window and follows the host when it replaces its
/// controller (the set of modes changed).
/// </summary>
/// <remarks>
/// <para>
/// The look is the DarkUI palette: the box is lookless and reads the keys that <c>NickelonyThemeBridge</c> maps onto the DarkUI
/// tokens, so install the bridge before the first palette opens. The presenter belongs to the UI thread, as the host does.
/// </para>
/// <para>
/// Disposing the presenter closes its popup and does not end the session of the controller or dispose the host.
/// </para>
/// </remarks>
public sealed class WorkbenchPalettePresenter : IDisposable
{
    private readonly PaletteHost _host;
    private readonly UIElement _placementTarget;
    private readonly QuickPickPresenterHooks? _hooks;

    private QuickPickPresenter _presenter;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchPalettePresenter"/> class.
    /// </summary>
    /// <param name="host">The palette to show.</param>
    /// <param name="placementTarget">The element the popup hangs from, usually the content of the main window.</param>
    /// <param name="hooks">The icon resolver and fault callback of the popup, or <see langword="null"/> for none.</param>
    public WorkbenchPalettePresenter(PaletteHost host, UIElement placementTarget, QuickPickPresenterHooks? hooks = null)
    {
        _host = host;
        _placementTarget = placementTarget;
        _hooks = hooks;
        _presenter = CreatePresenter(placementTarget, host.Controller, hooks);

        host.ControllerChanged += HandleControllerChanged;
    }

    /// <summary>Gets the box of the popup, for a host that sets its row height or the number of visible rows.</summary>
    public QuickPickBox Box => _presenter.Box;

    /// <summary>Gets a value indicating whether the popup is open.</summary>
    public bool IsOpen => _presenter.IsOpen;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _host.ControllerChanged -= HandleControllerChanged;
        _presenter.Dispose();
    }

    private void HandleControllerChanged(object? sender, EventArgs e)
    {
        _presenter.Dispose();
        _presenter = CreatePresenter(_placementTarget, _host.Controller, _hooks);
    }

    private static QuickPickPresenter CreatePresenter(UIElement placementTarget, QuickPickController controller, QuickPickPresenterHooks? hooks)
    {
        var presenter = new QuickPickPresenter(placementTarget, controller, hooks);

        QuickPickBoxLayout.AlignRowsWithEntry(presenter.Box);

        return presenter;
    }
}
