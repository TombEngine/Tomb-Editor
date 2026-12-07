using DarkUI.WPF;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.Commands.Surface.Wpf;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TombLib.Workbench.Surfaces;
using TombLib.WPF;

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
/// <see cref="Menu"/>, <see cref="ToolBar"/>, <see cref="ToolBarTray"/>, <see cref="ContextMenu"/> and the items are created as
/// those types, so the implicit DarkUI styles apply and follow the theme.
/// </description></item>
/// <item><description>
/// A toolbar group that has no command is collapsed, so an empty grip is not drawn, and it appears when a command is placed in it.
/// </description></item>
/// <item><description>
/// A button that shows an icon gets the title of its command as its automation name, and the keys as its accelerator, from the library, which keeps both current.
/// </description></item>
/// </list>
/// </remarks>
public sealed class WorkbenchSurfaceEmitter
{
    private readonly WorkbenchSurface _surface;
    private readonly WorkbenchIconFactory _icons;
    private readonly IReadOnlyDictionary<string, string> _toolbarLabels;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchSurfaceEmitter"/> class.
    /// </summary>
    /// <param name="surface">The surface whose entries the controls list.</param>
    /// <param name="icons">Creates the icon of each command.</param>
    /// <param name="toolbarLabels">
    /// The text that a toolbar button shows beside its icon, as the localization key of the text, by the id of the command, for a command that deserves a labelled button; may be
    /// <see langword="null"/>. The text follows a change of language. A menu item of the same command shows the icon only.
    /// </param>
    public WorkbenchSurfaceEmitter(WorkbenchSurface surface, WorkbenchIconFactory icons, IReadOnlyDictionary<string, string>? toolbarLabels = null)
    {
        _surface = surface;
        _icons = icons;
        _toolbarLabels = toolbarLabels ?? new Dictionary<string, string>();
    }

    /// <summary>Writes the menu bar.</summary>
    /// <returns>The menu bar, which fills itself again when the surface is rebuilt.</returns>
    public Menu CreateMenu()
        => CommandSurfaceEmitter.CreateMenu(_surface.Surface, _icons.Create);

    /// <summary>Writes one toolbar.</summary>
    /// <param name="name">The name that the toolbar placements of the commands give the toolbar.</param>
    /// <returns>The toolbar, which collapses while it has no command and has no gripper.</returns>
    public ToolBar CreateToolbar(string name)
    {
        ToolBar toolbar = CommandSurfaceEmitter.CreateToolbar(_surface.Surface, name, _icons.Create, CreateToolbarContent);

        // The commands of a toolbar are fixed by the surface, so the toolbar has no gripper to drag (the DarkUI template collapses the thumb of a locked toolbar).
        ToolBarTray.SetIsLocked(toolbar, true);

        FollowVisibility(toolbar, name);

        return toolbar;
    }

    /// <summary>Writes a tray with one toolbar per name, in order, as the editors lay out their toolbars. A divider stands before every toolbar after the first, as in the WinForms toolbars.</summary>
    /// <param name="names">The names of the toolbars.</param>
    /// <returns>The tray.</returns>
    public ToolBarTray CreateToolbarTray(params string[] names)
    {
        var tray = new ToolBarTray { Orientation = Orientation.Horizontal };

        foreach (string name in names)
        {
            ToolBar toolbar = CreateToolbar(name);

            if (tray.ToolBars.Count > 0)
                AddDivider(toolbar);

            tray.ToolBars.Add(toolbar);
        }

        return tray;
    }

    /// <summary>Writes a context menu that asks for its entries each time it opens.</summary>
    /// <param name="getEntries">Returns the commands, separators and submenus of the menu for the state of the host now.</param>
    /// <returns>The context menu, which a host assigns to the <c>ContextMenu</c> of a control.</returns>
    public ContextMenu CreateContextMenu(Func<IReadOnlyList<ContextMenuEntry>> getEntries)
        => CommandSurfaceEmitter.CreateContextMenu(_surface.Surface, getEntries, _icons.Create);

    // A toolbar shows while it has a button and the surface says that one of its commands shows (a toolbar whose commands no document supports leaves no empty strip). The library hides and
    // shows the band by the same answer; this decides it again after the library did, because the toolbar also hides while it has no button at all (the surface has no toolbar of that name
    // then), which the library does not know.
    private void FollowVisibility(ToolBar toolbar, string name)
    {
        CommandSurface surface = _surface.Surface;
        SurfaceToolbar? watched = null;

        void Apply()
        {
            SurfaceToolbar? bar = surface.Toolbars.FirstOrDefault(candidate => candidate.Name == name);

            if (!ReferenceEquals(bar, watched))
            {
                if (watched is not null)
                    watched.VisibilityChanged -= HandleVisibilityChanged;

                watched = bar;

                if (watched is not null)
                    watched.VisibilityChanged += HandleVisibilityChanged;
            }

            toolbar.Visibility = toolbar.HasItems && bar is { IsVisible: true } ? Visibility.Visible : Visibility.Collapsed;
        }

        void HandleVisibilityChanged(object? sender, EventArgs e)
            => Apply();

        void HandleRebuilt(object? sender, EventArgs e)
            => Apply();

        // The toolbar follows a rebuilt surface only while it is loaded, so a toolbar that is gone is not kept alive by the surface.
        toolbar.Loaded += (_, _) =>
        {
            surface.Rebuilt += HandleRebuilt;
            Apply();
        };

        toolbar.Unloaded += (_, _) =>
        {
            surface.Rebuilt -= HandleRebuilt;

            if (watched is not null)
                watched.VisibilityChanged -= HandleVisibilityChanged;

            watched = null;
        };

        // Before the toolbar is loaded the answer is the one of now; a toolbar that is never shown (a test) still reads it.
        Apply();
    }

    // The divider is the left edge of the toolbar, in the color of the separators inside a toolbar.
    private static void AddDivider(ToolBar toolbar)
    {
        toolbar.SetResourceReference(Control.BorderBrushProperty, "Brush_Border");
        toolbar.BorderThickness = new Thickness(1.0, 0.0, 0.0, 0.0);
        toolbar.Margin = new Thickness(2.0, 0.0, 0.0, 0.0);
        toolbar.Padding = new Thickness(3.0, 1.0, 1.0, 1.0);
    }

    // A command with a label shows its icon and the text side by side, as the build button of the WinForms toolbar does; the others show the icon only.
    private object? CreateToolbarContent(SurfaceCommand command)
    {
        if (!_toolbarLabels.TryGetValue(command.CommandId, out string? labelKey) || command.IconKey is not { } iconKey || _icons.Create(iconKey) is not { } icon)
            return null;

        // The text takes the foreground of its button, so it dims with the button when the command is disabled, and it is bound to the string table, so a language switch changes it.
        var label = new TextBlock { Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };

        TextBlockForeground.SetInherit(label, true);
        label.SetBinding(TextBlock.TextProperty, new Binding($"[{labelKey.TrimStart('~')}]") { Source = Localizer.Instance });
        var content = new StackPanel { Orientation = Orientation.Horizontal };

        content.Children.Add((UIElement)icon);
        content.Children.Add(label);

        return content;
    }
}
