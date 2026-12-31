using System;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Commands;
using TombLib.Workbench.Surfaces;

namespace TombLib.Workbench.Palette;

/// <summary>
/// The settings of a <see cref="PaletteHost"/>.
/// </summary>
public sealed record PaletteHostOptions
{
    /// <summary>
    /// Gets the translator of the title and the category a command shows in the palette, or <see langword="null"/> for the
    /// English text of the descriptor.
    /// </summary>
    public ICommandTextProvider? Text { get; init; }

    /// <summary>
    /// Gets the path of the JSON file that keeps the recently used items of each mode, or <see langword="null"/> to keep them for
    /// the life of the host (a change of the modes keeps them).
    /// </summary>
    public string? RecentsPath { get; init; }

    /// <summary>
    /// Gets the texts and limits of the quick pick, such as the name of the list of modes, or <see langword="null"/> for the
    /// library defaults. The list of modes is always on.
    /// </summary>
    public QuickPickControllerOptions? Controller { get; init; }

    /// <summary>Gets the texts of the command mode, or <see langword="null"/> for the library defaults.</summary>
    public CommandQuickPickOptions? Commands { get; init; }

    /// <summary>
    /// Gets a value indicating whether the command mode is also the mode of a text that has no prefix, so the text lists the commands instead of the list of modes. An application that has no files
    /// mode sets it. The text keeps working with the <c>&gt;</c> that <see cref="PaletteHost.Open"/> types, and without it. It is one mode with one list of recently used commands (the controller
    /// keeps them by prefix), and the list of modes shows it once.
    /// </summary>
    /// <remarks>The command mode takes the empty prefix, which belongs to the files mode, so a host that sets it does not offer a files provider.</remarks>
    public bool CommandsWithoutPrefix { get; init; }

    /// <summary>
    /// Gets the function that decides, on every listing of the command mode, how a command is shown: it takes the row (its key is the id of the command) and returns the row to show, which a host
    /// dims by returning it with <c>IsEnabled</c> off and a reason, or <see langword="null"/> to leave the command out. It is <see langword="null"/> to list every command as the catalog says.
    /// </summary>
    /// <remarks>
    /// It is for a host whose rules for a command differ from the availability of its descriptor: an application whose menus dim a command that its keys still run, or a command that
    /// makes no sense from the palette. It runs on the thread of the controller.
    /// </remarks>
    public Func<QuickPickItem, QuickPickItem?>? RefineCommandItem { get; init; }

    /// <summary>Gets the callback that receives an exception the palette contained, or <see langword="null"/> to drop it.</summary>
    public Action<Exception>? ReportFault { get; init; }
}
