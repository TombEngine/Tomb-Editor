#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>Adds the vertices of an imported geometry to the vertices of its room in the classic level formats.</summary>
internal static class ImportedGeometryVertices
{
    /// <summary>
    /// Gets a vertex of the room at the same place, or adds the new one. The importer splits a model by its materials, so the corners of its faces come with a vertex each; joining
    /// them closes the model again. The corners of a geometry with sharp edges stay apart, and so do corners whose vertex colors differ in the file.
    /// </summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <param name="vertex">The vertex, with its light.</param>
    /// <param name="roomVertices">The vertices of the room.</param>
    /// <returns>The index of the vertex in the room.</returns>
    public static int GetOrAdd(ImportedGeometryInstance geometry, tr_room_vertex vertex, List<tr_room_vertex> roomVertices)
    {
        if (!geometry.SharpEdges)
        {
            // The light of the other lighting models comes from the room or from the geometry, not from the corner. Light that is calculated differs where the normals do, which is
            // what the sharp edges option is for.
            bool keepsColors = geometry.LightingModel == ImportedGeometryLightingModel.VertexColors;

            int existingIndex = roomVertices.FindIndex(existing => existing.Position == vertex.Position && existing.Color == vertex.Color
                && (!keepsColors || (existing.Lighting1 == vertex.Lighting1 && existing.Lighting2 == vertex.Lighting2)));

            if (existingIndex >= 0)
                return existingIndex;
        }

        roomVertices.Add(vertex);
        return roomVertices.Count - 1;
    }
}
