#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Rendering;

namespace TombEditor.Commands;

/// <summary>
/// The names that an extension gives to the arrows of the sector selection, which say what corners of each sector a command moves (<see cref="InteractiveCommandValues"/>).
/// </summary>
internal static class SectorCornerNames
{
    private static readonly (string Name, ArrowType Arrow)[] s_names =
    [
        ("all", ArrowType.EntireFace),
        ("north", ArrowType.EdgeN),
        ("east", ArrowType.EdgeE),
        ("south", ArrowType.EdgeS),
        ("west", ArrowType.EdgeW),
        ("northWest", ArrowType.CornerNW),
        ("northEast", ArrowType.CornerNE),
        ("southEast", ArrowType.CornerSE),
        ("southWest", ArrowType.CornerSW),
        ("northWestAndSouthEast", ArrowType.DiagonalNWSE),
        ("northEastAndSouthWest", ArrowType.DiagonalNESW)
    ];

    /// <summary>Gets the names of all arrows, the one of the whole face first.</summary>
    public static IReadOnlyList<string> All { get; } = [.. s_names.Select(static entry => entry.Name)];

    /// <summary>Gets the names of the whole face, which is no corner, and of the single corners.</summary>
    public static IReadOnlyList<string> SingleCorners { get; } = ["all", "northWest", "northEast", "southEast", "southWest"];

    /// <summary>Gets the name of an arrow.</summary>
    /// <param name="arrow">The arrow.</param>
    /// <returns>The name.</returns>
    public static string GetName(ArrowType arrow)
        => Array.Find(s_names, entry => entry.Arrow == arrow).Name;

    /// <summary>Finds the arrow with a name.</summary>
    /// <param name="name">The name, or <see langword="null"/>.</param>
    /// <returns>The arrow, or <see langword="null"/> when no name is given.</returns>
    public static ArrowType? FindArrow(string? name)
        => name is null ? null : Array.Find(s_names, entry => entry.Name == name).Arrow;
}
