using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Workbench.Palette;

/// <summary>
/// The table of palette modes (T47d): every prefix of the palette, in one place.
/// </summary>
/// <remarks>
/// <para>
/// CodeKit fixes the prefixes of its own providers (<c>&gt;</c> commands, <c>@</c> and <c>@:</c> document symbols, <c>:</c> line,
/// <c>#</c> workspace symbols, <c>edt </c> open editors) and the library reserves <c>?</c> for the list of modes, so the table
/// takes them as they are. The files mode has no prefix and is the default mode. The Script Catalog (phase 7) takes <c>%</c>,
/// because <c>#</c> and <c>?</c> are not free. The tab size (owner feedback 2) takes <c>tab </c>, as the open editors take <c>edt </c>.
/// </para>
/// <para>
/// A provider is registered under a row of the table (<see cref="PaletteHost.AddMode"/>) and the host hands the controller the
/// prefix of the row, not the prefix the provider reports, so a provider can never claim a prefix of its own.
/// </para>
/// </remarks>
public static class PaletteModes
{
    /// <summary>Gets the files mode, the default mode, which has no prefix.</summary>
    public static PaletteMode Files { get; } = new("files", string.Empty, "Files", "palette.files");

    /// <summary>Gets the command mode, <c>&gt;</c>.</summary>
    public static PaletteMode Commands { get; } = new("commands", ">", "Commands", "palette.commands");

    /// <summary>Gets the mode that lists the symbols of the active document, <c>@</c>.</summary>
    public static PaletteMode DocumentSymbols { get; } = new("documentSymbols", "@", "Symbols in Editor", "palette.documentSymbols");

    /// <summary>Gets the mode that lists the symbols of the active document grouped by kind, <c>@:</c>.</summary>
    public static PaletteMode DocumentSymbolsByKind { get; } = new("documentSymbolsByKind", "@:", "Symbols in Editor by Kind", "palette.documentSymbolsByKind");

    /// <summary>Gets the go to line mode, <c>:</c>.</summary>
    public static PaletteMode Line { get; } = new("line", ":", "Go to Line", "palette.line");

    /// <summary>Gets the mode that searches the symbols of the workspace, <c>#</c>.</summary>
    public static PaletteMode WorkspaceSymbols { get; } = new("workspaceSymbols", "#", "Symbols in Workspace", "palette.workspaceSymbols");

    /// <summary>Gets the open editors mode, <c>edt </c>.</summary>
    public static PaletteMode OpenEditors { get; } = new("openEditors", "edt ", "Open Editors", "palette.openEditors");

    /// <summary>Gets the Script Catalog mode of phase 7, <c>%</c>.</summary>
    public static PaletteMode ScriptCatalog { get; } = new("scriptCatalog", "%", "Script Catalog", "palette.scriptCatalog");

    /// <summary>Gets the mode that picks the width of an indentation level, <c>tab </c>.</summary>
    public static PaletteMode TabSize { get; } = new("tabSize", "tab ", "Tab Size", "palette.tabSize");

    /// <summary>Gets the list of modes, <c>?</c>, which the quick pick library reserves and fills itself.</summary>
    public static PaletteMode Modes { get; } = new("modes", "?", "Modes", "palette.modes") { IsReserved = true };

    /// <summary>Gets every row of the table, in the order the list of modes shows them.</summary>
    public static IReadOnlyList<PaletteMode> All { get; } =
        [Files, Commands, DocumentSymbols, DocumentSymbolsByKind, Line, WorkspaceSymbols, OpenEditors, ScriptCatalog, TabSize, Modes];

    /// <summary>
    /// Finds a row by its id.
    /// </summary>
    /// <param name="id">The id of the mode.</param>
    /// <returns>The row, or <see langword="null"/> when the table has none.</returns>
    public static PaletteMode? Find(string id)
        => All.FirstOrDefault(mode => string.Equals(mode.Id, id, StringComparison.Ordinal));

    /// <summary>
    /// Tells whether a mode is a row of the table.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> when the table holds this very row.</returns>
    public static bool Contains(PaletteMode mode)
        => All.Any(row => row.Equals(mode));
}
