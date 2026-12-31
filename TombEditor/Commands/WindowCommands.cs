#nullable enable

using AvalonDock;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Features.CommandPalette;
using TombEditor.Features.Extensions;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Palette;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>The commands of the main window: the state of the items in its menus and its toolbar, its keys, and the command palette with its box in the menu row.</summary>
/// <param name="states">The rules of the menus and the toolbar.</param>
/// <param name="relay">Tells the menus and the toolbar when a rule can have another answer.</param>
/// <param name="keys">Brings the keys to life.</param>
/// <param name="palette">Opens the command palette.</param>
/// <param name="extensions">Fills the menu of the extensions.</param>
/// <param name="statusItems">Brings the items of the extensions to the status bar.</param>
/// <param name="surfaces">Gives the command that an item of that menu or of the status bar runs.</param>
/// <param name="extensionStates">Has the toolbar follow the state of the commands of the extensions.</param>
/// <param name="shortcuts">The texts of the shortcuts.</param>
/// <param name="commands">The commands of the host. The menu and the buttons run commands through it.</param>
/// <param name="text">The texts of the program.</param>
internal sealed class WindowCommands(
    InteractiveCommandStates states,
    CommandStateRelay relay,
    TombEditorKeys keys,
    CommandPaletteLauncher palette,
    ExtensionsMenu extensions,
    ExtensionStatusBar statusItems,
    EditorSurfaceBindings surfaces,
    ExtensionStateNotices extensionStates,
    ShortcutTexts shortcuts,
    HostCommands commands,
    ILocalizationService text)
{
    private CommandPaletteBar? _paletteBar;

    /// <summary>Starts to follow the changes that the items of the menus and the toolbar show. The window calls it before it makes its panels, so the items hear of a change first.</summary>
    /// <returns>The box that opens the command palette, which the window puts in its menu row.</returns>
    public CommandCenterBox Start()
    {
        _paletteBar = new CommandPaletteBar(shortcuts, commands[CommandPaletteCommand.Name], text);
        relay.Attach();
        extensionStates.Attach();

        return _paletteBar.Box;
    }

    /// <summary>Has the menus and the toolbar read the state of every command, once the window has its panels.</summary>
    /// <param name="isPanelShown">Answers whether the panel of a command of the Window menu is shown, or <see langword="null"/> for a command that is no panel.</param>
    public void ShowState(Func<string, bool?> isPanelShown)
    {
        states.PanelShown = isPanelShown;
        relay.NotifyAll();
    }

    /// <summary>Has the items of the Window menu read the panels again.</summary>
    public void NotifyPanelsChanged()
        => relay.NotifyPanelsChanged();

    /// <summary>Has the paste items read the clipboard again.</summary>
    public void NotifyClipboardChanged()
        => relay.NotifyClipboardChanged();

    /// <summary>Loads the keys and routes the key presses of the window to the commands (<see cref="TombEditorKeys.StartAsync"/>).</summary>
    /// <param name="window">The main window.</param>
    /// <param name="scopes">The roots of the floating toolboxes.</param>
    /// <param name="managers">The docking managers whose floating windows are part of the window.</param>
    /// <returns>A task that ends when the keys work. It never faults.</returns>
    public Task StartKeysAsync(Window window, IEnumerable<FrameworkElement> scopes, params DockingManager[] managers)
        => keys.StartAsync(window, scopes, managers);

    /// <summary>Gives the command palette the window over which it opens.</summary>
    /// <param name="window">The main window.</param>
    /// <param name="getTop">Gets the distance of the palette from the top of the window.</param>
    public void AttachPalette(Window window, Func<double> getTop)
        => palette.Attach(window, getTop);

    /// <summary>Adds the commands of the extensions to their menu.</summary>
    /// <param name="menu">The menu, which is empty.</param>
    public void FillExtensionsMenu(MenuItem menu)
        => extensions.Fill(menu, id => surfaces.GetCommand(id, CommandSurface.Menu));

    /// <summary>Adds the panels of the extensions to the menu of the panels.</summary>
    /// <param name="menu">The Window menu.</param>
    public void AddExtensionPanels(MenuItem menu)
        => extensions.AddPanels(menu, id => surfaces.GetCommand(id, CommandSurface.Menu));

    /// <summary>Shows the items of the extensions in the status bar.</summary>
    /// <param name="bar">The status bar.</param>
    /// <param name="view">Where the items stand in it.</param>
    public void ShowExtensionStatusItems(StatusBar bar, ExtensionStatusItemsView view)
        => statusItems.Attach(bar, view, id => surfaces.GetCommand(id, CommandSurface.Menu));

    /// <summary>Opens the command palette.</summary>
    public void ShowPalette()
        => palette.Show();

    /// <summary>Ends what <see cref="Start"/>, <see cref="ShowState"/> and <see cref="AttachPalette"/> began, when the window closes.</summary>
    public void Stop()
    {
        extensionStates.Detach();
        relay.Detach();
        states.PanelShown = null;
        palette.Detach();
        _paletteBar?.Dispose();
    }
}
