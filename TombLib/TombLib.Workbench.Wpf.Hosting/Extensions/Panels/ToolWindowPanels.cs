using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Shows each panel of an extension in a window beside the main window, in a program whose main window has no dock. The user closes the window to hide the panel. The panels that are open when the program ends are open again at
/// the next start.
/// </summary>
/// <param name="panels">The panels.</param>
/// <param name="getDialogs">Gets what shows the windows.</param>
/// <param name="places">Keeps the places of the windows.</param>
/// <param name="settings">Keeps which panels are open.</param>
public sealed class ToolWindowPanels(ExtensionPanels panels, Func<DialogHost> getDialogs, ExtensionWindowPlaces places, IExtensionWindowSettings settings) : IPanelSurface
{
    private readonly Dictionary<ExtensionPanelEntry, ExtensionWindowViewModel> _open = [];

    private Window? _mainWindow;

    /// <summary>
    /// Opens the panels beside the main window from now on, and the ones that were open the last time once it is shown.
    /// </summary>
    /// <param name="mainWindow">The main window, before it is shown.</param>
    public void Attach(Window mainWindow)
    {
        _mainWindow = mainWindow;
        mainWindow.ContentRendered += (_, _) => ShowLast(mainWindow);
        panels.Attach(this);
    }

    /// <inheritdoc />
    public void Show(ExtensionPanelEntry panel)
    {
        // The user can have closed the window a moment ago.
        _open.GetValueOrDefault(panel)?.EndIfClosed();

        if (_open.TryGetValue(panel, out ExtensionWindowViewModel? open))
        {
            _ = getDialogs().ActivateTool(open);
            return;
        }

        ExtensionWindowViewModel? window = null;

        window = new ExtensionWindowViewModel(panel.Panel.Title, panel.Content, _ => HandleClosed(panel, isKept: window?.IsClosedWithOwner == true)) { Size = panel.Panel.Size };
        _open.Add(panel, window);

        try
        {
            getDialogs().ShowTool(window, _mainWindow, placement: new DialogPlacement(places, panel.Id));
        }
        catch
        {
            window.OnClosed();
            throw;
        }

        panel.IsShown = true;
        PanelMemory.Write(settings, panel, isShown: true);
    }

    /// <inheritdoc />
    public void Hide(ExtensionPanelEntry panel)
    {
        if (!_open.TryGetValue(panel, out ExtensionWindowViewModel? open))
            return;

        open.Close(isAccepted: false);
        open.EndIfClosed();
    }

    private void HandleClosed(ExtensionPanelEntry panel, bool isKept)
    {
        _ = _open.Remove(panel);
        panel.IsShown = false;

        if (!isKept)
            PanelMemory.Write(settings, panel, isShown: false);
    }

    // The main window keeps the keyboard focus, as at every other start.
    private void ShowLast(Window mainWindow)
    {
        ExtensionPanelEntry[] last = [.. panels.All.Where(panel => PanelMemory.Read(settings, panel) ?? panel.Panel.IsShownAtFirst)];

        foreach (ExtensionPanelEntry panel in last)
            Show(panel);

        if (last.Length > 0)
            _ = mainWindow.Activate();
    }
}
