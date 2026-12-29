#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers;

/// <summary>Counts the vertices and faces that the classic level compiler would make of a room.</summary>
/// <remarks>
/// This is a simplified version of the room geometry generator of the level compiler, which only roughly counts vertices and faces without generating actual geometry. The count has two
/// steps, because the meshes in a room can be large: <see cref="Begin"/> reads everything of the room that an edit changes, on the thread that edits the level, and
/// <see cref="Count"/> goes through the meshes, which no edit changes, on any thread.
/// </remarks>
public sealed class RoomGeometryStatistics
{
    private readonly List<tr_room_vertex> _vertices = [];
    private readonly ImportedGeometryVertices _importedVertices;
    private readonly List<WadMesh> _mergedMeshes = [];
    private readonly List<(ImportedGeometryInstance Instance, ImportedGeometry.Model Model)> _importedGeometry = [];
    private readonly List<AddedVertex<tr_room_vertex>[]> _addedFaces = [];
    private readonly RoomVertexMerger<tr_room_vertex> _merger;
    private readonly AddedVertexMerger<tr_room_vertex> _addedMerger;
    private readonly LevelSettings _settings;
    private readonly bool _hasFaceForEachSide;
    private readonly float _roomHeight;
    private int _faces;

    private RoomGeometryStatistics(Room room)
    {
        _settings = room.Level.Settings;
        _hasFaceForEachSide = _settings.Engine.Textures.HasFaceForEachSide;
        _roomHeight = room.WorldPos.Y;
        _merger = new RoomVertexMerger<tr_room_vertex>(room, _vertices, ClassicRoomGeometryRules.Instance);
        _addedMerger = new AddedVertexMerger<tr_room_vertex>(room, _vertices, ClassicRoomGeometryRules.Instance, _merger);
        _importedVertices = new ImportedGeometryVertices(_vertices);

        AddRoomFaces(room);
        FindMeshes(room);
    }

    /// <summary>Reads a room for a count of its vertices and faces.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The count, which reads nothing of the room any more.</returns>
    public static RoomGeometryStatistics Begin(Room room)
        => new(room);

    /// <summary>Goes through the meshes in it and gives the vertices and faces of all. It can be called once.</summary>
    /// <returns>The vertices and faces.</returns>
    public (int Vertices, int Faces) Count()
    {
        foreach (WadMesh mesh in _mergedMeshes)
            AddMergedMesh(mesh);

        foreach ((ImportedGeometryInstance instance, ImportedGeometry.Model model) in _importedGeometry)
            AddImportedGeometry(instance, model);

        foreach (AddedVertex<tr_room_vertex>[] face in _addedFaces)
            _addedMerger.GetOrAdd(face);

        return (_vertices.Count, _faces);
    }

    private void AddRoomFaces(Room room)
    {
        float maxSpan = GetMaxTexCoordSpan(room.Level);

        foreach (WrittenRoomFace face in RoomGeometryFaces.Written(room, maxSpan, reporter: null))
            AddRoomFace(face);

        if (room.Added is null)
            return;

        IReadOnlyList<WrittenAddedGroup> groups = RoomGeometryFaces.WrittenGroups(room, maxSpan, ClassicRoomGeometryRules.Instance, reporter: null);
        var covered = new CoveredFaces(groups);

        foreach (WrittenAddedGroup group in groups.Where(static group => group.HasPlaces))
        {
            covered.Write(group);

            // The compiler adds these faces after the meshes, whose vertices do not join theirs.
            foreach (WrittenAddedFace face in group.Faces)
            {
                _addedFaces.Add(_addedMerger.CreateVertices(face));
                _faces += _hasFaceForEachSide && face.FrontTexture.DoubleSided ? 2 : 1;
            }
        }

        foreach (RoomFace face in covered.Left)
        {
            if (RoomGeometryFaces.Find(room, face, maxSpan, reporter: null) is { } written)
                AddRoomFace(written);
        }
    }

    private void AddRoomFace(WrittenRoomFace face)
    {
        _merger.GetOrAdd(face.Face);
        _faces += _hasFaceForEachSide && face.Texture.DoubleSided ? 2 : 1;
    }

    private void FindMeshes(Room room)
    {
        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            switch (instance)
            {
                case StaticInstance staticMesh:
                    // Only a static mesh of the list of the merged ones is part of the room. Its wad can be deleted, or locked for a moment by another program that saves it.
                    if (_settings.AutoStaticMeshMerges.Exists(merge => merge.meshId == staticMesh.WadObjectId.TypeId)
                        && _settings.WadTryGetStatic(staticMesh.WadObjectId)?.Mesh is { } mesh)
                    {
                        _mergedMeshes.Add(mesh);
                    }

                    break;

                case ImportedGeometryInstance { Model.LoadedModel: { } model } geometry:
                    // An edit moves the object itself, but not its copy.
                    _importedGeometry.Add(((ImportedGeometryInstance)geometry.Clone(), model));
                    break;
            }
        }
    }

    private void AddMergedMesh(WadMesh mesh)
    {
        for (int j = 0; j < mesh.VertexPositions.Count; j++)
        {
            Vector3 position = mesh.VertexPositions[j];
            var trVertex = new tr_room_vertex
            {
                Position = new tr_vertex
                {
                    X = (short)position.X,
                    Y = (short)-(position.Y + _roomHeight),
                    Z = (short)position.Z
                }
            };
            _vertices.Add(trVertex);
        }

        foreach (WadPolygon poly in mesh.Polys)
        {
            // A polygon with fewer than three corners shows nothing, and the compilers of the classic engines leave it out.
            if (new[] { poly.Index0, poly.Index1, poly.Index2, poly.Index3 }.Distinct().Count() < 3)
                continue;

            _faces++;

            if (_hasFaceForEachSide && poly.Texture.DoubleSided)
                _faces++;
        }
    }

    private void AddImportedGeometry(ImportedGeometryInstance geometry, ImportedGeometry.Model model)
    {
        var worldTransform = geometry.RotationMatrix *
                                Matrix4x4.CreateScale(geometry.Scale) *
                                Matrix4x4.CreateTranslation(geometry.Position);
        var indexList = new List<int>();
        int baseIndex = 0;

        foreach (var mesh in model.Meshes)
        {
            int currentMeshIndexCount = 0;

            for (int j = 0; j < mesh.Vertices.Count; j++)
            {
                var vertex = mesh.Vertices[j];

                // Apply the transform to the vertex
                var position = MathC.HomogenousTransform(vertex.Position, worldTransform);
                var trVertex = new tr_room_vertex
                {
                    Position = new tr_vertex
                    {
                        X = (short)position.X,
                        Y = (short)-(position.Y + _roomHeight),
                        Z = (short)position.Z
                    },
                    Lighting1 = 0,
                    Lighting2 = 0,
                    Attributes = 0
                };

                if (geometry.LightingModel == ImportedGeometryLightingModel.VertexColors)
                    (trVertex.Lighting1, trVertex.Lighting2) = LevelCompilerClassicTR.PackLightColor(vertex.Color * geometry.Color, _settings);

                indexList.Add(_importedVertices.GetOrAdd(geometry, trVertex));
                currentMeshIndexCount++;
            }

            foreach (var submesh in mesh.Submeshes)
            {
                for (int j = 0; j < submesh.Value.Indices.Count; j += 3)
                {
                    ushort index0 = (ushort)(indexList[j + baseIndex + 0]);
                    ushort index1 = (ushort)(indexList[j + baseIndex + 1]);
                    ushort index2 = (ushort)(indexList[j + baseIndex + 2]);

                    var copyFace = _hasFaceForEachSide && submesh.Key.DoubleSided;

                    _faces++;

                    if (copyFace)
                        _faces++;
                }
            }
            baseIndex += currentMeshIndexCount;
        }
    }

    private static float GetMaxTexCoordSpan(Level? level)
        => level?.Settings.Engine.Textures.MaxFaceSpan ?? TextureRules.ClassicFaceSpan;
}
