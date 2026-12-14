#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The kinds of surface that show a legacy command and have a rule of their own for it (<see cref="LegacyCommandStates"/>).
/// </summary>
public enum CommandSurface
{
    /// <summary>The main menu, and the menus that are built like it (the dropdown that draws objects).</summary>
    Menu,

    /// <summary>The buttons of the toolbar.</summary>
    Toolbar
}
