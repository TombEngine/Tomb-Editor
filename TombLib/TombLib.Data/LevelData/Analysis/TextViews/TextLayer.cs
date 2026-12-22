#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>One grid of a text view: its rows of characters, the meaning of each symbol that the rows hold, and notes on single sectors.</summary>
/// <param name="Name">The name of the grid, for example <c>plan</c> or <c>floor</c>.</param>
/// <param name="Rows">The rows of the grid: the first names the columns, and each other row starts with its label.</param>
/// <param name="Legend">The symbols that the rows hold, each with its meaning, in a fixed order.</param>
/// <param name="Notes">
/// What the cells of single sectors cannot show, in the order of the rows and then the columns (of the sectors along the cut, for a section), or
/// <see langword="null"/> when there is nothing to note. A grid with no notes is serialized without the field.
/// </param>
public sealed record TextLayer(
    [property: Description("The name of the grid: plan, floor, ceiling, objects or flags for a map, section for a section.")] string Name,
    [property: Description("The rows of the grid as text, top first. The first row names the columns (x or z in sectors) after the label of the label column; each other row starts with its label and holds one cell per column, aligned under the column names.")] IReadOnlyList<string> Rows,
    [property: Description("Every symbol that the rows hold, with its meaning; a symbol that is not used is left out.")] IReadOnlyList<LegendEntry> Legend,
    [property: Description("What the cells cannot show, one line per sector, top row first (for a section, from the left); left out when there is nothing to note. The floor and ceiling grids of a map and a section note each sector whose floor or ceiling has a detached diagonal step half (a step half with heights of its own, which geometry.detach-halves and the arrows of geometry.raise make), as 'x X, z Z: step half: a/b' ('floor step half' or 'ceiling step half' in a section): the heights of the step half in clicks at its diagonal corner of the lower x (a) and of the higher x (b), relative to the y of the room; its third corner is the apex, the corner of the sector that the step half has alone. The plan, floor and ceiling grids of a map note each sector that a floor or ceiling portal opens in only one of its two triangles, with the solid half and its height in clicks: the cell shows the letter of the portal, but half the sector is solid.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Notes = null);

/// <summary>A symbol of a text view and its meaning.</summary>
/// <param name="Symbol">The symbol: one character, or a pattern such as <c>a&gt;b</c> for a height cell.</param>
/// <param name="Meaning">What the symbol means.</param>
public sealed record LegendEntry(
    [property: Description("The symbol, or the pattern of a height cell such as a>b.")] string Symbol,
    [property: Description("What the symbol means.")] string Meaning);
