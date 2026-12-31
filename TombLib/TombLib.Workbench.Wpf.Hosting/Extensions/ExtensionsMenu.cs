using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Fills the menu Extensions of the main window: each command directly in it, or in the submenus that its extension names. The menu is hidden while no extension has a command. The commands
/// that name a menu of a right click are there too.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="host">The host that runs the commands and knows their state.</param>
/// <param name="shortcuts">The texts of the shortcuts.</param>
/// <param name="icons">The icons of the commands.</param>
/// <param name="text">The texts of the program.</param>
public sealed class ExtensionsMenu(ExtensionCommands commands, CommandHost host, ShortcutTexts shortcuts, ExtensionIcons icons, ILocalizationService text)
{
    // More panels than this get a submenu, so the menu of the program stays short.
    private const int MaximumPanels = 5;

    /// <summary>
    /// Adds the commands to the menu.
    /// </summary>
    /// <param name="menu">The menu Extensions, which is empty.</param>
    /// <param name="getCommand">Gets the command that a menu item runs, by its id.</param>
    public void Fill(MenuItem menu, Func<string, ICommand> getCommand)
    {
        var items = new List<(MenuItem Item, ExtensionCommandEntry Entry)>();

        foreach (ExtensionCommandEntry entry in commands.All.Where(static entry => !entry.IsPanel))
        {
            MenuItem item = CreateItem(entry, getCommand(entry.Id));

            FindSubmenu(menu, entry).Items.Add(item);
            items.Add((item, entry));
        }

        menu.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        menu.SubmenuOpened += (_, _) => items.ForEach(pair => ShowState(pair.Item, pair.Entry));
    }

    /// <summary>
    /// Adds the commands that show and hide the panels of the extensions to a menu, after what it has.
    /// </summary>
    /// <param name="menu">The menu. One that is still empty and hidden is shown when there is a panel.</param>
    /// <param name="getCommand">Gets the command that a menu item runs, by its id.</param>
    public void AddPanels(MenuItem menu, Func<string, ICommand> getCommand)
    {
        (MenuItem Item, ExtensionCommandEntry Entry)[] items = [.. commands.All.Where(static entry => entry.IsPanel).Select(entry => (CreateItem(entry, getCommand(entry.Id)), entry))];

        if (items.Length == 0)
            return;

        MenuItem place = menu;

        if (menu.Items.Count > 0)
            _ = menu.Items.Add(new Separator());

        if (items.Length > MaximumPanels)
            _ = menu.Items.Add(place = new MenuItem { Header = text["~TombLib.Extensions.Panels"] });

        foreach ((MenuItem item, _) in items)
            _ = place.Items.Add(item);

        menu.Visibility = Visibility.Visible;
        menu.SubmenuOpened += (_, _) => Array.ForEach(items, pair => ShowState(pair.Item, pair.Entry));
    }

    /// <summary>
    /// Adds the commands that name a menu of a right click to it, after what it has.
    /// </summary>
    /// <param name="menu">The menu, or <see langword="null"/> for a place where the program has none of its own.</param>
    /// <param name="place">The place that the commands name.</param>
    /// <param name="getCommand">Gets the command that a menu item runs, by its id.</param>
    /// <param name="read">Calls what reads the state of the commands, when it depends on what was clicked, or <see langword="null"/>.</param>
    /// <returns>The menu, or <see langword="null"/> when there is still none, because no command names the place.</returns>
    public ContextMenu? AddTo(ContextMenu? menu, ContextMenuPlace place, Func<string, ICommand> getCommand, Action<Action>? read = null)
    {
        (MenuItem Item, ExtensionCommandEntry Entry)[] items = CreateItems(place, getCommand);

        if (items.Length == 0)
            return menu;

        menu ??= new ContextMenu();
        Append(menu, items);

        menu.Opened += (_, _) =>
        {
            if (read is null)
                ShowStates();
            else
                read(ShowStates);
        };

        return menu;

        void ShowStates()
            => Array.ForEach(items, pair => ShowState(pair.Item, pair.Entry));
    }

    /// <summary>
    /// Adds the commands that name a menu of a right click to it while it opens. It is for a menu that the program writes again each time.
    /// </summary>
    /// <param name="menu">The menu with the entries of the program.</param>
    /// <param name="place">The place that the commands name.</param>
    /// <param name="getCommand">Gets the command that a menu item runs, by its id.</param>
    public void AddToOpening(ContextMenu menu, ContextMenuPlace place, Func<string, ICommand> getCommand)
    {
        (MenuItem Item, ExtensionCommandEntry Entry)[] items = CreateItems(place, getCommand);

        if (items.Length == 0)
            return;

        Append(menu, items);
        Array.ForEach(items, pair => ShowState(pair.Item, pair.Entry));
    }

    private (MenuItem Item, ExtensionCommandEntry Entry)[] CreateItems(ContextMenuPlace place, Func<string, ICommand> getCommand)
        => [.. commands.All.Where(entry => entry.Command.ContextMenus.Contains(place)).Select(entry => (CreateItem(entry, getCommand(entry.Id)), entry))];

    private static void Append(ContextMenu menu, (MenuItem Item, ExtensionCommandEntry Entry)[] items)
    {
        if (menu.Items.Count > 0)
            menu.Items.Add(new Separator());

        foreach ((MenuItem item, _) in items)
            menu.Items.Add(item);
    }

    private MenuItem CreateItem(ExtensionCommandEntry entry, ICommand command)
    {
        var item = new MenuItem
        {
            Header = EscapeAccessKeys(entry.Command.Title),
            Command = command,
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
        item.ToolTip = string.Join(Environment.NewLine, new[] { entry.Extension.Manifest.Name, entry.Command.Description, host.Runner.GetUnavailableReason(entry.Id) }.Where(static line => !string.IsNullOrEmpty(line)));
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
    internal static string EscapeAccessKeys(string title)
        => title.Replace("_", "__");
}
