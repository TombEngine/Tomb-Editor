#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>A mesh of a wad that is put together from the meshes of a 3D file.</summary>
/// <param name="name">The name of the mesh.</param>
/// <param name="maxSharedTextureSize">The width and height up to which a picture as a whole is the area that the textures of its faces belong to, or 0 for none. The faces of a larger one keep areas of their own.</param>
/// <param name="placeholderTexture">The texture for faces without one.</param>
/// <remarks>
/// Assimp splits a vertex when its faces show other parts of the picture, and has no option against it. A wad has the texture on the face, so vertices that are equal in all that a wad stores become one
/// again: the first of them.
/// </remarks>
internal sealed class ImportedWadMesh(string name, int maxSharedTextureSize, TextureArea placeholderTexture)
{
    // About the smallest strength that fits into a byte (1 / 255). Smoothing in 3D programs leaves weaker ones.
    private const float SmallestStrength = 0.004f;

    private readonly WadMesh _mesh = new() { Name = name };

    // The vertices of the mesh at each position, first added first.
    private readonly Dictionary<Vector3, List<int>> _verticesByPosition = [];

    // A wad mesh has colors and bones for all of its vertices or for none.
    private bool _hasColors = true;
    private bool _hasWeights = true;

    /// <summary>Adds the faces of a mesh with the vertices that they use.</summary>
    /// <param name="source">The mesh of the file.</param>
    public void Add(IOMesh source)
    {
        var vertices = new SourceVertices(source);

        if (vertices.Colors.Count == 0)
        {
            _hasColors = false;
            _mesh.VertexColors.Clear();
        }

        if (vertices.Weights.Count == 0)
        {
            _hasWeights = false;
            _mesh.VertexWeights.Clear();
        }

        foreach (IOSubmesh submesh in source.Submeshes.Values)
        {
            foreach (IOPolygon polygon in submesh.Polygons)
                _mesh.Polys.Add(CreatePolygon(polygon, source, submesh.Material, vertices));
        }
    }

    /// <summary>Completes the mesh, which must not be added to any more.</summary>
    /// <param name="recalculateNormals">Whether the normals of the file are left out.</param>
    /// <returns>The mesh.</returns>
    public WadMesh Finish(bool recalculateNormals)
    {
        _mesh.BoundingBox = _mesh.CalculateBoundingBox();
        _mesh.BoundingSphere = _mesh.CalculateBoundingSphere();

        if (!_mesh.HasNormals || recalculateNormals)
            _mesh.CalculateNormals();

        return _mesh;
    }

    private WadPolygon CreatePolygon(IOPolygon source, IOMesh sourceMesh, IOMaterial material, SourceVertices vertices)
    {
        bool isQuad = source.Shape == IOPolygonShape.Quad;

        var polygon = new WadPolygon
        {
            Shape = isQuad ? WadPolygonShape.Quad : WadPolygonShape.Triangle,
            Index0 = FindOrAddVertex(vertices, source.Indices[0]),
            Index1 = FindOrAddVertex(vertices, source.Indices[1]),
            Index2 = FindOrAddVertex(vertices, source.Indices[2]),
            Texture = CreateTexture(source, sourceMesh.UV, material),
            ShineStrength = (byte)Math.Min(Math.Round(material.Shininess / 16.0f, MidpointRounding.ToEven), 63)
        };

        if (isQuad)
            polygon.Index3 = FindOrAddVertex(vertices, source.Indices[3]);

        return polygon;
    }

    private TextureArea CreateTexture(IOPolygon polygon, List<Vector2> coordinates, IOMaterial material)
    {
        TextureArea area = placeholderTexture;

        if (material.Texture is { } texture)
        {
            area = new TextureArea { Texture = texture };
            area.SetParentArea(maxSharedTextureSize);

            area.TexCoord0 = coordinates[polygon.Indices[0]];
            area.TexCoord1 = coordinates[polygon.Indices[1]];
            area.TexCoord2 = coordinates[polygon.Indices[2]];
            area.TexCoord3 = polygon.Shape == IOPolygonShape.Quad ? coordinates[polygon.Indices[3]] : area.TexCoord2;

            area.ClampToBounds();
        }

        area.DoubleSided = material.DoubleSided;
        area.BlendMode = material.AdditiveBlending ? BlendMode.Additive : BlendMode.Normal;

        return area;
    }

    private int FindOrAddVertex(SourceVertices source, int index)
    {
        Vector3 position = source.Positions[index];

        if (!_verticesByPosition.TryGetValue(position, out List<int>? candidates))
        {
            candidates = [];
            _verticesByPosition.Add(position, candidates);
        }

        foreach (int candidate in candidates)
        {
            if (IsEqual(source, index, candidate))
                return candidate;
        }

        int added = _mesh.VertexPositions.Count;
        candidates.Add(added);

        _mesh.VertexPositions.Add(position);

        if (_hasColors)
            _mesh.VertexColors.Add(source.Colors[index]);

        if (source.Normals.Count > 0)
            _mesh.VertexNormals.Add(source.Normals[index]);

        if (_hasWeights)
            _mesh.VertexWeights.Add(source.Weights[index]);

        return added;
    }

    // The position is compared again, because a position that is no number is a key of the lookup but equal to nothing.
    private bool IsEqual(SourceVertices source, int index, int candidate)
        => source.Positions[index] == _mesh.VertexPositions[candidate]
            && (_mesh.VertexColors.Count == 0 || source.Colors[index] == _mesh.VertexColors[candidate])
            && (_mesh.VertexNormals.Count == 0 || source.Normals[index] == _mesh.VertexNormals[candidate])
            && (_mesh.VertexWeights.Count == 0 || source.Weights[index] == _mesh.VertexWeights[candidate]);

    /// <summary>The vertices of a mesh of the file, as a wad stores them. What the file does not have for all vertices is empty.</summary>
    private sealed class SourceVertices(IOMesh source)
    {
        public List<Vector3> Positions { get; } = source.Positions.ConvertAll(Round);

        public List<Vector3> Normals { get; } = source.Normals.Count == source.Positions.Count ? source.Normals.ConvertAll(Round) : [];

        public List<Vector3> Colors { get; } = source.Colors.Count == source.Positions.Count ? source.Colors.ConvertAll(static color => color.To3()) : [];

        public List<VertexWeight> Weights { get; } = source.Weights.Count == source.Positions.Count ? source.Weights.ConvertAll(TakeStrongestBones) : [];

        // Vertices that belong together differ in the last digits in some files.
        private static Vector3 Round(Vector3 value)
            => new((float)Math.Round(value.X, 3), (float)Math.Round(value.Y, 3), (float)Math.Round(value.Z, 3));

        // Takes the bones that hold a vertex most, in the order in which the model has them, so that their strengths add up to 1.
        private static VertexWeight TakeStrongestBones(List<KeyValuePair<int, float>> bones)
        {
            var weight = new VertexWeight();

            var strongest = bones
                .Select(static (bone, place) => (Index: bone.Key, Strength: bone.Value, Place: place))
                .Where(static bone => !(bone.Strength < SmallestStrength))
                .OrderByDescending(static bone => bone.Strength)
                .Take(weight.Index.Length)
                .OrderBy(static bone => bone.Place)
                .ToList();

            for (int i = 0; i < strongest.Count; i++)
            {
                weight.Index[i] = strongest[i].Index;
                weight.Weight[i] = strongest[i].Strength;
            }

            float total = weight.Weight[0] + weight.Weight[1] + weight.Weight[2] + weight.Weight[3];

            if (total != 0.0f)
            {
                for (int i = 0; i < weight.Weight.Length; i++)
                    weight.Weight[i] /= total;
            }

            return weight;
        }
    }
}
