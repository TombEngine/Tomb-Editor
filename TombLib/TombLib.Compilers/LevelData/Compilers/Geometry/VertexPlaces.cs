#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>Finds the vertices of a list by what they have in common, such as their position, in the order of the list.</summary>
/// <typeparam name="TPlace">What the vertices have in common.</typeparam>
internal sealed class VertexPlaces<TPlace> where TPlace : notnull
{
    /// <summary>The index that stands for no vertex.</summary>
    public const int None = -1;

    private readonly Dictionary<TPlace, (int First, int Last)> _places = [];

    // For each vertex, the next one at its place.
    private readonly List<int> _next = [];

    /// <summary>Gets how many vertices are known.</summary>
    public int Count
        => _next.Count;

    /// <summary>Notes the place of the next vertex of the list.</summary>
    /// <param name="place">The place.</param>
    public void Add(TPlace place)
    {
        int index = _next.Count;
        _next.Add(None);

        if (_places.TryGetValue(place, out (int First, int Last) ends))
        {
            _next[ends.Last] = index;
            _places[place] = (ends.First, index);
        }
        else
        {
            _places.Add(place, (index, index));
        }
    }

    /// <summary>Gets the index of the first vertex at a place, or <see cref="None"/>.</summary>
    /// <param name="place">The place.</param>
    public int GetFirst(TPlace place)
        => _places.TryGetValue(place, out (int First, int Last) ends) ? ends.First : None;

    /// <summary>Gets the index of the next vertex at the place of a vertex, or <see cref="None"/>.</summary>
    /// <param name="index">The index of the vertex.</param>
    public int GetNext(int index)
        => _next[index];
}
