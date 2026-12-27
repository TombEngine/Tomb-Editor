#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Fills the menu Extensions of the main window: each command directly in it, or in the submenus that its extension names. The menu is hidden while no extension has a command.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="host">The host that runs the commands and knows their state.</param>
/// <param name="surfaces">Gives the command that a menu item runs.</param>
/// <param name="shortcuts">The texts of the shortcuts.</param>
/// <param name="icons">The icons of the commands.</param>
internal sealed class ExtensionsMenu(ExtensionCommands commands, CommandHost host, EditorSurfaceBindings surfaces, ShortcutTexts shortcuts, ExtensionIcons icons)
{
    /// <summary>
    /// Adds the commands to the menu.
    /// </summary>
    /// <param name="menu">The menu Extensions, which is empty.</param>
    public void Fill(MenuItem menu)
    {
        var items = new List<(MenuItem Item, ExtensionCommandEntry Entry)>();

        foreach (ExtensionCommandEntry entry in commands.All)
        {
            MenuItem item = CreateItem(entry);

            FindSubmenu(menu, entry).Items.Add(item);
            items.Add((item, entry));
        }

        menu.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        menu.SubmenuOpened += (_, _) => items.ForEach(pair => ShowState(pair.Item, pair.Entry));
    }

    private MenuItem CreateItem(ExtensionCommandEntry entry)
    {
        var item = new MenuItem
        {
            Header = EscapeAccessKeys(entry.Command.Title),
            Command = surfaces.GetCommand(entry.Id, CommandSurface.Menu),
            IsCheckable = entry.Command.IsChecked is not null
        };

        if (icons.Find(entry.Id) is { } icon)
            item.Icon = new Image { Source = icon, Width = 16.0, Height = 16.0 };

        item.SetBinding(MenuItem.InputGestureTextProperty, new Binding($"[{entry.Id}]") { Source = shortcuts, Mode = BindingMode.OneWay });
        ToolTipService.SetShowOnDisabled(item, true);

        return item;
    }

    // An extension does not have to say when the state of a command changes, so the state is read each time the menu opens.
    private void ShowState(MenuItem item, ExtensionCommandEntry entry)
    {
        host.RaiseCommandStateChanged(entry.Id);

        if (!host.Catalog.TryGetDescriptor(entry.Id, out CommandDescriptor? descriptor))
            return;

        if (item.IsCheckable)
            item.IsChecked = descriptor.IsChecked() == true;

        // The name says which extension a command is from, because the commands of all extensions share the menu.
        item.ToolTip = string.Join(Environment.NewLine, new[] { entry.Extension.Manifest.Name, entry.Command.Description, descriptor.GetUnavailableReason() }.Where(static line => !string.IsNullOrEmpty(line)));
    }

    // Submenus of the same title are one submenu, also when two extensions name it.
    private static MenuItem FindSubmenu(MenuItem menu, ExtensionCommandEntry entry)
    {
        foreach (string title in entry.Command.MenuPath)
        {
            string header = EscapeAccessKeys(title);
            MenuItem? submenu = menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Command is null && string.Equals(item.Header as string, header, StringComparison.CurrentCultureIgnoreCase));

            if (submenu is null)
                menu.Items.Add(submenu = new MenuItem { Header = header });

            menu = submenu;
        }

        return menu;
    }

    // A menu takes an underscore for the mark of an access key.
    private static string EscapeAccessKeys(string title)
        => title.Replace("_", "__");
}
