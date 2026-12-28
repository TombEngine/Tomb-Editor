#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData;

/// <summary>A face in the face list of a room (<see cref="RoomFaces"/>).</summary>
/// <param name="Id">The name of the face.</param>
/// <param name="Shape">The shape of the face.</param>
/// <param name="Index">The place of the face in the order in which the faces were built.</param>
/// <param name="FirstVertex">The index of the first vertex of the triangles of the face.</param>
/// <param name="VertexCount">The number of vertices of the face, three for each of its triangles.</param>
public readonly record struct RoomFace(FaceId Id, FaceShape Shape, int Index, int FirstVertex, int VertexCount);
