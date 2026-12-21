#nullable enable

using System;

namespace TombEditor.Commands;

/// <summary>
/// The interactive command table (<see cref="CommandHandler"/>) as a family of commands sees it while the table is built. A family of one <see cref="CommandType"/> declares its entries in the class of
/// its group (<see cref="RoomInteractiveCommands.AddTo"/>), and the static constructor of the table passes it this table.
/// </summary>
/// <remarks>
/// The table sorts its entries by type with a stable sort, so the entries of a family keep the order in which the family adds them, wherever the family is added among the others: the keyboard
/// layout dialog and the default hotkeys list the commands of a type in that order.
/// </remarks>
internal sealed class InteractiveCommandTable
{
    private readonly Action<string, string, CommandType, Action<CommandArgs>> _add;

    /// <summary>
    /// Initializes a new instance of the <see cref="InteractiveCommandTable"/> class.
    /// </summary>
    /// <param name="add">Adds an entry to the table: the name, the friendly name, the type and the body.</param>
    public InteractiveCommandTable(Action<string, string, CommandType, Action<CommandArgs>> add)
        => _add = add;

    /// <summary>Adds a command to the table.</summary>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add(string name, string friendlyName, CommandType type, Action<CommandArgs> body)
        => _add(name, friendlyName, type, body);
}
