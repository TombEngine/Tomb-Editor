#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers;

/// <summary>Counts the vertices and faces that the classic level compiler would make of a room.</summary>
public static class RoomGeometryStatistics
{
    // This is simplified version of level compiler's room geometry generator which only roughly counts
    // vertices and faces without generating actual geometry.

    public static void GetGeometryStatistics(this Room room, out int vertices, out int faces)
    {
        // Add room geometry

        var roomVertices = new List<tr_room_vertex>();
        var roomVertexMerger = new RoomVertexMerger<tr_room_vertex>(room, roomVertices, ClassicRoomGeometryRules.Instance);

        faces = 0;
        vertices = 0;

        bool hasFaceForEachSide = room.Level.Settings.Engine.Textures.HasFaceForEachSide;

        // Add room's own geometry

        foreach (RoomGeometryFace face in RoomGeometryFaces.Written(room, GetMaxTexCoordSpan(room.Level), reporter: null))
        {
            var copyFace = hasFaceForEachSide && face.Texture.DoubleSided;

            roomVertexMerger.GetOrAdd(face.Corner0, 0);
            roomVertexMerger.GetOrAdd(face.Corner1, 1);
            roomVertexMerger.GetOrAdd(face.Corner2, 2);

            if (face.Shape == FaceShape.Quad)
                roomVertexMerger.GetOrAdd(face.Corner3, 3);

            faces++;

            if (copyFace)
                faces++;
        }

        // Merged static meshes

        foreach (var staticMesh in room.Objects.OfType<StaticInstance>())
        {
            // Check if static Mesh is in the Auto Merge list
            var entry = room.Level.Settings.AutoStaticMeshMerges.Find((mergeEntry) =>
                mergeEntry.meshId == staticMesh.WadObjectId.TypeId);

            if (entry == null)
                continue;

            var wadStatic = room.Level.Settings.WadTryGetStatic(staticMesh.WadObjectId);

            // This null check prevents TE from crashing in case if user deleted a wad or legacy wad
            // is currently locked and saving by utils such as strpix.

            if (wadStatic == null || wadStatic.Mesh == null)
                continue;

            for (int j = 0; j < wadStatic.Mesh.VertexPositions.Count; j++)
            {
                Vector3 position = wadStatic.Mesh.VertexPositions[j];
                var trVertex = new tr_room_vertex
                {
                    Position = new tr_vertex
                    {
                        X = (short)position.X,
                        Y = (short)-(position.Y + room.WorldPos.Y),
                        Z = (short)position.Z
                    }
                };
                roomVertices.Add(trVertex);
            }

            foreach (WadPolygon poly in wadStatic.Mesh.Polys)
            {
                // A polygon with fewer than three corners shows nothing, and the compilers of the classic engines leave it out.
                if (new[] { poly.Index0, poly.Index1, poly.Index2, poly.Index3 }.Distinct().Count() < 3)
                    continue;

                faces++;

                if (hasFaceForEachSide && poly.Texture.DoubleSided)
                    faces++;
            }
        }

        // Add geometry imported objects

        foreach (var geometry in room.Objects.OfType<ImportedGeometryInstance>())
        {
            if (geometry.Model?.LoadedModel == null)
                continue;

            var meshes = geometry.Model.LoadedModel.Meshes;
            var worldTransform = geometry.RotationMatrix *
                                    Matrix4x4.CreateScale(geometry.Scale) *
                                    Matrix4x4.CreateTranslation(geometry.Position);
            var normalTransform = geometry.RotationMatrix;
            var indexList = new List<int>();
            int baseIndex = 0;

            foreach (var mesh in meshes)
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
                            Y = (short)-(position.Y + room.WorldPos.Y),
                            Z = (short)position.Z
                        },
                        Lighting1 = 0,
                        Lighting2 = 0,
                        Attributes = 0
                    };

                    if (geometry.LightingModel == ImportedGeometryLightingModel.VertexColors)
                        (trVertex.Lighting1, trVertex.Lighting2) = LevelCompilerClassicTR.PackLightColor(vertex.Color * geometry.Color, room.Level.Settings);

                    indexList.Add(ImportedGeometryVertices.GetOrAdd(geometry, trVertex, roomVertices));
                    currentMeshIndexCount++;
                }

                foreach (var submesh in mesh.Submeshes)
                {
                    for (int j = 0; j < submesh.Value.Indices.Count; j += 3)
                    {
                        ushort index0 = (ushort)(indexList[j + baseIndex + 0]);
                        ushort index1 = (ushort)(indexList[j + baseIndex + 1]);
                        ushort index2 = (ushort)(indexList[j + baseIndex + 2]);

                        var copyFace = hasFaceForEachSide && submesh.Key.DoubleSided;

                        faces++;

                        if (copyFace)
                            faces++;
                    }
                }
                baseIndex += currentMeshIndexCount;
            }
        }

        vertices = roomVertices.Count;
    }

    private static float GetMaxTexCoordSpan(Level? level)
        => level?.Settings.Engine.Textures.MaxFaceSpan ?? TextureRules.ClassicFaceSpan;
}
