#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.RoomMeshes;

/// <summary>
/// The vertices and the faces of a room in the classic level formats: those of its own geometry, of the static meshes merged into it and of its imported
/// geometry. A face with a texture on both sides is two faces where the engine draws one side only.
/// </summary>
internal sealed class ClassicRoomMesh
{
    // The numbers of the vertices, the quads and the triangles of a room have 16 bits in the level files.
    private const int MaxCount = ushort.MaxValue;

    private readonly Room _room;
    private readonly LevelSettings _settings;
    private readonly EngineSpec _fileEngine;
    private readonly ClassicFileFormat _format;
    private readonly TexInfoManager _textures;
    private readonly IProgressReporter _progressReporter;
    private readonly RoomVertexMerger<tr_room_vertex> _merger;
    private readonly AddedVertexMerger<tr_room_vertex> _addedMerger;

    /// <summary>Initializes a new instance of the <see cref="ClassicRoomMesh"/> class, without vertices and faces.</summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="textures">Receives the textures of the faces.</param>
    /// <param name="progressReporter">Receives the warnings.</param>
    public ClassicRoomMesh(Room room, TexInfoManager textures, IProgressReporter progressReporter)
    {
        _room = room;
        _settings = room.Level.Settings;
        _fileEngine = _settings.Engine.LevelFileEngine;
        _format = ClassicFileFormat.Of(_settings.GameVersion);
        _textures = textures;
        _progressReporter = progressReporter;
        _merger = new RoomVertexMerger<tr_room_vertex>(room, Vertices, ClassicRoomGeometryRules.Instance);
        _addedMerger = new AddedVertexMerger<tr_room_vertex>(room, Vertices, ClassicRoomGeometryRules.Instance, _merger);
    }

    /// <summary>Gets the vertices.</summary>
    public List<tr_room_vertex> Vertices { get; } = [];

    /// <summary>Gets the quads.</summary>
    public List<tr_face4> Quads { get; } = [];

    /// <summary>Gets the triangles.</summary>
    public List<tr_face3> Triangles { get; } = [];

    /// <summary>Adds the faces of the sectors.</summary>
    public void AddOwnFaces()
    {
        foreach (WrittenRoomFace face in RoomGeometryFaces.Written(_room, _settings.Engine.Textures.MaxFaceSpan, _progressReporter))
            AddOwnFace(face);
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
        var importedVertices = new ImportedGeometryVertices(Vertices);

        foreach (ImportedGeometryInstance geometry in _room.Objects.OfType<ImportedGeometryInstance>())
        {
            if (geometry.Model?.LoadedModel is not { } model)
                continue;

            foreach (ImportedGeometryMesh mesh in model.Meshes)
                AddImportedMesh(geometry, mesh, importedVertices);
        }
    }

    /// <summary>
    /// Adds the faces that extensions added to the sectors. They come last, so when a room has more vertices or faces than the level file can count, only some groups of them are missing, and the faces of the sectors
    /// that they cover are written instead. The file stays whole, and nothing else of the room is lost.
    /// </summary>
    /// <param name="laterVertices">The number of vertices that the room gets afterwards.</param>
    public void AddAddedFaces(int laterVertices)
    {
        IReadOnlyList<WrittenAddedGroup> groups = RoomGeometryFaces.WrittenGroups(_room, _settings.Engine.Textures.MaxFaceSpan, ClassicRoomGeometryRules.Instance, _progressReporter);
        var covered = new CoveredFaces(groups);
        int leftOut = 0;

        foreach (WrittenAddedGroup group in groups.Where(static group => group.HasPlaces))
        {
            AddedVertex<tr_room_vertex>[][] vertices = [.. group.Faces.Select(face => _addedMerger.CreateVertices(face))];

            if (HasRoomFor(group, vertices, covered.CountLeftAfter(group), laterVertices))
            {
                AddAddedGroup(group, vertices);
                covered.Write(group);
            }
            else
            {
                leftOut += group.Faces.Count;
            }
        }

        foreach (RoomFace face in covered.Left)
        {
            if (RoomGeometryFaces.Find(_room, face, _settings.Engine.Textures.MaxFaceSpan, _progressReporter) is { } written)
                AddOwnFace(written);
        }

        if (leftOut > 0)
            _progressReporter.ReportWarn("Room '" + _room.Name + "' has more vertices or faces than the level file can hold. " + leftOut + " of the faces that extensions added to it were left out.");
    }

    /// <summary>Gets how the vertices of the added faces get their light where rooms meet. The room must have all its vertices.</summary>
    /// <returns>The light, or <see langword="null"/> when no vertex needs it.</returns>
    public AddedVertexLight<tr_room_vertex>? CreateAddedLight()
        => _addedMerger.CreateLight();

    // Each face of a sector that no group covers so far can come afterwards. With a texture on both sides it is two.
    private bool HasRoomFor(WrittenAddedGroup group, AddedVertex<tr_room_vertex>[][] vertices, int laterFaces, int laterVertices)
    {
        int faces = 2 * (group.Faces.Count + laterFaces);

        return Quads.Count + faces <= MaxCount && Triangles.Count + faces <= MaxCount && Vertices.Count + _addedMerger.CountNew(vertices) + (4 * laterFaces) + laterVertices <= MaxCount;
    }

    private void AddAddedGroup(WrittenAddedGroup group, AddedVertex<tr_room_vertex>[][] vertices)
    {
        foreach ((WrittenAddedFace face, AddedVertex<tr_room_vertex>[] corners) in group.Faces.Zip(vertices))
        {
            ushort[] indices = Array.ConvertAll(_addedMerger.GetOrAdd(corners), static vertex => (ushort)vertex);

            if (_format.HasColorInRoomVertices)
            {
                for (int i = 0; i < indices.Length; i++)
                    SetNormal(indices[i], face.NormalOf(i));
            }

            AddFace(indices, face.FrontTexture, face.BackTexture);
        }
    }

    private void AddOwnFace(WrittenRoomFace face)
    {
        ushort[] vertices = Array.ConvertAll(_merger.GetOrAdd(face.Face), static vertex => (ushort)vertex);

        if (_format.HasColorInRoomVertices)
            SetNormal(face.Face, vertices);

        AddFace(vertices, face.FrontTexture, face.BackTexture);
    }

    // TR5 keeps a normal per vertex: the normal of the first triangle of the last face that uses the vertex.
    private void SetNormal(in RoomFace face, ushort[] vertices)
    {
        IReadOnlyList<Vector3> positions = _room.Drawn.Positions;
        Vector3 origin = positions[face.FirstVertex];
        Vector3 normal = Vector3.Normalize(Vector3.Cross(positions[face.FirstVertex + 1] - origin, positions[face.FirstVertex + 2] - origin));

        foreach (ushort index in vertices)
            SetNormal(index, normal);
    }

    private void SetNormal(ushort index, Vector3 normal)
    {
        tr_room_vertex vertex = Vertices[index];
        vertex.Normal = normal;
        Vertices[index] = vertex;
    }

    private void AddMergedStatic(StaticInstance instance, WadMesh mesh, AutoStaticMeshMergeEntry merge)
    {
        int firstVertex = Vertices.Count;

        Matrix4x4 rotation = instance.RotationMatrix;
        Matrix4x4 transform = rotation * Matrix4x4.CreateTranslation(instance.Position);

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
        {
            Vector3 position = MathC.HomogenousTransform(mesh.VertexPositions[i], transform);
            Vector3 normal = Vector3.Normalize(MathC.HomogenousTransform(mesh.VertexNormals[i], rotation));

            float shade = ObjectLight.ShadeOfClassicStatic(mesh, i, merge, _fileEngine.Rooms.HasVertexEffects);

            Vertices.Add(VertexOf(position, ObjectLight.OfClassicStatic(_room, instance, merge, shade, position, normal), MergedAttributesOf(mesh, merge, i)));
        }

        foreach (WadPolygon polygon in mesh.Polys)
        {
            ushort[] vertices =
            [
                (ushort)(polygon.Index0 + firstVertex),
                (ushort)(polygon.Index1 + firstVertex),
                (ushort)(polygon.Index2 + firstVertex),
                (ushort)(polygon.Index3 + firstVertex)
            ];

            // A polygon with fewer than three corners shows nothing.
            if (vertices.Distinct().Count() < 3)
                continue;

            TextureArea texture = polygon.Texture;
            texture.ClampToBounds();

            AddFace(polygon.IsTriangle ? vertices[..3] : vertices, texture);
        }
    }

    // The effect of a vertex of a merged static mesh. The classic engines have no strength for each vertex, so any strength is the whole effect.
    private ushort MergedAttributesOf(WadMesh mesh, AutoStaticMeshMergeEntry merge, int index)
    {
        if (ShadesAreEffects(merge))
        {
            if (index >= mesh.VertexColors.Count)
                return 0;

            return mesh.VertexColors[index].GetLuma() switch
            {
                < 0.5f => ClassicVertexEffects.Movement,
                < 1.0f => ClassicVertexEffects.Glow,
                _ => 0
            };
        }

        if (!_fileEngine.Rooms.HasVertexEffects || !mesh.HasAttributes)
            return 0;

        VertexAttributes attributes = mesh.VertexAttributes[index];
        ushort effects = 0;

        if (attributes.Move > 0)
            effects |= ClassicVertexEffects.Movement;

        if (attributes.Glow > 0)
            effects |= ClassicVertexEffects.Glow;

        return effects;
    }

    private bool ShadesAreEffects(AutoStaticMeshMergeEntry merge)
        => merge.InterpretShadesAsEffect && _fileEngine.Rooms.HasVertexEffects;

    private void AddImportedMesh(ImportedGeometryInstance geometry, ImportedGeometryMesh mesh, ImportedGeometryVertices importedVertices)
    {
        Matrix4x4 rotation = geometry.RotationMatrix;
        Matrix4x4 transform = rotation * Matrix4x4.CreateScale(geometry.Scale) * Matrix4x4.CreateTranslation(geometry.Position);
        var roomVertices = new List<int>(mesh.Vertices.Count);

        foreach (ImportedGeometryVertex vertex in mesh.Vertices)
        {
            // The model can be a room that was exported before. Its corners must lie exactly on those of the portals, or the light is not matched there.
            Vector3 position = MathC.HomogenousTransform(MathC.Round(vertex.Position), transform);
            Vector3 normal = Vector3.Normalize(MathC.HomogenousTransform(vertex.Normal, rotation));
            tr_room_vertex roomVertex = VertexOf(position, ObjectLight.OfImported(_room, geometry, vertex.Color, position, normal), attributes: 0);

            roomVertices.Add(importedVertices.GetOrAdd(geometry, roomVertex));
        }

        // The importer writes a vertex for each corner, in the order of the faces of all submeshes.
        int corner = 0;
        int pageSize = _settings.Engine.LimitOf(Limit.TexPageSize);

        foreach (Submesh submesh in mesh.Submeshes.Values)
        {
            for (int i = 0; i < submesh.Indices.Count; i += 3, corner += 3)
            {
                ushort[] vertices = [(ushort)roomVertices[corner], (ushort)roomVertices[corner + 1], (ushort)roomVertices[corner + 2]];

                // A face whose corners are joined shows nothing.
                if (vertices.Distinct().Count() < 3)
                    continue;

                AddFace(vertices, ImportedGeometryTexture.Of(geometry, mesh, submesh, i, pageSize));
            }
        }
    }

    private tr_room_vertex VertexOf(Vector3 position, Vector3 color, ushort attributes)
    {
        (ushort lighting1, ushort lighting2) = LevelCompilerClassicTR.PackLightColor(color, _settings);

        return new tr_room_vertex
        {
            Position = new tr_vertex((short)position.X, (short)-(position.Y + _room.WorldPos.Y), (short)position.Z),
            Lighting1 = lighting1,
            Lighting2 = lighting2,
            Attributes = attributes
        };
    }

    private void AddFace(ushort[] vertices, TextureArea texture)
    {
        TextureArea backTexture = texture;
        backTexture.Mirror(vertices.Length == 3);

        AddFace(vertices, texture, backTexture);
    }

    private void AddFace(ushort[] vertices, TextureArea texture, TextureArea backTexture)
    {
        bool drawsBothSides = _fileEngine.Textures.HasDoubleSidedFaces;
        AddSide(vertices, texture, texture.DoubleSided && drawsBothSides);

        if (texture.DoubleSided && !drawsBothSides)
            AddSide([.. Enumerable.Reverse(vertices)], backTexture, isDoubleSided: false);
    }

    private void AddSide(ushort[] vertices, TextureArea texture, bool isDoubleSided)
    {
        bool isTriangle = vertices.Length == 3;
        FaceTexture faceTexture = _textures.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: isTriangle));

        if (isTriangle)
            faceTexture.AddTriangle(vertices, isDoubleSided, 0, Quads, Triangles);
        else
            Quads.Add(faceTexture.CreateFace4(vertices, isDoubleSided, 0));
    }
}
