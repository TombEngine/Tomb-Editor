using DarkUI.WPF;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.Commands.Surface.Wpf;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
/// </list>
/// </remarks>
public sealed class WorkbenchSurfaceEmitter
{
    // The buttons that follow a command already, so a refill of a toolbar that keeps a button does not hook it twice.
    private static readonly ConditionalWeakTable<ButtonBase, SurfaceCommand> s_namedButtons = [];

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

        toolbar.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ItemsControl.HasItems)) { Source = toolbar, Converter = new BooleanToVisibilityConverter() });

        // A button shows an icon, so a screen reader has no text to read: it gets the title of the command as its name and the keys as its accelerator, also after the surface fills the toolbar again.
        NameTheButtons(toolbar, name);
        ((INotifyCollectionChanged)toolbar.Items).CollectionChanged += (_, _) => NameTheButtons(toolbar, name);

        return toolbar;
    }

    private void NameTheButtons(ToolBar toolbar, string name)
    {
        SurfaceToolbar? model = _surface.Surface.Toolbars.FirstOrDefault(candidate => candidate.Name == name);

        if (model is null)
            return;

        foreach (ButtonBase button in toolbar.Items.OfType<ButtonBase>())
        {
            SurfaceCommand? command = model.Entries.OfType<SurfaceCommand>().FirstOrDefault(candidate => ReferenceEquals(candidate.Command, button.Command));

            if (command is null || !s_namedButtons.TryAdd(button, command))
                continue;

            // The command raises Changed after a new title (a language switch) or new keys (a rebinding), so the name and the accelerator follow. The command outlives the buttons that a
            // refill replaces, so the handler holds its button weakly and takes itself off once the button is gone.
            Follow(button, command);

            Name(button, command);
        }
    }

    private static void Follow(ButtonBase button, SurfaceCommand command)
    {
        var weakButton = new WeakReference<ButtonBase>(button);
        EventHandler? handler = null;

        handler = (_, _) =>
        {
            if (weakButton.TryGetTarget(out ButtonBase? target))
                Name(target, command);
            else
                command.Changed -= handler;
        };

        command.Changed += handler;
    }

    private static void Name(ButtonBase button, SurfaceCommand command)
    {
        AutomationProperties.SetName(button, command.Title);
        AutomationProperties.SetAcceleratorKey(button, command.ShortcutText);
        AutomationProperties.SetHelpText(button, command.IsEnabled ? string.Empty : command.UnavailableReason ?? string.Empty);
    }

    /// <summary>Writes a tray with one toolbar per name, in order, as the editors lay out their toolbars.</summary>
    /// <param name="names">The names of the toolbars.</param>
    /// <returns>The tray.</returns>
    public ToolBarTray CreateToolbarTray(params string[] names)
    {
        var tray = new ToolBarTray { Orientation = Orientation.Horizontal };

        foreach (string name in names)
            tray.ToolBars.Add(CreateToolbar(name));

        return tray;
    }

    /// <summary>Writes a context menu that asks for its entries each time it opens.</summary>
    /// <param name="getEntries">Returns the commands, separators and submenus of the menu for the state of the host now.</param>
    /// <returns>The context menu, which a host assigns to the <c>ContextMenu</c> of a control.</returns>
    public ContextMenu CreateContextMenu(Func<IReadOnlyList<ContextMenuEntry>> getEntries)
        => CommandSurfaceEmitter.CreateContextMenu(_surface.Surface, getEntries, _icons.Create);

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
