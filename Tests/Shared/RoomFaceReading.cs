using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TestSupport;

/// <summary>Reads the face list of a room for tests of sectors.</summary>
internal static class RoomFaceReading
{
    /// <summary>Gets the sector and the face of the sector that a face is.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The sector and its face.</returns>
    /// <exception cref="InvalidOperationException">The face belongs to no sector.</exception>
    public static SectorFaceIdentity SectorFace(this RoomFace face)
        => face.Id.TryGetSector(out SectorFaceIdentity sectorFace) ? sectorFace : throw new InvalidOperationException($"{face.Id} belongs to no sector.");

    /// <summary>Gets the faces of the sectors in their order.</summary>
    /// <param name="faces">The faces of a room.</param>
    /// <returns>The sectors and their faces.</returns>
    public static IEnumerable<SectorFaceIdentity> SectorFaces(this RoomFaces faces)
        => faces.SortedFaces.Select(SectorFace);

    /// <summary>Gets the positions of the vertices of a face, three for each of its triangles.</summary>
    /// <param name="faces">The faces of a room.</param>
    /// <param name="id">The name of the face.</param>
    /// <returns>The positions.</returns>
    /// <exception cref="InvalidOperationException">The room does not have the face.</exception>
    public static Vector3[] PositionsOf(this RoomFaces faces, FaceId id)
        => faces.TryGet(id, out RoomFace face)
            ? [.. Enumerable.Range(face.FirstVertex, face.VertexCount).Select(vertex => faces.Positions[vertex])]
            : throw new InvalidOperationException($"The room does not have the face {id}.");

    /// <summary>Gets the texture of every triangle, in the order of the vertices.</summary>
    /// <param name="faces">The faces of a room.</param>
    /// <returns>The textures.</returns>
    public static TextureArea[] TriangleTextures(this RoomFaces faces)
        => [.. faces.GetTriangles().Select(triangle => faces.TextureOfTriangle(triangle.Face, triangle.FirstVertex))];
}
