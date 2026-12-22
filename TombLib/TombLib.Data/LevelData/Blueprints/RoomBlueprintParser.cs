#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombLib.LevelData.Analysis.TextViews;

namespace TombLib.LevelData.Blueprints;

/// <summary>
/// Reads the text of a blueprint (<see cref="RoomBlueprint"/>): the grid names, the row of the column labels, the rows with their z, and the syntax of every
/// cell. What the cells mean for a room is the work of <see cref="RoomBlueprintPlanner"/>.
/// </summary>
internal static class RoomBlueprintParser
{
    /// <summary>The most sectors that a blueprint covers on each side.</summary>
    public const int MaxSide = 256;

    private const string CornerLabel = "z\\x";

    /// <summary>Reads a blueprint.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The blueprint.</returns>
    /// <exception cref="RoomBlueprintException">The text is not a blueprint.</exception>
    public static RoomBlueprint Parse(string text)
    {
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var grids = new List<GridReader>();
        GridReader? current = null;

        for (int index = 0; index < lines.Length; index++)
        {
            int line = index + 1;
            List<Token> tokens = Tokenize(lines[index], line);

            if (tokens.Count == 0)
                continue;

            if (tokens.Count == 1 && GridName(tokens[0]) is { } layer)
            {
                current?.End();

                if (grids.Any(grid => grid.Layer == layer))
                    throw Error(tokens[0], $"The {Name(layer)} grid is written twice. A blueprint has at most one plan, one floor and one ceiling grid.");

                current = new GridReader(layer, line);
                grids.Add(current);
                continue;
            }

            if (current is null)
            {
                throw Error(tokens[0],
                    "A blueprint starts with the name of a grid on a line of its own: plan, floor or ceiling, followed by the rows of the grid as rooms.map answers them.");
            }

            current.Read(tokens);
        }

        if (current is null)
            throw new RoomBlueprintException(1, 1, "The blueprint is empty. Write at least one grid: plan, floor or ceiling, each with its rows as rooms.map answers them.");

        current.End();

        GridReader first = grids[0];

        foreach (GridReader grid in grids.Skip(1).Where(grid => grid.Area != first.Area))
        {
            throw new RoomBlueprintException(grid.ColumnsLine, 1,
                $"The {Name(grid.Layer)} grid covers {Describe(grid.Area)}, but the {Name(first.Layer)} grid covers {Describe(first.Area)}. Every grid of a blueprint covers the same sectors.");
        }

        return new RoomBlueprint(
            first.Area,
            first.ColumnsLine,
            grids.FirstOrDefault(static grid => grid.Layer == RoomMapLayer.Plan)?.ToGrid(),
            grids.FirstOrDefault(static grid => grid.Layer == RoomMapLayer.Floor)?.ToGrid(),
            grids.FirstOrDefault(static grid => grid.Layer == RoomMapLayer.Ceiling)?.ToGrid());
    }

    /// <summary>Gets the name of a grid as the map and the blueprint write it.</summary>
    /// <param name="layer">The grid.</param>
    /// <returns>The name.</returns>
    public static string Name(RoomMapLayer layer)
        => layer.ToString().ToLowerInvariant();

    /// <summary>Describes an area of sectors for a message.</summary>
    /// <param name="area">The area.</param>
    /// <returns>The text, for example <c>x 0-5, z 0-3</c>.</returns>
    public static string Describe(RectangleInt2 area)
        => $"x {area.X0}-{area.X1}, z {area.Y0}-{area.Y1}";

    private static RoomMapLayer? GridName(Token token)
    {
        string name = token.Text.TrimEnd(':');

        foreach (RoomMapLayer layer in Enum.GetValues<RoomMapLayer>())
        {
            if (!string.Equals(name, Name(layer), StringComparison.OrdinalIgnoreCase))
                continue;

            if (layer is RoomMapLayer.Plan or RoomMapLayer.Floor or RoomMapLayer.Ceiling)
                return layer;

            throw Error(token,
                $"The {Name(layer)} grid of a map cannot be written back: a blueprint holds the plan, floor and ceiling grids. Place objects with objects.add and set "
                + "sector flags with sectors.set-flag, or ask rooms.map for the layers plan, floor and ceiling only.");
        }

        return null;
    }

    private static List<Token> Tokenize(string line, int number)
    {
        var tokens = new List<Token>();
        int index = 0;

        while (index < line.Length)
        {
            if (char.IsWhiteSpace(line[index]))
            {
                index++;
                continue;
            }

            int start = index;

            while (index < line.Length && !char.IsWhiteSpace(line[index]))
                index++;

            tokens.Add(new Token(line[start..index], number, start + 1));
        }

        return tokens;
    }

    private static RoomBlueprintException Error(Token token, string reason)
        => new(token.Line, token.Column, reason);

    private static bool TryLabel(Token token, out int value)
        => int.TryParse(token.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    // Checks the syntax of a cell for its grid.
    private static void CheckCell(RoomMapLayer layer, Token token)
    {
        string text = token.Text;
        bool single = text.Length == 1;

        if (single && (text[0] == MapCells.Wall || PortalLetters.Letters.Contains(text[0]) || text[0] == PortalLetters.Overflow))
            return;

        if (layer == RoomMapLayer.Plan)
        {
            if (single && (text[0] == MapCells.Floor || MapCells.DiagonalWalls.Contains(text[0])))
                return;

            throw Error(token,
                $"'{text}' is not a cell of the plan grid. A plan cell is . (floor), # (wall), F, 7, L or J (a diagonal wall in the north-west, north-east, south-west "
                + $"or south-east half) or a portal letter ({PortalLetters.Letters}).");
        }

        if (BlueprintHeight.TryParse(text, out _))
            return;

        throw Error(token,
            $"'{text}' is not a cell of the {Name(layer)} grid. A height cell is h (flat), a>b, a<b, a^b or avb (a plane that rises from a to b toward east, west, north "
            + $"or south) or a~b (uneven, kept only where rooms.map draws it), with heights in clicks of 256 units from -{BlueprintHeight.MaxClicks} to "
            + $"{BlueprintHeight.MaxClicks}, such as 2, -1.5 or 0>4; # is a wall, and a letter is a portal.");
    }

    private readonly record struct Token(string Text, int Line, int Column);

    // Reads the rows of one grid: the row of the column labels first, then one row per z, from the highest z down.
    private sealed class GridReader(RoomMapLayer layer, int line)
    {
        private readonly List<(int Z, List<Token> Cells)> _rows = [];
        private int[] _columns = [];

        public RoomMapLayer Layer { get; } = layer;

        public int ColumnsLine { get; private set; } = line;

        public RectangleInt2 Area { get; private set; }

        public void Read(List<Token> tokens)
        {
            if (_columns.Length == 0)
            {
                ReadColumns(tokens);
                return;
            }

            Token label = tokens[0];

            if (!TryLabel(label, out int z))
                throw Error(label, $"A row of the {Name(Layer)} grid starts with its z, a whole number; '{label.Text}' is not one.");

            if (_rows.Count > 0 && z != _rows[^1].Z - 1)
            {
                throw Error(label,
                    $"The rows of a grid run from the highest z down, one z after the other: after the row of z {_rows[^1].Z} comes the row of z {_rows[^1].Z - 1}, not {z}.");
            }

            if (_rows.Count == MaxSide)
                throw Error(label, $"A blueprint covers at most {MaxSide} rows.");

            List<Token> cells = tokens.GetRange(1, tokens.Count - 1);

            if (cells.Count != _columns.Length)
            {
                Token place = cells.Count > _columns.Length ? cells[_columns.Length] : tokens[^1];

                throw Error(place,
                    $"The row of z {z} has {cells.Count} cells, but the {Name(Layer)} grid has {_columns.Length} columns (x {_columns[0]} to {_columns[^1]}). "
                    + "Write one cell per column, separated by spaces.");
            }

            foreach (Token cell in cells)
                CheckCell(Layer, cell);

            _rows.Add((z, cells));
        }

        public void End()
        {
            if (_columns.Length == 0)
                throw new RoomBlueprintException(ColumnsLine, 1, $"The {Name(Layer)} grid has no rows. After its name comes the row {CornerLabel} with the x of each column, then the rows.");

            if (_rows.Count == 0)
                throw new RoomBlueprintException(ColumnsLine, 1, $"The {Name(Layer)} grid has no rows of sectors after its row of columns.");

            Area = new RectangleInt2(_columns[0], _rows[^1].Z, _columns[^1], _rows[0].Z);
        }

        public BlueprintGrid ToGrid()
        {
            var cells = new BlueprintCell[_columns.Length, _rows.Count];

            foreach ((int z, List<Token> row) in _rows)
            {
                for (int column = 0; column < row.Count; column++)
                    cells[column, z - Area.Y0] = new BlueprintCell(row[column].Text, row[column].Line, row[column].Column);
            }

            return new BlueprintGrid(Layer, ColumnsLine, Area, cells);
        }

        private void ReadColumns(List<Token> tokens)
        {
            ColumnsLine = tokens[0].Line;

            if (tokens[0].Text != CornerLabel)
            {
                throw Error(tokens[0],
                    $"After the name of the {Name(Layer)} grid comes the row of its columns: {CornerLabel} followed by the x of each column, as rooms.map writes it.");
            }

            if (tokens.Count == 1)
                throw Error(tokens[0], $"The row of columns names no column: write the x of each column after {CornerLabel}.");

            if (tokens.Count - 1 > MaxSide)
                throw Error(tokens[MaxSide + 1], $"A blueprint covers at most {MaxSide} columns.");

            var columns = new int[tokens.Count - 1];

            for (int index = 1; index < tokens.Count; index++)
            {
                if (!TryLabel(tokens[index], out columns[index - 1]))
                    throw Error(tokens[index], $"A column is named by its x, a whole number; '{tokens[index].Text}' is not one.");

                if (index > 1 && columns[index - 1] != columns[index - 2] + 1)
                    throw Error(tokens[index], $"The columns run from the lowest x up, one x after the other: after x {columns[index - 2]} comes x {columns[index - 2] + 1}.");
            }

            _columns = columns;
        }
    }
}
