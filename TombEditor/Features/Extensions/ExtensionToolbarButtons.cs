#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombEditor.Features.Dialogs.ToolBarLayout;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Makes the toolbar buttons of the commands of the extensions. The user puts them into the toolbar; they are stored under the id of the command.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="icons">The icons of the commands.</param>
/// <param name="surfaces">Binds a button to its command.</param>
internal sealed class ExtensionToolbarButtons(ExtensionCommands commands, ExtensionIcons icons, EditorSurfaceBindings surfaces)
{
    /// <summary>Gets the buttons as the window that customizes the toolbar offers them.</summary>
    /// <returns>The rows, in the order of the commands.</returns>
    public IEnumerable<ToolBarLayoutEntry> GetEntries()
        => commands.All.Select(entry => new ToolBarLayoutEntry(entry.Id, title: entry.Command.Title, icon: icons.Find(entry.Id) ?? ExtensionIcons.Default));

    /// <summary>Makes the buttons of the tools for the 3D view, which are toggles.</summary>
    /// <returns>The buttons, in the order of the commands.</returns>
    public IReadOnlyList<ButtonBase> CreateTools()
        => [.. commands.All.Where(static entry => LevelTools.IsTool(entry.Command)).Select(entry => Create(entry.Id)).OfType<ButtonBase>()];

    /// <summary>
    /// Makes the button of a command.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The button, or <see langword="null"/> when no extension that runs has the command.</returns>
    public ButtonBase? Create(string commandId)
    {
        if (commands.Find(commandId) is not { } entry)
            return null;

        ButtonBase button = entry.Command.IsChecked is null ? new Button() : new ToggleButton();
        button.Content = new Image { Source = icons.Find(commandId) ?? ExtensionIcons.Default, Width = 16.0, Height = 16.0 };
        surfaces.BindToolbarButton(button, commandId);

        return button;
    }
}
