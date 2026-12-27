using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// A command of an extension, described as plain data. The program makes the menu entry, the shortcut and the other ways to run it.
/// </summary>
/// <param name="Name">The name of the command inside the extension: letters, digits, <c>-</c> and <c>_</c>. Keep it, because the keys of the user are stored under it.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="RunAsync">Runs the command. The program calls it on the UI thread, and an exception is shown to the user with the title. An <see cref="OperationCanceledException"/> is not shown: the user cancelled the command.</param>
public sealed record ExtensionCommand(string Name, string Title, Func<CommandRun, Task> RunAsync)
{
    /// <summary>Gets one sentence about what the command does.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Gets the titles of the submenus of the menu Extensions that hold the command, from the outside in. Without any, the command is directly in the menu Extensions, which can hold
    /// as many commands of an extension as it adds.
    /// </summary>
    public IReadOnlyList<string> MenuPath { get; init; } = [];

    /// <summary>
    /// Gets the menus of a right click that hold the command too, beside the menu Extensions. There it is after the entries of the program and outside of submenus.
    /// </summary>
    public IReadOnlyList<ContextMenuPlace> ContextMenus { get; init; } = [];

    /// <summary>
    /// Gets the icon of the command as the path of a PNG file inside the folder of the extension, such as <c>Icons/open.png</c>, or <see langword="null"/> for none. A toolbar button without one shows the common icon of extensions.
    /// It is drawn 16 units large, so 32 or 48 pixels look sharp on every screen.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Gets the shortcut that the extension would like, such as <c>Ctrl+Alt+F</c>, or <see langword="null"/> for none. The command gets it only when neither the program nor the user
    /// has given it to another command.
    /// </summary>
    public string? DefaultKey { get; init; }

    /// <summary>
    /// Gets the check that says why the command cannot run now, or answers <see langword="null"/> when it can; <see langword="null"/> for a command that always can. The program asks
    /// often, so it has to be quick.
    /// </summary>
    public Func<string?>? Unavailable { get; init; }

    /// <summary>
    /// Gets the values that the command asks for before it runs, or none. The program shows them in a small window when the user starts the command, and
    /// <see cref="CommandRun.Get{T}(ExtensionOption{T})"/> answers what the user chose. A command that is run with values (<see cref="IProgramCommands.RunAsync"/>) shows no window.
    /// </summary>
    public IReadOnlyList<ExtensionOption> Values { get; init; } = [];

    /// <summary>Gets the state of a command that is a switch, or <see langword="null"/> for a command that is none.</summary>
    public Func<bool>? IsChecked { get; init; }
}
