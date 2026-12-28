#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Lighting;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the corners of the faces that extensions added to a room to a compiler's vertex list. A corner that is the same as one of the faces of the sectors shares its vertex. The others share one
/// only among each other, and only when the light of the rooms behind the portals changes them in the same way (<see cref="AddedVertexLight{TVertex}"/>).
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed class AddedVertexMerger<TVertex> where TVertex : notnull
{
    private readonly Room _room;
    private readonly List<TVertex> _vertices;
    private readonly RoomGeometryRules<TVertex> _rules;
    private readonly RoomVertexMerger<TVertex> _plainMerger;

    // Each different vertex has a number here, also the ends.
    private readonly Dictionary<TVertex, int> _numbers;
    private readonly List<TVertex> _numbered = [];

    // The indices of the added vertices in the list of the room.
    private readonly Dictionary<(int Number, AddedVertexPlace? Place), int> _indices = [];

    // The numbers of the ends by their vertices in the plain faces of the room.
    private readonly Dictionary<int, int> _ends = [];

    /// <summary>Creates a merger that appends to <paramref name="vertices"/>.</summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="vertices">The vertex list of the compiled room.</param>
    /// <param name="rules">The rules of the compiler.</param>
    /// <param name="plainMerger">What adds the faces of the sectors to the same list.</param>
    public AddedVertexMerger(Room room, List<TVertex> vertices, RoomGeometryRules<TVertex> rules, RoomVertexMerger<TVertex> plainMerger)
    {
        _room = room;
        _vertices = vertices;
        _rules = rules;
        _plainMerger = plainMerger;
        _numbers = new Dictionary<TVertex, int>(rules.Comparer);
    }

    /// <summary>Makes the vertices of a face. Afterwards the room is not needed for them any more.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The vertex of each corner.</returns>
    public AddedVertex<TVertex>[] CreateVertices(in WrittenAddedFace face)
    {
        var vertices = new AddedVertex<TVertex>[face.CornerCount];

        for (int number = 0; number < vertices.Length; number++)
            vertices[number] = CreateVertex(face, number);

        return vertices;
    }

    /// <summary>Adds vertices, except those that can share one in the list.</summary>
    /// <param name="vertices">The vertices from <see cref="CreateVertices"/>.</param>
    /// <returns>The index of each vertex.</returns>
    public int[] GetOrAdd(AddedVertex<TVertex>[] vertices)
        => Array.ConvertAll(vertices, GetOrAdd);

    /// <summary>Gets what the matching of the light at the portals has to know about the vertices. The list of the room must be complete.</summary>
    /// <returns>The light, or <see langword="null"/> when all vertices are those of the faces of the sectors.</returns>
    public AddedVertexLight<TVertex>? CreateLight()
    {
        if (_indices.Count == 0)
            return null;

        var missingEnds = new List<TVertex>();
        var endIndices = new Dictionary<int, int> { [AddedVertexPlace.None] = PortalLightFollower.NoEnd };

        foreach (int end in _ends.Values.Distinct())
        {
            if (!_plainMerger.TryGet(_numbered[end], out int index))
            {
                index = _vertices.Count + missingEnds.Count;
                missingEnds.Add(_numbered[end]);
            }

            endIndices.Add(end, index);
        }

        var followers = new List<PortalLightFollower>();

        foreach (((_, AddedVertexPlace? key), int index) in _indices)
        {
            if (key is { } place)
                followers.Add(new PortalLightFollower(index, endIndices[place.First], endIndices[place.Second], endIndices[place.Third], place.Shares, place.IsOnEdge, place.OwnColor));
        }

        return new AddedVertexLight<TVertex>(new HashSet<int>(_indices.Values), followers, missingEnds);
    }

    private AddedVertex<TVertex> CreateVertex(in WrittenAddedFace face, int number)
    {
        AddedRoomCorner corner = face.CornerOf(number);
        TVertex vertex = _rules.CreateVertex(_room, corner.Position, face.ColorOf(number), number);

        if (!face.Face.Group.IsLitByRoom)
            return new AddedVertex<TVertex>(vertex, IsPlain: false, Place: null);

        Vector3 weights = corner.Place.Weights;

        if (corner.IsOnBorder && corner.OwnColor == Vector3.One && (weights.X == 1.0f || weights.Y == 1.0f || weights.Z == 1.0f))
            return new AddedVertex<TVertex>(vertex, IsPlain: true, Place: null);

        return new AddedVertex<TVertex>(vertex, IsPlain: false, CreatePlace(corner));
    }

    private AddedVertexPlace CreatePlace(in AddedRoomCorner corner)
    {
        Span<(int Number, float Share)> ends = [(AddedVertexPlace.None, 0.0f), (AddedVertexPlace.None, 0.0f), (AddedVertexPlace.None, 0.0f)];
        int count = 0;

        for (int i = 0; i < 3; i++)
        {
            // The face of the sector gave light to the room behind a portal at each of its vertices, so one that the corner has no share of has a number too.
            int number = NumberOfEnd(corner.Place.FirstVertex + i);

            if (corner.Place.Weights[i] > 0.0f)
                ends[count++] = (number, corner.Place.Weights[i]);
        }

        ends[..count].Sort(static (first, second) => first.Number.CompareTo(second.Number));

        return new AddedVertexPlace(ends[0].Number, ends[1].Number, ends[2].Number, new Vector3(ends[0].Share, ends[1].Share, ends[2].Share), corner.IsOnBorder, corner.OwnColor);
    }

    private int NumberOfEnd(int plainVertex)
    {
        if (_ends.TryGetValue(plainVertex, out int number))
            return number;

        number = NumberOf(_rules.CreateVertex(_room, _room.Plain.Positions[plainVertex], _room.Plain.Colors[plainVertex], corner: 0));
        _ends.Add(plainVertex, number);

        return number;
    }

    private int GetOrAdd(AddedVertex<TVertex> added)
    {
        if (added.IsPlain)
            return _plainMerger.GetOrAdd(added.Vertex);

        (int, AddedVertexPlace?) key = (NumberOf(added.Vertex), added.Place);

        if (_indices.TryGetValue(key, out int index))
            return index;

        index = _vertices.Count;
        _vertices.Add(added.Vertex);
        _indices.Add(key, index);

        return index;
    }

    private int NumberOf(TVertex vertex)
    {
        if (_numbers.TryGetValue(vertex, out int number))
            return number;

        number = _numbered.Count;
        _numbered.Add(vertex);
        _numbers.Add(vertex, number);

        return number;
    }
}
