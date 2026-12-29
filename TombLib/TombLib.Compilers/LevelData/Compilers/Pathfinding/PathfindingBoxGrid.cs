#nullable enable

using System;
using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>Finds the boxes that are near a box on the map, so that a level with thousands of boxes does not have to compare each with all others.</summary>
internal sealed class PathfindingBoxGrid
{
    // An enemy can jump over a gap of two sectors, so boxes that are farther apart never have an overlap.
    private const int LargestGap = 2;

    // The side of a cell in sectors: about as large as a large box.
    private const int CellSize = 8;

    private readonly Dictionary<(int X, int Z), List<int>> _cells = [];
    private readonly List<int> _near = [];

    // For each box, the last search that found it, since a box can lie in several cells.
    private readonly int[] _foundBy;

    private int _search;

    /// <summary>Initializes a new instance of the <see cref="PathfindingBoxGrid"/> class with all boxes of a level.</summary>
    /// <param name="boxes">The boxes, which keep their size from now on.</param>
    public PathfindingBoxGrid(IReadOnlyList<PathfindingBox> boxes)
    {
        _foundBy = new int[boxes.Count];

        for (int index = 0; index < boxes.Count; index++)
        {
            foreach ((int X, int Z) cell in GetCells(boxes[index], 0))
            {
                if (!_cells.TryGetValue(cell, out List<int>? inCell))
                    _cells.Add(cell, inCell = []);

                inCell.Add(index);
            }
        }
    }

    /// <summary>Gets the indices of all boxes that can have an overlap with a box, and of some more, from the lowest to the highest. The box itself is among them.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The indices, until the next call.</returns>
    public IReadOnlyList<int> GetNear(PathfindingBox box)
    {
        _search++;
        _near.Clear();

        foreach ((int X, int Z) cell in GetCells(box, LargestGap))
        {
            if (!_cells.TryGetValue(cell, out List<int>? inCell))
                continue;

            foreach (int index in inCell)
            {
                if (_foundBy[index] == _search)
                    continue;

                _foundBy[index] = _search;
                _near.Add(index);
            }
        }

        _near.Sort();
        return _near;
    }

    private static IEnumerable<(int X, int Z)> GetCells(PathfindingBox box, int margin)
    {
        for (int x = Cell(box.Xmin - margin); x <= Cell(box.Xmax + margin); x++)
        {
            for (int z = Cell(box.Zmin - margin); z <= Cell(box.Zmax + margin); z++)
                yield return (x, z);
        }

        static int Cell(int sector)
            => (int)Math.Floor(sector / (float)CellSize);
    }
}
