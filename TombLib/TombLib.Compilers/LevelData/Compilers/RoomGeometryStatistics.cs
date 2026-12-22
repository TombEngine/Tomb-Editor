#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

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

        // Add room's own geometry

        foreach (RoomGeometryFace face in RoomGeometryFaces.Written(room, GetMaxTexCoordSpan(room.Level), reporter: null))
        {
            var copyFace = room.Level.Settings.GameVersion.Native() <= TRVersion.Game.TR2 && face.Texture.DoubleSided;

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

            faces += wadStatic.Mesh.Polys.Count;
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

                    // HACK: Find a vertex with same coordinates and merge with it.
                    // This is needed to overcome disjointed vertices bug buried deep in geometry importer AND assimp's own
                    // strange behavior which splits imported geometry based on materials.
                    // We still preserve sharp edges if explicitly specified by flag though.

                    int existingIndex;
                    if (geometry.SharpEdges)
                    {
                        existingIndex = roomVertices.Count;
                        roomVertices.Add(trVertex);
                    }
                    else
                    {
                        existingIndex = roomVertices.IndexOf(v => v.Position == trVertex.Position && v.Color == trVertex.Color);
                        if (existingIndex == -1)
                        {
                            existingIndex = roomVertices.Count;
                            roomVertices.Add(trVertex);
                        }
                    }

                    indexList.Add(existingIndex);
                    currentMeshIndexCount++;
                }

                foreach (var submesh in mesh.Submeshes)
                {
                    for (int j = 0; j < submesh.Value.Indices.Count; j += 3)
                    {
                        ushort index0 = (ushort)(indexList[j + baseIndex + 0]);
                        ushort index1 = (ushort)(indexList[j + baseIndex + 1]);
                        ushort index2 = (ushort)(indexList[j + baseIndex + 2]);

                        var doubleSided = room.Level.Settings.GameVersion.Native() > TRVersion.Game.TR2 && submesh.Key.DoubleSided;
                        var copyFace = room.Level.Settings.GameVersion.Native() <= TRVersion.Game.TR2 && submesh.Key.DoubleSided;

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
        => level?.IsTombEngine == true ? TombEngineRoomGeometryRules.Instance.MaxTexCoordSpan : ClassicRoomGeometryRules.Instance.MaxTexCoordSpan;
}
