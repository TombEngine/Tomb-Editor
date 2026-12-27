#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// The faces of a room: their names, shapes and textures, and the triangles that they are drawn with. The faces come from the sectors, and a build of the room fills the list anew.
/// </summary>
/// <remarks>
/// The vertices are the corners of the triangles, so a corner that two triangles of a face share comes twice. They lie in the order in which the faces were built.
/// </remarks>
public sealed class RoomFaces
{
    private const int CornersOfTriangle = 3;
    private const int CornersOfQuad = 4;

    private readonly List<RoomFace> _faces = [];
    private readonly List<RoomFace> _sortedFaces = [];
    private readonly List<TextureArea> _textures = [];

    private readonly List<Vector3> _positions = [];
    private readonly List<Vector2> _textureCoordinates = [];
    private readonly List<Vector2> _editorCoordinates = [];
    private readonly List<Vector3> _colors = [];

    /// <summary>Gets the faces in the order in which they were built, which is that of their vertices.</summary>
    public IReadOnlyList<RoomFace> Faces => _faces;

    /// <summary>Gets the faces in the order of their names.</summary>
    public IReadOnlyList<RoomFace> SortedFaces => _sortedFaces;

    /// <summary>Gets the position of each vertex in the room.</summary>
    public IReadOnlyList<Vector3> Positions => _positions;

    /// <summary>Gets the texture coordinates of each vertex, in pixels of the texture of its face.</summary>
    public IReadOnlyList<Vector2> TextureCoordinates => _textureCoordinates;

    /// <summary>Gets the place of each vertex in the picture that the editor draws on a face without a texture, as its grid.</summary>
    public IReadOnlyList<Vector2> EditorCoordinates => _editorCoordinates;

    /// <summary>Gets the light of each vertex, where 1 is normal brightness.</summary>
    public IReadOnlyList<Vector3> Colors => _colors;

    /// <summary>
    /// Gets a number that changes each time the faces are built anew or <see cref="SetTexture"/> changes the texture of a face, so a cache of what was read from the list can tell that it is
    /// stale. Relighting changes only the colors and keeps it.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Gets the number of times that the faces were built, so a cache of their shapes can tell that it is stale. A new texture keeps it.
    /// </summary>
    internal int BuildCount { get; private set; }

    /// <summary>Gets <see cref="Positions"/> as the list that holds them.</summary>
    internal List<Vector3> PositionList => _positions;

    /// <summary>Gets <see cref="EditorCoordinates"/> as the list that holds them.</summary>
    internal List<Vector2> EditorCoordinateList => _editorCoordinates;

    /// <summary>Gets <see cref="Colors"/> as the list that holds them.</summary>
    internal List<Vector3> ColorList => _colors;

    /// <summary>Gets the vertices at each position.</summary>
    internal Dictionary<Vector3, List<int>> SharedVertices { get; } = [];

    /// <summary>Gets <see cref="SortedFaces"/> as a span, for code that reads all of it often.</summary>
    internal ReadOnlySpan<RoomFace> SortedFaceSpan => CollectionsMarshal.AsSpan(_sortedFaces);

    /// <summary>Gets <see cref="Positions"/> as a span, for code that reads all of it often.</summary>
    internal ReadOnlySpan<Vector3> PositionSpan => CollectionsMarshal.AsSpan(_positions);

    /// <summary>Gets <see cref="Colors"/> as a span that can be written to.</summary>
    internal Span<Vector3> ColorSpan => CollectionsMarshal.AsSpan(_colors);

    /// <summary>Finds a face.</summary>
    /// <param name="id">The name of the face.</param>
    /// <param name="face">The face.</param>
    /// <returns><see langword="true"/> when the room has the face.</returns>
    public bool TryGet(FaceId id, out RoomFace face)
    {
        int index = Find(id);

        face = index < 0 ? default : _sortedFaces[index];
        return index >= 0;
    }

    /// <summary>Tells whether the room has a face.</summary>
    /// <param name="id">The name of the face.</param>
    /// <returns><see langword="true"/> when it has.</returns>
    public bool Contains(FaceId id)
        => Find(id) >= 0;

    /// <summary>Gets the texture of a face as the editor keeps it.</summary>
    /// <param name="face">A face of the list.</param>
    /// <returns>The texture.</returns>
    public TextureArea TextureOf(in RoomFace face)
        => _textures[face.Index];

    /// <summary>Gets the texture of one triangle of a face, whose first three coordinates are those of its vertices.</summary>
    /// <param name="face">A face of the list.</param>
    /// <param name="firstVertex">The index of the first vertex of the triangle.</param>
    /// <returns>The texture.</returns>
    public TextureArea TextureOfTriangle(in RoomFace face, int firstVertex)
    {
        TextureArea texture = _textures[face.Index];

        texture.TexCoord0 = _textureCoordinates[firstVertex];
        texture.TexCoord1 = _textureCoordinates[firstVertex + 1];
        texture.TexCoord2 = _textureCoordinates[firstVertex + 2];
        return texture;
    }

    /// <summary>Goes through the triangles of all faces in the order of their vertices.</summary>
    /// <returns>The face of each triangle and the index of its first vertex.</returns>
    public IEnumerable<(RoomFace Face, int FirstVertex)> GetTriangles()
    {
        foreach (RoomFace face in _faces)
        {
            for (int vertex = face.FirstVertex; vertex < face.FirstVertex + face.VertexCount; vertex += CornersOfTriangle)
                yield return (face, vertex);
        }
    }

    /// <summary>
    /// Gets where the sector puts a vertex. Code that asks where a vertex lies, as on a portal, on the water or on the border of the room, reads this place and not the one that is drawn.
    /// </summary>
    /// <param name="vertex">The index of the vertex.</param>
    /// <returns>The position in the room.</returns>
    public Vector3 SectorPositionOf(int vertex)
        => _positions[vertex];

    /// <summary>Gets the number of corners of a face, each of which counts once.</summary>
    /// <param name="face">A face of the list.</param>
    /// <returns>The number of corners.</returns>
    public int CornerCount(in RoomFace face) => face.Shape switch
    {
        FaceShape.Triangle => CornersOfTriangle,
        FaceShape.Quad => CornersOfQuad,
        _ => throw UnknownShape(face)
    };

    /// <summary>Gets a vertex at a corner of a face. The corners run around the face in the order in which the engines draw it.</summary>
    /// <param name="face">A face of the list.</param>
    /// <param name="number">The number of the corner, from 0.</param>
    /// <returns>The index of the vertex.</returns>
    public int Corner(in RoomFace face, int number)
        => face.FirstVertex + VerticesOfCorners(face)[number];

    /// <summary>Gets the corner of each vertex of a face, as <see cref="Corner"/> counts them.</summary>
    /// <param name="face">A face of the list.</param>
    /// <returns>The numbers of the corners.</returns>
    public ReadOnlySpan<byte> CornersOfVertices(in RoomFace face) => face.Shape switch
    {
        FaceShape.Triangle => [0, 1, 2],
        FaceShape.Quad => IsSeenFromBelow(face.Id) ? [2, 0, 1, 0, 2, 3] : [2, 3, 1, 0, 1, 3],
        _ => throw UnknownShape(face)
    };

    /// <summary>
    /// Gets which diagonal of the sector a triangle of a floor or a ceiling is cut along. It is that of the surface
    /// (<see cref="SectorSurface.SplitDirectionIsXEqualsZWithDiagonalSplit"/>), except beside a triangular portal in a surface that does not fold: the portal has its own there.
    /// </summary>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="face">The face of the floor or the ceiling.</param>
    /// <returns>
    /// <see langword="true"/> for the diagonal from the corner of the lower X and Z to that of the higher X and Z, <see langword="false"/> for the other one, or <see langword="null"/> when the
    /// face is not drawn as a triangle.
    /// </returns>
    public bool? IsCutAlongXEqualsZ(int x, int z, SectorFace face)
    {
        if (!TryGet(new FaceId(x, z, face), out RoomFace triangle) || triangle.Shape != FaceShape.Triangle)
            return null;

        float middleX = (x + 0.5f) * Level.SectorSizeUnit;
        float middleZ = (z + 0.5f) * Level.SectorSizeUnit;
        int cornersOnDiagonal = 0;

        for (int number = 0; number < CornersOfTriangle; number++)
        {
            Vector3 corner = SectorPositionOf(Corner(triangle, number));

            if (corner.X > middleX == corner.Z > middleZ)
                cornersOnDiagonal++;
        }

        return cornersOnDiagonal == 2;
    }

    /// <summary>Changes the texture of a face without a new build, which would give the same. Nothing changes for a face that the room does not have.</summary>
    /// <param name="id">The name of the face.</param>
    /// <param name="texture">The texture as the editor keeps it.</param>
    public void SetTexture(FaceId id, in TextureArea texture)
    {
        Version++;

        if (!TryGet(id, out RoomFace face))
            return;

        _textures[face.Index] = texture;
        PlaceTexture(face, texture);
    }

    /// <summary>Empties the list for a new build.</summary>
    internal void Clear()
    {
        Version++;
        BuildCount++;

        _faces.Clear();
        _sortedFaces.Clear();
        _textures.Clear();
        _positions.Clear();
        _textureCoordinates.Clear();
        _editorCoordinates.Clear();
        _colors.Clear();
        SharedVertices.Clear();
    }

    /// <summary>
    /// Adds a triangle. The corners run as they do on a floor or a wall: the list turns a face that is seen from below.
    /// </summary>
    /// <param name="id">The name of the face.</param>
    /// <param name="positions">The positions of the three corners.</param>
    /// <param name="editorCoordinates">The places of the corners in the picture of the editor.</param>
    /// <param name="texture">The texture as the editor keeps it.</param>
    internal void AddTriangle(FaceId id, ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector2> editorCoordinates, in TextureArea texture)
        => Add(id, FaceShape.Triangle, positions, editorCoordinates, texture);

    /// <summary>
    /// Adds a quad. The corners run as they do on a floor or a wall: the list turns a face that is seen from below.
    /// </summary>
    /// <param name="id">The name of the face.</param>
    /// <param name="positions">The positions of the four corners.</param>
    /// <param name="editorCoordinates">The places of the corners in the picture of the editor.</param>
    /// <param name="texture">The texture as the editor keeps it.</param>
    internal void AddQuad(FaceId id, ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector2> editorCoordinates, in TextureArea texture)
        => Add(id, FaceShape.Quad, [positions[1], positions[2], positions[0], positions[3], positions[0], positions[2]],
            [editorCoordinates[1], editorCoordinates[2], editorCoordinates[0], editorCoordinates[3], editorCoordinates[0], editorCoordinates[2]], texture);

    /// <summary>Ends a build: finds the vertices at one position and gives every vertex the ambient light.</summary>
    /// <param name="ambientLight">The ambient light of the room.</param>
    internal void Complete(Vector3 ambientLight)
    {
        for (int i = 0; i < _positions.Count; i++)
        {
            if (!SharedVertices.TryGetValue(_positions[i], out List<int>? vertices))
                SharedVertices.Add(_positions[i], vertices = []);

            vertices.Add(i);
        }

        CollectionsMarshal.SetCount(_colors, _positions.Count);
        ColorSpan.Fill(ambientLight);
    }

    private void Add(FaceId id, FaceShape shape, ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector2> editorCoordinates, in TextureArea texture)
    {
        var face = new RoomFace(id, shape, _faces.Count, _positions.Count, positions.Length);

        // The faces come sector by sector, so the place is near the end.
        int place = _sortedFaces.Count;

        while (place > 0 && _sortedFaces[place - 1].Id.CompareTo(id) > 0)
            place--;

        if (place > 0 && _sortedFaces[place - 1].Id == id)
            throw new ArgumentException($"The room has the face {id} already.", nameof(id));

        _sortedFaces.Insert(place, face);
        _faces.Add(face);
        _textures.Add(texture);

        _positions.AddRange(positions);
        _editorCoordinates.AddRange(editorCoordinates);

        if (IsSeenFromBelow(id))
        {
            for (int i = face.FirstVertex; i < _positions.Count; i += 3)
            {
                (_positions[i], _positions[i + 2]) = (_positions[i + 2], _positions[i]);
                (_editorCoordinates[i], _editorCoordinates[i + 2]) = (_editorCoordinates[i + 2], _editorCoordinates[i]);
            }
        }

        CollectionsMarshal.SetCount(_textureCoordinates, _positions.Count);
        PlaceTexture(face, texture);
    }

    // The texture lies the other way around on a ceiling, so its corners are not those of the face there.
    private void PlaceTexture(in RoomFace face, in TextureArea texture)
    {
        bool isSeenFromBelow = IsSeenFromBelow(face.Id);
        Span<Vector2> vertices = CollectionsMarshal.AsSpan(_textureCoordinates).Slice(face.FirstVertex, face.VertexCount);

        ReadOnlySpan<byte> corners = face.Shape switch
        {
            FaceShape.Triangle => isSeenFromBelow ? [2, 1, 0] : [0, 1, 2],
            FaceShape.Quad => isSeenFromBelow ? [1, 3, 2, 3, 1, 0] : [2, 3, 1, 0, 1, 3],
            _ => throw UnknownShape(face)
        };

        for (int i = 0; i < corners.Length; i++)
            vertices[i] = texture.GetTexCoord(corners[i]);
    }

    private int Find(FaceId id)
    {
        ReadOnlySpan<RoomFace> faces = SortedFaceSpan;
        int start = 0;
        int end = faces.Length - 1;

        while (start <= end)
        {
            int middle = (start + end) / 2;
            int order = faces[middle].Id.CompareTo(id);

            if (order == 0)
                return middle;

            if (order < 0)
                start = middle + 1;
            else
                end = middle - 1;
        }

        return -1;
    }

    private static ReadOnlySpan<byte> VerticesOfCorners(in RoomFace face) => face.Shape switch
    {
        FaceShape.Triangle => [0, 1, 2],
        FaceShape.Quad => IsSeenFromBelow(face.Id) ? [1, 2, 0, 5] : [3, 2, 0, 1],
        _ => throw UnknownShape(face)
    };

    private static bool IsSeenFromBelow(FaceId id)
        => id.TryGetSector(out SectorFaceIdentity sectorFace) && sectorFace.Face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2;

    private static ArgumentException UnknownShape(in RoomFace face)
        => new($"The face {face.Id} has the shape {face.Shape}, whose corners are not known.", nameof(face));
}
