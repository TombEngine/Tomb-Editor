using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Brings the items of the extensions to the status bar of the main window, and with them the menu of the right click in which the user hides them and shows them again.
/// </summary>
public sealed class ExtensionStatusBar
{
    private readonly ExtensionHost _extensions;
    private readonly ExtensionStatusItems _items;
    private readonly ExtensionCommands _commands;
    private readonly ExtensionIcons _icons;
    private readonly CommandHost _host;
    private readonly ILocalizationService _text;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionStatusBar"/> class.
    /// </summary>
    /// <param name="extensions">The extensions of the program.</param>
    /// <param name="items">What the extensions show.</param>
    /// <param name="commands">The commands of the extensions.</param>
    /// <param name="icons">Loads the symbols.</param>
    /// <param name="host">Knows the state of the commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the one of the suite.</param>
    public ExtensionStatusBar(
        ExtensionHost extensions, ExtensionStatusItems items, ExtensionCommands commands, ExtensionIcons icons, CommandHost host, ILocalizationService? text = null)
    {
        _extensions = extensions;
        _items = items;
        _commands = commands;
        _icons = icons;
        _host = host;
        _text = text ?? new LocalizationService();
    }

    /// <summary>
    /// Shows the items in a bar from now on, for as long as the program runs. Without an extension that runs, the bar stays as it is.
    /// </summary>
    /// <param name="bar">The bar.</param>
    /// <param name="view">Where the items stand in it.</param>
    /// <param name="getCommand">Gets the command that a click on an item runs, by its id.</param>
    public void Attach(StatusBar bar, ExtensionStatusItemsView view, Func<string, ICommand> getCommand)
    {
        if (_extensions.Running.Count == 0)
            return;

        var shown = new Dictionary<string, ExtensionStatusItemViewModel>(StringComparer.OrdinalIgnoreCase);

        view.Translate(_text);
        AttachMenu(bar);
        _items.Changed += Show;
        Show();

        void Show()
        {
            var views = new List<ExtensionStatusItemViewModel>();

            foreach (ExtensionStatusItem item in _items.All.Where(item => !_items.IsHidden(item.Id)))
            {
                if (!shown.TryGetValue(item.Id, out ExtensionStatusItemViewModel? viewModel))
                    shown.Add(item.Id, viewModel = new ExtensionStatusItemViewModel(_commands, _icons, _host, getCommand, _text));

                viewModel.Show(item);
                views.Add(viewModel);
            }

            view.Show(views);
        }
    }

    // The menu is made again each time, because the items come and go. A bar without any has none.
    private void AttachMenu(StatusBar bar)
    {
        var menu = new ContextMenu();

        bar.ContextMenu = menu;
        bar.ContextMenuOpening += (_, e) =>
        {
            menu.Items.Clear();

            foreach (ExtensionStatusItem item in _items.All)
                menu.Items.Add(CreateChoice(item));

            e.Handled = menu.Items.Count == 0;
        };
    }

    private MenuItem CreateChoice(ExtensionStatusItem item)
    {
        var choice = new MenuItem
        {
            Header = ExtensionsMenu.EscapeAccessKeys(_text.Format("~TombLib.Extensions.StatusItemShown", item.Extension.Manifest.Name)),
            ToolTip = item.Item.Text,
            IsCheckable = true,
            IsChecked = !_items.IsHidden(item.Id)
        };

        choice.Click += (_, _) => _ = _items.SetHiddenAsync(item.Id, !choice.IsChecked);

        return choice;
    }
}
