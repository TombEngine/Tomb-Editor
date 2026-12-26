#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.RoomMeshes;

/// <summary>
/// The vertices and the faces of a room in the TombEngine level format: those of its own geometry, of the static meshes merged into it and of its imported
/// geometry. A face with a texture on both sides is two faces.
/// </summary>
internal sealed class TombEngineRoomMesh
{
    private readonly Room _room;
    private readonly LevelSettings _settings;
    private readonly TombEngineRoomTextures _textures;
    private readonly TombEngineRoomNormals _normals;
    private readonly IProgressReporter _progressReporter;

    /// <summary>Initializes a new instance of the <see cref="TombEngineRoomMesh"/> class, without vertices and faces.</summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="textures">Receives the textures of the faces.</param>
    /// <param name="normals">Receives what the normals of the faces need, beside the faces themselves.</param>
    /// <param name="progressReporter">Receives the warnings.</param>
    public TombEngineRoomMesh(Room room, TombEngineRoomTextures textures, TombEngineRoomNormals normals, IProgressReporter progressReporter)
    {
        _room = room;
        _settings = room.Level.Settings;
        _textures = textures;
        _normals = normals;
        _progressReporter = progressReporter;
    }

    /// <summary>Gets the vertices.</summary>
    public List<TombEngineVertex> Vertices { get; } = [];

    /// <summary>Gets the faces.</summary>
    public List<TombEnginePolygon> Polygons { get; } = [];

    /// <summary>Adds the faces of the sectors.</summary>
    public void AddOwnFaces()
    {
        var merger = new RoomVertexMerger<TombEngineVertex>(_room, Vertices, TombEngineRoomGeometryRules.Instance);

        foreach (RoomGeometryFace face in RoomGeometryFaces.Written(_room, _settings.Engine.Textures.MaxFaceSpan, _progressReporter))
        {
            int vertex0 = merger.GetOrAdd(face.Corner0, 0);
            int vertex1 = merger.GetOrAdd(face.Corner1, 1);
            int vertex2 = merger.GetOrAdd(face.Corner2, 2);

            bool isTriangle = face.Shape != FaceShape.Quad;
            int[] vertices = isTriangle ? [vertex0, vertex1, vertex2] : [vertex0, vertex1, vertex2, merger.GetOrAdd(face.Corner3, 3)];

            BlendMode blendMode = _textures.BlendModeOf(face.Texture);
            int material = _textures.MaterialOf(face.Texture.Texture);

            TombEnginePolygon front = AddFace(vertices, _textures.Add(face.FrontTexture, isTriangle, blendMode), blendMode, material);

            if (face.Texture.DoubleSided)
                AddBackFace(front, vertices, _textures.Add(face.BackTexture, isTriangle, blendMode), blendMode, material);
        }
    }

    /// <summary>Adds the static meshes that the level settings merge into the rooms.</summary>
    public void AddMergedStatics()
    {
        foreach (StaticInstance instance in _room.Objects.OfType<StaticInstance>())
        {
            AutoStaticMeshMergeEntry? merge = _settings.AutoStaticMeshMerges.Find(entry => entry.meshId == instance.WadObjectId.TypeId);

            if (merge is not null && _settings.WadTryGetStatic(instance.WadObjectId)?.Mesh is WadMesh mesh)
                AddMergedStatic(instance, mesh, merge);
        }
    }

    /// <summary>Adds the imported geometry.</summary>
    public void AddImportedGeometry()
    {
        var importedVertices = new TombEngineImportedGeometryVertices(Vertices);

        foreach (ImportedGeometryInstance geometry in _room.Objects.OfType<ImportedGeometryInstance>())
        {
            if (geometry.Model?.LoadedModel is not { } model)
                continue;

            int firstVertex = Vertices.Count;

            foreach (ImportedGeometryMesh mesh in model.Meshes)
            {
                foreach (Submesh submesh in mesh.Submeshes.Values)
                {
                    AddImportedSubmesh(geometry, mesh, submesh, importedVertices, isBack: false);

                    if (submesh.Material.DoubleSided)
                        AddImportedSubmesh(geometry, mesh, submesh, importedVertices, isBack: true);
                }
            }

            if (!geometry.SharpEdges)
                importedVertices.SmoothAcrossColors(firstVertex, _normals.SmoothedFaces);
        }
    }

    private void AddMergedStatic(StaticInstance instance, WadMesh mesh, AutoStaticMeshMergeEntry merge)
    {
        int firstVertex = Vertices.Count;
        Matrix4x4 rotation = instance.RotationMatrix;
        Matrix4x4 transform = instance.ScaleMatrix * rotation * Matrix4x4.CreateTranslation(instance.Position);

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
        {
            Vector3 position = MathC.HomogenousTransform(mesh.VertexPositions[i], transform);
            Vector3 normal = MathC.HomogenousTransform(mesh.VertexNormals[i], rotation);
            (float glow, float move) = MergedEffectsOf(mesh, merge, i);

            Vertices.Add(new TombEngineVertex
            {
                Position = LevelPositionOf(position),
                Color = MergedColorOf(instance, mesh, merge, i, position, normal),
                Normal = normal,
                Glow = glow,
                Move = move
            });
        }

        List<TombEnginePolygon> fronts = mesh.Polys.ConvertAll(polygon => AddMergedPolygon(polygon, firstVertex));

        for (int i = 0; i < fronts.Count; i++)
        {
            if (mesh.Polys[i].Texture.DoubleSided)
                AddMergedPolygon(mesh.Polys[i], firstVertex, fronts[i]);
        }
    }

    private Vector3 MergedColorOf(StaticInstance instance, WadMesh mesh, AutoStaticMeshMergeEntry merge, int index, Vector3 position, Vector3 normal)
    {
        bool hasShade = mesh.HasColors && !merge.ClearShades && !merge.InterpretShadesAsEffect;
        Vector3 shade = hasShade ? mesh.VertexColors[index] : Vector3.One;
        Vector3 ambientLight = merge.TintAsAmbient ? instance.Color : instance.Color * _room.Properties.AmbientLight;

        return LightAt(position, normal, forImportedGeometry: false, ambientLight * shade);
    }

    private static (float Glow, float Move) MergedEffectsOf(WadMesh mesh, AutoStaticMeshMergeEntry merge, int index)
    {
        if (merge.InterpretShadesAsEffect)
        {
            if (index >= mesh.VertexColors.Count)
                return (0.0f, 0.0f);

            float luma = mesh.VertexColors[index].GetLuma();

            return luma switch
            {
                < 0.5f => (0.0f, luma * 2.0f),
                < 1.0f => ((luma - 0.5f) * 2.0f, 0.0f),
                _ => (0.0f, 0.0f)
            };
        }

        if (!mesh.HasAttributes)
            return (0.0f, 0.0f);

        VertexAttributes attributes = mesh.VertexAttributes[index];
        return (Math.Max(attributes.Glow, 0) / 64.0f, Math.Max(attributes.Move, 0) / 64.0f);
    }

    // Adds a polygon of a merged static mesh, or its back when the front is given.
    private TombEnginePolygon AddMergedPolygon(WadPolygon polygon, int firstVertex, TombEnginePolygon? front = null)
    {
        TextureArea texture = polygon.Texture;
        texture.ClampToBounds();

        int[] vertices = polygon.IsTriangle
            ? [polygon.Index0 + firstVertex, polygon.Index1 + firstVertex, polygon.Index2 + firstVertex]
            : [polygon.Index0 + firstVertex, polygon.Index1 + firstVertex, polygon.Index2 + firstVertex, polygon.Index3 + firstVertex];

        if (front is not null)
            texture.Mirror(polygon.IsTriangle);

        BlendMode blendMode = _textures.BlendModeOf(texture);
        int material = _textures.MaterialOf(texture.Texture);

        return front is null
            ? AddFace(vertices, _textures.AddMerged(polygon, texture, blendMode), blendMode, material)
            : AddBackFace(front, vertices, _textures.AddMerged(BackOf(polygon, vertices), texture, blendMode), blendMode, material);
    }

    // The back of a polygon needs another texture info than its front, so it stands for itself with its corners in the room.
    private static WadPolygon BackOf(WadPolygon polygon, int[] vertices)
    {
        polygon.Index0 = vertices[^1];
        polygon.Index1 = vertices[^2];
        polygon.Index2 = vertices[^3];

        if (!polygon.IsTriangle)
            polygon.Index3 = vertices[0];

        return polygon;
    }

    private void AddImportedSubmesh(ImportedGeometryInstance geometry, ImportedGeometryMesh mesh, Submesh submesh,
        TombEngineImportedGeometryVertices importedVertices, bool isBack)
    {
        Matrix4x4 rotation = geometry.RotationMatrix;
        Matrix4x4 transform = rotation * Matrix4x4.CreateScale(geometry.Scale) * Matrix4x4.CreateTranslation(geometry.Position);

        for (int i = 0; i < submesh.Indices.Count; i += 3)
        {
            int[] vertices = new int[3];

            for (int corner = 0; corner < 3; corner++)
            {
                TombEngineVertex vertex = ImportedVertexOf(geometry, mesh.Vertices[submesh.Indices[i + corner]], transform, rotation, isBack);
                vertices[corner] = geometry.SharpEdges ? importedVertices.Add(vertex) : importedVertices.GetOrAdd(vertex, mesh.HasFileNormals);
            }

            // A face whose corners are joined shows nothing.
            if (vertices.Distinct().Count() < 3)
                continue;

            if (submesh.Material.Texture is null)
                throw new InvalidOperationException($"Imported geometry '{geometry.Model.Info.Name}' has a material without a texture.");

            AddImportedFace(geometry, vertices, ImportedGeometryTexture.Of(geometry, mesh, submesh, i, _settings.Engine.LimitOf(Limit.TexPageSize)), isBack);
        }
    }

    private TombEngineVertex ImportedVertexOf(ImportedGeometryInstance geometry, ImportedGeometryVertex vertex, Matrix4x4 transform, Matrix4x4 rotation, bool isBack)
    {
        // The model can be a room that was exported before. Its corners must lie exactly on those of the portals, or the light is not matched there.
        Vector3 position = MathC.HomogenousTransform(MathC.Round(vertex.Position), transform);
        Vector3 normal = Vector3.Normalize(MathC.HomogenousTransform(vertex.Normal, rotation));

        if (isBack)
            normal = -normal;

        return new TombEngineVertex
        {
            Position = LevelPositionOf(position),
            Normal = normal,
            DoubleSided = isBack,
            Color = ImportedColorOf(geometry, vertex.Color, position, normal)
        };
    }

    private Vector3 ImportedColorOf(ImportedGeometryInstance geometry, Vector3 vertexColor, Vector3 position, Vector3 normal)
    {
        Vector3 ambientLight = _room.Properties.AmbientLight * geometry.Color;

        return geometry.LightingModel switch
        {
            ImportedGeometryLightingModel.VertexColors => LevelCompilerTombEngine.NormalizeColorRange(vertexColor * geometry.Color),
            ImportedGeometryLightingModel.CalculateFromLightsInRoom => LightAt(position, normal, forImportedGeometry: true, ambientLight),
            ImportedGeometryLightingModel.TintAsAmbient => LevelCompilerTombEngine.NormalizeColorRange(geometry.Color),
            _ => LevelCompilerTombEngine.NormalizeColorRange(ambientLight)
        };
    }

    private void AddImportedFace(ImportedGeometryInstance geometry, int[] vertices, TextureArea texture, bool isBack)
    {
        BlendMode blendMode = _textures.BlendModeOf(texture);
        int material = _textures.MaterialOf(texture.Texture);

        if (blendMode == BlendMode.AlphaBlend && geometry.UseAlphaTestInsteadOfAlphaBlend)
            blendMode = BlendMode.AlphaTest;

        // The back has vertices of its own, so its normals come from its own faces.
        if (isBack)
        {
            Array.Reverse(vertices);
            texture.Mirror(true);
        }

        AddFace(vertices, _textures.Add(texture, isTriangle: true, blendMode), blendMode, material);
    }

    private Vector3 LevelPositionOf(Vector3 position)
        => new(position.X, -(position.Y + _room.WorldPos.Y), position.Z);

    private Vector3 LightAt(Vector3 position, Vector3 normal, bool forImportedGeometry, Vector3 ambientColor)
        => LevelCompilerTombEngine.NormalizeColorRange(MergedGeometryLight.Sum(_room, position, normal, forImportedGeometry, ambientColor * 128)) * (1.0f / 128.0f);

    // Adds a face that counts for the normals of its vertices.
    private TombEnginePolygon AddFace(int[] vertices, FaceTexture texture, BlendMode blendMode, int material)
    {
        TombEnginePolygon polygon = PolygonOf(vertices, texture, blendMode, material);
        Polygons.Add(polygon);

        foreach (int index in vertices)
            Vertices[index].NormalHelpers.Add(new NormalHelper(polygon));

        return polygon;
    }

    // Adds the back of a face, with the vertices of its front. It does not count for their normals: it would cancel the front out.
    private TombEnginePolygon AddBackFace(TombEnginePolygon front, int[] frontVertices, FaceTexture texture, BlendMode blendMode, int material)
    {
        TombEnginePolygon back = PolygonOf([.. Enumerable.Reverse(frontVertices)], texture, blendMode, material);

        Polygons.Add(back);
        _normals.AddBackFace(front, back);

        return back;
    }

    private TombEnginePolygon PolygonOf(int[] vertices, FaceTexture texture, BlendMode blendMode, int material)
        => vertices.Length == 3
            ? texture.CreateTombEnginePolygon3(vertices, blendMode, material, Vertices)
            : texture.CreateTombEnginePolygon4(vertices, blendMode, material, Vertices);
}
