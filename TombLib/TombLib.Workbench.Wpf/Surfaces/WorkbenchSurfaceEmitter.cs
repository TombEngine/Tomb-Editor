using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.Commands.Surface.Wpf;
using TombLib.Workbench.Surfaces;

namespace TombLib.Workbench.Wpf.Surfaces;

/// <summary>
/// Writes the menu bar, the toolbars and the context menus of a <see cref="WorkbenchSurface"/> as controls in the DarkUI style.
/// </summary>
/// <remarks>
/// <para>
/// The controls come from <see cref="CommandSurfaceEmitter"/>, which keeps them current: a menu item enables with its command,
/// shows the shortcut that the key bindings give it now, and a checked item follows its state; the library also reads the state again
/// when a menu opens. The emitter adds what the library does not know: the DarkUI look and the icons.
/// </para>
/// <list type="bullet">
/// <item><description>
/// <see cref="Menu"/>, <see cref="ToolBar"/>, <see cref="ToolBarTray"/> and the items are created as exactly those types, so the
/// implicit DarkUI styles apply. The library's context menu is a private subclass, which an implicit style does not reach, so the
/// style of <see cref="ContextMenu"/> is applied to it by reference and follows the theme.
/// </description></item>
/// <item><description>
/// A toolbar group that has no command is collapsed, so an empty grip is not drawn, and it appears when a command is placed in it.
/// </description></item>
/// </list>
/// </remarks>
public sealed class WorkbenchSurfaceEmitter
{
    private readonly WorkbenchSurface _surface;
    private readonly WorkbenchIconFactory _icons;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchSurfaceEmitter"/> class.
    /// </summary>
    /// <param name="surface">The surface whose entries the controls list.</param>
    /// <param name="icons">Creates the icon of each command.</param>
    public WorkbenchSurfaceEmitter(WorkbenchSurface surface, WorkbenchIconFactory icons)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(icons);

        _surface = surface;
        _icons = icons;
    }

    /// <summary>Writes the menu bar.</summary>
    /// <returns>The menu bar, which fills itself again when the surface is rebuilt.</returns>
    public Menu CreateMenu()
        => CommandSurfaceEmitter.CreateMenu(_surface.Surface, _icons.Create);

    /// <summary>Writes one toolbar.</summary>
    /// <param name="name">The name that the toolbar placements of the commands give the toolbar.</param>
    /// <returns>The toolbar, which collapses while it has no command.</returns>
    public ToolBar CreateToolbar(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        ToolBar toolbar = CommandSurfaceEmitter.CreateToolbar(_surface.Surface, name, _icons.Create);

        toolbar.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ItemsControl.HasItems)) { Source = toolbar, Converter = new BooleanToVisibilityConverter() });

        return toolbar;
    }

    /// <summary>Writes a tray with one toolbar per name, in order, as the editors lay out their toolbars.</summary>
    /// <param name="names">The names of the toolbars.</param>
    /// <returns>The tray.</returns>
    public ToolBarTray CreateToolbarTray(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);

        var tray = new ToolBarTray { Orientation = Orientation.Horizontal };

        foreach (string name in names)
            tray.ToolBars.Add(CreateToolbar(name));

        return tray;
    }

    /// <summary>Writes a context menu that asks for its entries each time it opens.</summary>
    /// <param name="getEntries">Returns the commands, separators and submenus of the menu for the state of the host now.</param>
    /// <returns>The context menu, which a host assigns to the <c>ContextMenu</c> of a control.</returns>
    public ContextMenu CreateContextMenu(Func<IReadOnlyList<ContextMenuEntry>> getEntries)
    {
        ArgumentNullException.ThrowIfNull(getEntries);

        ContextMenu menu = CommandSurfaceEmitter.CreateContextMenu(_surface.Surface, getEntries, _icons.Create);

        // The library writes a private subclass of ContextMenu, and an implicit style applies to the exact type only.
        menu.SetResourceReference(FrameworkElement.StyleProperty, typeof(ContextMenu));

        return menu;
    }
}
