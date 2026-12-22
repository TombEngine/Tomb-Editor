#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Lays out a grid of cells as rows of text: a first row that names the columns, then one row per label, with every cell right-aligned under its
/// column name so that a reader can count columns by eye.
/// </summary>
internal static class TextGrid
{
    private const string LabelGap = "  ";

    /// <summary>Lays out a grid.</summary>
    /// <param name="corner">The text above the row labels, which names both axes, for example <c>z\x</c>.</param>
    /// <param name="columns">The names of the columns, from left to right.</param>
    /// <param name="rows">The labels of the rows, from top to bottom.</param>
    /// <param name="cell">Gives the text of a cell from the index of its row and the index of its column.</param>
    /// <returns>The rows of text, the row of the column names first.</returns>
    public static IReadOnlyList<string> Render(string corner, IReadOnlyList<int> columns, IReadOnlyList<int> rows, Func<int, int, string> cell)
    {
        string[] columnNames = [.. columns.Select(static column => column.ToString(CultureInfo.InvariantCulture))];
        string[] rowNames = [.. rows.Select(static row => row.ToString(CultureInfo.InvariantCulture))];
        var cells = new string[rows.Count, columns.Count];
        int width = columnNames.Length == 0 ? 1 : columnNames.Max(static name => name.Length);

        for (int row = 0; row < rows.Count; row++)
        {
            for (int column = 0; column < columns.Count; column++)
            {
                cells[row, column] = cell(row, column);
                width = Math.Max(width, cells[row, column].Length);
            }
        }

        int labelWidth = Math.Max(corner.Length, rowNames.Length == 0 ? 0 : rowNames.Max(static name => name.Length));
        var lines = new List<string>(rows.Count + 1) { Line(corner, labelWidth, columnNames, width) };

        for (int row = 0; row < rows.Count; row++)
        {
            string[] line = new string[columns.Count];

            for (int column = 0; column < columns.Count; column++)
                line[column] = cells[row, column];

            lines.Add(Line(rowNames[row], labelWidth, line, width));
        }

        return lines;
    }

    private static string Line(string label, int labelWidth, string[] cells, int width)
    {
        var text = new StringBuilder(labelWidth + LabelGap.Length + (cells.Length * (width + 1)));

        text.Append(label.PadLeft(labelWidth)).Append(LabelGap);

        for (int index = 0; index < cells.Length; index++)
        {
            if (index > 0)
                text.Append(' ');

            text.Append(cells[index].PadLeft(width));
        }

        return text.ToString();
    }
}
