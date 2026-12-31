#nullable enable

using System;
using TombEditor.Composition;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The interactive command table (<see cref="CommandHandler"/>) as a family of commands sees it while the table is built. A family of one <see cref="CommandType"/> declares its entries in the class of
/// its group (<see cref="RoomInteractiveCommands.AddTo"/>), and the static constructor of the table passes it this table.
/// </summary>
/// <remarks>
/// <para>
/// The table sorts its entries by type with a stable sort, so the entries of a family keep the order in which the family adds them, wherever the family is added among the others: the keyboard
/// layout dialog and the default hotkeys list the commands of a type in that order.
/// </para>
/// <para>
/// The class that holds the body of a command is a service of the level session. An entry names it, and the table asks the session that is open for it each time the command runs: the table is built
/// once for the program, without an open level, and must not keep the class of a level that closed.
/// </para>
/// </remarks>
internal class InteractiveCommandTable
{
    private readonly Action<string, string, CommandType, Action<CommandArgs>> _add;

    /// <summary>
    /// Initializes a new instance of the <see cref="InteractiveCommandTable"/> class.
    /// </summary>
    /// <param name="add">Adds an entry to the table: the name, the friendly name, the type and the body.</param>
    public InteractiveCommandTable(Action<string, string, CommandType, Action<CommandArgs>> add)
        => _add = add;

    /// <summary>Gives this table to a family whose commands have their bodies in one class, so that its entries need not name the class.</summary>
    /// <typeparam name="TCommands">The class of the bodies, a service of the level session.</typeparam>
    /// <returns>The table of the family.</returns>
    public InteractiveCommandTable<TCommands> For<TCommands>() where TCommands : class
        => new(_add);

    /// <summary>Adds a command whose body needs no service of the level session, such as one that opens a window.</summary>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add(string name, string friendlyName, CommandType type, Action<CommandArgs> body)
        => _add(name, friendlyName, type, body);

    /// <summary>Adds a command whose body is in a service of the level session.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does, with the class of the level that is open when it runs.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add<TCommands>(string name, string friendlyName, CommandType type, Action<TCommands, CommandArgs> body) where TCommands : class
        => _add(name, friendlyName, type, Body(body));

    /// <summary>Adds a command whose body is in a service of the level session and tells whether it did its work.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does. It returns <see langword="false"/> when the user cancelled, or when a message told why nothing was done.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add<TCommands>(string name, string friendlyName, CommandType type, Func<TCommands, CommandArgs, bool> body) where TCommands : class
        => _add(name, friendlyName, type, Body(body));

    /// <summary>Adds a command whose body is in a service of the level session and says how it ended.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add<TCommands>(string name, string friendlyName, CommandType type, Func<TCommands, CommandArgs, CommandEnd> body) where TCommands : class
        => _add(name, friendlyName, type, Body(body));

    /// <summary>Gives a body the service of the level session that it is in, for a command that another class adds.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="body">What the command does, with the class of the level that is open when it runs.</param>
    /// <returns>The body that the table takes.</returns>
    public static Action<CommandArgs> Body<TCommands>(Action<TCommands, CommandArgs> body) where TCommands : class
        => args => body(Get<TCommands>(args), args);

    /// <summary>Gives a body that tells whether it did its work the service of the level session that it is in, for a command that another class adds.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="body">What the command does. It returns <see langword="false"/> when the user cancelled, or when a message told why nothing was done.</param>
    /// <returns>The body that the table takes.</returns>
    public static Action<CommandArgs> Body<TCommands>(Func<TCommands, CommandArgs, bool> body) where TCommands : class
        => args => args.End = CommandEnd.FromWindow(body(Get<TCommands>(args), args));

    /// <summary>Gives a body that says how it ended the service of the level session that it is in, for a command that another class adds.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <param name="body">What the command does.</param>
    /// <returns>The body that the table takes.</returns>
    public static Action<CommandArgs> Body<TCommands>(Func<TCommands, CommandArgs, CommandEnd> body) where TCommands : class
        => args => args.End = body(Get<TCommands>(args), args);

    /// <summary>Gives a body the service of the level session that it is in, for a command that another class adds and that passes on what it is about.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <typeparam name="T">The type of what the command is about.</typeparam>
    /// <param name="body">What the command does, with the class of the level that is open when it runs.</param>
    /// <returns>The body that the family of the command takes.</returns>
    public static Action<CommandArgs, T> Body<TCommands, T>(Action<TCommands, CommandArgs, T> body) where TCommands : class
        => (args, subject) => body(Get<TCommands>(args), args, subject);

    /// <summary>Gives a body that tells whether it did its work the service of the level session that it is in, for a command that passes on what it is about.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <typeparam name="T1">The type of the first thing that the command is about.</typeparam>
    /// <typeparam name="T2">The type of the second one.</typeparam>
    /// <param name="body">What the command does. It returns <see langword="false"/> when the user cancelled.</param>
    /// <returns>The body that the family of the command takes.</returns>
    public static Func<CommandArgs, T1, T2, bool> Body<TCommands, T1, T2>(Func<TCommands, CommandArgs, T1, T2, bool> body) where TCommands : class
        => (args, first, second) => body(Get<TCommands>(args), args, first, second);

    /// <summary>Gives a body the service of the level session that it is in, for a command that another class adds and that passes on what it is about.</summary>
    /// <typeparam name="TCommands">The class of the body.</typeparam>
    /// <typeparam name="T1">The type of the first thing that the command is about.</typeparam>
    /// <typeparam name="T2">The type of the second one.</typeparam>
    /// <param name="body">What the command does, with the class of the level that is open when it runs.</param>
    /// <returns>The body that the family of the command takes.</returns>
    public static Action<CommandArgs, T1, T2> Body<TCommands, T1, T2>(Action<TCommands, CommandArgs, T1, T2> body) where TCommands : class
        => (args, first, second) => body(Get<TCommands>(args), args, first, second);

    /// <summary>Gives a question to the user the service of the level session that it is in, for a command that another class adds and that goes on with the answer.</summary>
    /// <typeparam name="TCommands">The class that asks.</typeparam>
    /// <typeparam name="T">The type of what the question is about.</typeparam>
    /// <typeparam name="TAnswer">The type of the answer.</typeparam>
    /// <param name="ask">Asks the user, with the class of the level that is open when it runs.</param>
    /// <returns>The question that the family of the command takes.</returns>
    public static Func<CommandArgs, T, TAnswer> Question<TCommands, T, TAnswer>(Func<TCommands, CommandArgs, T, TAnswer> ask) where TCommands : class
        => (args, subject) => ask(Get<TCommands>(args), args, subject);

    private static TCommands Get<TCommands>(CommandArgs args) where TCommands : class
        => CommandServices.Get<TCommands>(args);
}

/// <summary>The interactive command table for a family whose commands have their bodies in one class (<see cref="InteractiveCommandTable.For"/>).</summary>
/// <typeparam name="TCommands">The class of the bodies, a service of the level session.</typeparam>
/// <param name="add">Adds an entry to the table: the name, the friendly name, the type and the body.</param>
internal sealed class InteractiveCommandTable<TCommands>(Action<string, string, CommandType, Action<CommandArgs>> add) : InteractiveCommandTable(add)
    where TCommands : class
{
    /// <summary>Adds a command whose body is in the class of the family.</summary>
    /// <param name="name">The name: the id that the menu, the toolbar, the keys and the command host use.</param>
    /// <param name="friendlyName">The title that the menu and the keyboard layout dialog show.</param>
    /// <param name="type">The family of the command.</param>
    /// <param name="body">What the command does, with the class of the level that is open when it runs.</param>
    /// <exception cref="InvalidOperationException">The table holds a command of that name already.</exception>
    public void Add(string name, string friendlyName, CommandType type, Action<TCommands, CommandArgs> body)
        => Add<TCommands>(name, friendlyName, type, body);

    /// <inheritdoc cref="InteractiveCommandTable.Add{TCommands}(string, string, CommandType, Func{TCommands, CommandArgs, bool})"/>
    public void Add(string name, string friendlyName, CommandType type, Func<TCommands, CommandArgs, bool> body)
        => Add<TCommands>(name, friendlyName, type, body);

    /// <inheritdoc cref="InteractiveCommandTable.Add{TCommands}(string, string, CommandType, Func{TCommands, CommandArgs, CommandEnd})"/>
    public void Add(string name, string friendlyName, CommandType type, Func<TCommands, CommandArgs, CommandEnd> body)
        => Add<TCommands>(name, friendlyName, type, body);
}
