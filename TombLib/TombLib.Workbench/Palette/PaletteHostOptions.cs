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

    /// <summary>Gets the callback that receives an exception the palette contained, or <see langword="null"/> to drop it.</summary>
    public Action<Exception>? ReportFault { get; init; }
}
