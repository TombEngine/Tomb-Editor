#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds vertices to a vertex list so that equal vertices share one index. Two vertices merge only when the comparer
/// calls them equal, never because their hash codes match, and the list keeps the order in which distinct vertices were
/// first added, so the same input always gives the same list.
/// </summary>
/// <remarks>
/// The merger keeps the added vertices as dictionary keys. A vertex must not change in a field that the comparer reads
/// while the merger is in use.
/// </remarks>
/// <typeparam name="TVertex">The vertex type of the list.</typeparam>
public sealed class VertexMerger<TVertex> where TVertex : notnull
{
    private readonly Dictionary<TVertex, int> _indices;
    private readonly List<TVertex> _vertices;

    /// <summary>Creates a merger that appends to <paramref name="vertices"/>.</summary>
    /// <param name="vertices">The vertex list to fill. Vertices already in it are not merged with new ones.</param>
    /// <param name="comparer">Decides which vertices are equal; its hash code must be the same on every run.</param>
    public VertexMerger(List<TVertex> vertices, IEqualityComparer<TVertex> comparer)
    {
        _vertices = vertices;
        _indices = new Dictionary<TVertex, int>(comparer);
    }

    /// <summary>
    /// Returns the index of a vertex equal to <paramref name="vertex"/> that this merger added before, or appends
    /// <paramref name="vertex"/> to the list and returns its new index.
    /// </summary>
    public int GetOrAdd(TVertex vertex)
    {
        if (_indices.TryGetValue(vertex, out int index))
            return index;

        index = _vertices.Count;
        _vertices.Add(vertex);
        _indices.Add(vertex, index);
        return index;
    }

    /// <summary>Gets the index of a vertex equal to <paramref name="vertex"/> that this merger added before.</summary>
    /// <param name="vertex">The vertex.</param>
    /// <param name="index">The index in the list.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    public bool TryGet(TVertex vertex, out int index)
        => _indices.TryGetValue(vertex, out index);
}
