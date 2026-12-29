#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombLib.Extensions;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Features.ContextMenus;

/// <summary>
/// Adds the commands of the extensions to the menus of the right button. The commands know what they are for from the selection, so what was clicked becomes the selection when one is chosen.
/// </summary>
/// <param name="menu">Makes the items.</param>
/// <param name="surfaces">Gives the commands.</param>
/// <param name="selection">The selection as the extensions see it.</param>
internal sealed class ExtensionMenuItems(ExtensionsMenu menu, EditorSurfaceBindings surfaces, LevelSelection selection)
{
    /// <summary>Adds the commands for a place to a menu that is about to open.</summary>
    /// <param name="items">The menu, or <see langword="null"/> where the editor has none.</param>
    /// <param name="place">The place.</param>
    /// <param name="clicked">What was clicked when it is not selected, or <see langword="null"/>.</param>
    /// <returns>The menu, or <see langword="null"/> when there is still none.</returns>
    public ContextMenu? AddTo(ContextMenu? items, ContextMenuPlace place, ClickedPart? clicked = null)
        => clicked is null
            ? menu.AddTo(items, place, GetCommand)
            : menu.AddTo(items, place, id => new CommandForPart(GetCommand(id), selection, clicked), read => selection.ReadAs(clicked, read));

    /// <summary>Opens a menu that has nothing but commands of extensions.</summary>
    /// <param name="place">The place.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu, or <see langword="null"/> when no command names the place.</returns>
    public ContextMenu? Show(ContextMenuPlace place, UIElement target)
    {
        ContextMenu? items = AddTo(null, place);

        if (items is not null)
            WpfContextMenuHelper.Open(items, target);

        return items;
    }

    private ICommand GetCommand(string id)
        => surfaces.GetCommand(id, CommandSurface.Menu);

    private sealed class CommandForPart(ICommand command, LevelSelection selection, ClickedPart clicked) : ICommand
    {
        // The menu is made for one click and reads the state when it opens. A handler that was passed on would stay with the command, which lives as long as the program.
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
        {
            bool canExecute = false;

            if (clicked.Exists)
                selection.ReadAs(clicked, () => canExecute = command.CanExecute(parameter));

            return canExecute;
        }

        public void Execute(object? parameter)
        {
            if (selection.Select(clicked))
                command.Execute(parameter);
        }
    }
}
