#nullable enable

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// Sorts vertices into groups by joining them in pairs: two vertices are in one group when a chain of joined pairs leads from one to the other. Looking
/// up a group changes nothing, so several threads can do it at once.
/// </summary>
internal sealed class JoinedVertices
{
    // The vertex above each vertex in the tree of its group; the top of the tree is its own parent and names the group.
    private readonly int[] _parents;
    private readonly int[] _sizes;

    /// <summary>Starts with every vertex in a group of its own.</summary>
    /// <param name="count">The number of vertices.</param>
    public JoinedVertices(int count)
    {
        _parents = new int[count];
        _sizes = new int[count];

        for (int i = 0; i < count; i++)
        {
            _parents[i] = i;
            _sizes[i] = 1;
        }
    }

    /// <summary>Starts with the groups of another instance, which stays as it is.</summary>
    public JoinedVertices(JoinedVertices other)
    {
        _parents = [.. other._parents];
        _sizes = [.. other._sizes];
    }

    /// <summary>Gets the number of the group that a vertex is in. It is valid until the next join.</summary>
    public int GroupOf(int vertex)
    {
        while (_parents[vertex] != vertex)
            vertex = _parents[vertex];

        return vertex;
    }

    /// <summary>Makes one group of the groups that two vertices are in.</summary>
    public void Join(int first, int second)
    {
        int larger = GroupOf(first);
        int smaller = GroupOf(second);

        if (larger == smaller)
            return;

        // The smaller tree goes below the larger one, which keeps the way to the top short.
        if (_sizes[larger] < _sizes[smaller])
            (larger, smaller) = (smaller, larger);

        _parents[smaller] = larger;
        _sizes[larger] += _sizes[smaller];
    }
}
