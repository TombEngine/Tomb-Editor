using System;
using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombLib.Workbench.Commands;

/// <summary>
/// The settings of a <see cref="CommandHost"/>.
/// </summary>
public sealed record CommandHostOptions
{
    /// <summary>
    /// Gets the dispatcher of the UI thread, or <see langword="null"/> to run a command on the thread that starts it.
    /// </summary>
    /// <remarks>
    /// With a dispatcher, every handler starts on the UI thread whichever thread calls, so an agent bridge on a pool thread can
    /// run commands. The tracker of operations raises its changes there too.
    /// </remarks>
    public IUiDispatcher? Dispatcher { get; init; }

    /// <summary>
    /// Gets the callback that receives an exception the catalog, the runner or the tracker contained, such as a subscriber that
    /// threw, or <see langword="null"/> to drop them.
    /// </summary>
    public Action<Exception>? ReportFault { get; init; }

    /// <summary>
    /// Gets the table of the access keys of the catalog, or <see langword="null"/> for none: it answers the character of the title that a menu marks as the access key of a command
    /// by the id of the command, or <see langword="null"/> when the command has none. A command that declares its own access key keeps it.
    /// </summary>
    /// <remarks>The keys of a menu are one table that can be checked for clashes, instead of a letter in each of the many places that declare a command.</remarks>
    public Func<string, char?>? GetAccessKey { get; init; }

    /// <summary>
    /// Gets the table of the icons of the catalog, or <see langword="null"/> for none: it answers the icon key of a command (<c>Category/Name</c> of <c>TombLib.Icons</c>) by the id of the command, or
    /// <see langword="null"/> when the command has no icon. A command that declares its own icon keeps it.
    /// </summary>
    /// <remarks>The icons of the menus, the context menus and the toolbars are one table that can be checked for gaps and for two names of one verb, instead of a key in each of the many places that declare a command.</remarks>
    public Func<string, string?>? GetIcon { get; init; }

    /// <summary>
    /// Gets the table of the menus, or <see langword="null"/> for none: with it the host gives each command the menu and the group of its row when the command is registered, and places it among the others
    /// by the order of the rows. A command that no row names has no menu, and one that declares a menu of its own is refused.
    /// </summary>
    public CommandMenuLayout? MenuLayout { get; init; }

    /// <summary>
    /// Gets the table of the actions whose effect no undo step takes back, or <see langword="null"/> for none: it answers <see langword="true"/> for the id of such a command (one that saves a file, replaces
    /// the document or plays the history). A batch is kept whole or taken back whole, so none can hold such a command (<see cref="CommandHost.CanRunInBatch"/>).
    /// </summary>
    /// <remarks>The table is about batches alone: a run of its own opens its undo groups as every command does, because it can fill in a part of the document that has an undo step.</remarks>
    public Func<string, bool>? CannotBeUndone { get; init; }
}
