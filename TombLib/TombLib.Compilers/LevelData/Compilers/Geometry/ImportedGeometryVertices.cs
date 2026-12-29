#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>Adds the vertices of the imported geometry of a room to the vertices of that room in the classic level formats.</summary>
/// <param name="roomVertices">The vertices of the room. Others can add to them in between, but what is there stays.</param>
internal sealed class ImportedGeometryVertices(List<tr_room_vertex> roomVertices)
{
    // A room and its imported geometry can have tens of thousands of vertices.
    private readonly VertexPlaces<tr_vertex> _places = new();

    /// <summary>
    /// Gets a vertex of the room at the same place, or adds the new one. The importer splits a model by its materials, so the corners of its faces come with a vertex each; joining
    /// them closes the model again. The corners of a geometry with sharp edges stay apart, and so do corners whose vertex colors differ in the file.
    /// </summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <param name="vertex">The vertex, with its light.</param>
    /// <returns>The index of the vertex in the room.</returns>
    public int GetOrAdd(ImportedGeometryInstance geometry, tr_room_vertex vertex)
    {
        if (!geometry.SharpEdges)
        {
            // The light of the other lighting models comes from the room or from the geometry, not from the corner. Light that is calculated differs where the normals do, which is
            // what the sharp edges option is for.
            bool keepsColors = geometry.LightingModel == ImportedGeometryLightingModel.VertexColors;

            while (_places.Count < roomVertices.Count)
                _places.Add(roomVertices[_places.Count].Position);

            for (int i = _places.GetFirst(vertex.Position); i != VertexPlaces<tr_vertex>.None; i = _places.GetNext(i))
            {
                tr_room_vertex existing = roomVertices[i];

                if (existing.Color == vertex.Color && (!keepsColors || (existing.Lighting1 == vertex.Lighting1 && existing.Lighting2 == vertex.Lighting2)))
                    return i;
            }
        }

        roomVertices.Add(vertex);
        return roomVertices.Count - 1;
    }
}
