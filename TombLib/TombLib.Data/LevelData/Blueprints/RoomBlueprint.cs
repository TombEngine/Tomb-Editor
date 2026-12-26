#nullable enable

using TombLib.LevelData.Analysis.TextViews;

namespace TombLib.LevelData.Blueprints;

/// <summary>
/// A room written as text: the plan, floor and ceiling grids of a map (<see cref="RoomTextMap"/>) in the same format, so an agent can read a room, edit the
/// grids and write them back. <see cref="RoomBlueprintPlanner"/> tells what a blueprint changes in a room, and <see cref="RoomBlueprintBuilder"/> builds it.
/// </summary>
/// <remarks>
/// <para>
/// The text holds one or more grids. Each starts with a line that names it (<c>plan</c>, <c>floor</c> or <c>ceiling</c>, optionally followed by a colon),
/// then the rows of the grid as the map answers them: a row that names the columns (<c>z\x</c> and the x of each column, rising to the right), then one row
/// per z, from the highest z at the top down, each starting with its z. Cells are separated by spaces, so the alignment of the map does not matter.
/// Blank lines are skipped. Every grid covers the same sectors.
/// </para>
/// <para>
/// The column and row labels are the coordinates of the sectors in the room the blueprint is written for, so a blueprint can cover a part of a room.
/// </para>
/// </remarks>
public sealed class RoomBlueprint
{
    internal RoomBlueprint(RectangleInt2 area, int line, BlueprintGrid? plan, BlueprintGrid? floor, BlueprintGrid? ceiling)
    {
        Area = area;
        Line = line;
        Plan = plan;
        Floor = floor;
        Ceiling = ceiling;
    }

    /// <summary>Gets the sectors that the blueprint covers: x from <c>X0</c> to <c>X1</c>, z from <c>Y0</c> to <c>Y1</c>.</summary>
    public RectangleInt2 Area { get; }

    /// <summary>Gets the line of the first row that names the columns, where a problem of the blueprint as a whole is reported.</summary>
    public int Line { get; }

    /// <summary>Gets the plan grid, or <see langword="null"/> when the blueprint has none.</summary>
    public BlueprintGrid? Plan { get; }

    /// <summary>Gets the floor grid, or <see langword="null"/> when the blueprint has none.</summary>
    public BlueprintGrid? Floor { get; }

    /// <summary>Gets the ceiling grid, or <see langword="null"/> when the blueprint has none.</summary>
    public BlueprintGrid? Ceiling { get; }

    /// <summary>Reads a blueprint.</summary>
    /// <param name="text">The text of the grids.</param>
    /// <returns>The blueprint.</returns>
    /// <exception cref="RoomBlueprintException">The text is not a blueprint; the exception names the line and the column of the problem.</exception>
    public static RoomBlueprint Parse(string text)
        => RoomBlueprintParser.Parse(text);
}

/// <summary>One grid of a blueprint: its cells, each with its place in the text.</summary>
public sealed class BlueprintGrid
{
    private readonly BlueprintCell[,] _cells;
    private readonly RectangleInt2 _area;

    internal BlueprintGrid(RoomMapLayer layer, int line, RectangleInt2 area, BlueprintCell[,] cells)
    {
        Layer = layer;
        Line = line;
        _area = area;
        _cells = cells;
    }

    /// <summary>Gets the grid: <see cref="RoomMapLayer.Plan"/>, <see cref="RoomMapLayer.Floor"/> or <see cref="RoomMapLayer.Ceiling"/>.</summary>
    public RoomMapLayer Layer { get; }

    /// <summary>Gets the line that names the grid.</summary>
    public int Line { get; }

    /// <summary>Gets the cell of a sector.</summary>
    /// <param name="x">The x of the sector, in the coordinates of the blueprint.</param>
    /// <param name="z">The z of the sector.</param>
    /// <returns>The cell.</returns>
    public BlueprintCell this[int x, int z]
        => _cells[x - _area.X0, z - _area.Y0];
}

/// <summary>A cell of a blueprint grid.</summary>
/// <param name="Text">The text of the cell.</param>
/// <param name="Line">The line of the cell, counted from 1.</param>
/// <param name="Column">The column where the cell starts, counted from 1.</param>
public readonly record struct BlueprintCell(string Text, int Line, int Column);
