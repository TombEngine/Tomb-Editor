#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>One grid of a text view: its rows of characters and the meaning of each symbol that the rows hold.</summary>
/// <param name="Name">The name of the grid, for example <c>plan</c> or <c>floor</c>.</param>
/// <param name="Rows">The rows of the grid: the first names the columns, and each other row starts with its label.</param>
/// <param name="Legend">The symbols that the rows hold, each with its meaning, in a fixed order.</param>
public sealed record TextLayer(
    [property: Description("The name of the grid: plan, floor, ceiling, objects or flags for a map, section for a section.")] string Name,
    [property: Description("The rows of the grid as text, top first. The first row names the columns (x or z in sectors) after the label of the label column; each other row starts with its label and holds one cell per column, aligned under the column names.")] IReadOnlyList<string> Rows,
    [property: Description("Every symbol that the rows hold, with its meaning; a symbol that is not used is left out.")] IReadOnlyList<LegendEntry> Legend);

/// <summary>A symbol of a text view and its meaning.</summary>
/// <param name="Symbol">The symbol: one character, or a pattern such as <c>a&gt;b</c> for a height cell.</param>
/// <param name="Meaning">What the symbol means.</param>
public sealed record LegendEntry(
    [property: Description("The symbol, or the pattern of a height cell such as a>b.")] string Symbol,
    [property: Description("What the symbol means.")] string Meaning);
