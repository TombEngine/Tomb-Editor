using System;

namespace TombLib.Workbench.Palette;

/// <summary>
/// The texts of the commands that open the palette, which the studio replaces from its own string table (T3).
/// </summary>
/// <remarks>
/// The defaults are English. A title also goes through the <c>ICommandTextProvider</c> of the surfaces, which cannot translate the
/// reason a command is unavailable, so the reason is written here.
/// </remarks>
public sealed record PaletteCommandLabels
{
    /// <summary>Gets the category the commands are listed under.</summary>
    public string Category { get; init; } = "Palette";

    /// <summary>Gets the function that writes the title of the command that opens a mode.</summary>
    public Func<PaletteMode, string> GetTitle { get; init; } = DefaultTitle;

    /// <summary>Gets the function that writes why a mode cannot be opened, which is shown with the dimmed menu item or palette row.</summary>
    public Func<PaletteMode, string> GetUnavailableReason { get; init; } = static mode => $"The {mode.Name} mode is not available.";

    private static string DefaultTitle(PaletteMode mode)
        => mode == PaletteModes.Commands ? "Show All Commands"
        : mode == PaletteModes.Files ? "Go to File..."
        : mode == PaletteModes.Modes ? "Show Palette Modes"
        : $"{mode.Name}...";
}
