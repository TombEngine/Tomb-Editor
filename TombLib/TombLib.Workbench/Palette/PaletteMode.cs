namespace TombLib.Workbench.Palette;

/// <summary>
/// One row of the table of palette modes: the id a module registers under, the text the user types to pick the mode, and the
/// command that opens it.
/// </summary>
/// <param name="Id">The stable id of the mode.</param>
/// <param name="Prefix">The text that picks the mode, such as <c>&gt;</c>, or an empty string for the default mode.</param>
/// <param name="Name">The English name of the mode, which the commands that open it show.</param>
/// <param name="CommandId">The id of the command that opens the palette in this mode.</param>
/// <remarks>
/// Modes are not invented by a feature: the table in <see cref="PaletteModes"/> is the one place that names the prefixes (T47d),
/// so two features cannot both take the same prefix.
/// </remarks>
public sealed record PaletteMode(string Id, string Prefix, string Name, string CommandId)
{
    /// <summary>
    /// Gets a value indicating whether the quick pick library owns the mode, so no provider can be registered under it. The
    /// list of modes (<c>?</c>) is the one reserved mode.
    /// </summary>
    public bool IsReserved { get; init; }
}
