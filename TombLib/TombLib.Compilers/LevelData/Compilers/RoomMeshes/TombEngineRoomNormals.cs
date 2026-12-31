#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.RoomMeshes;

/// <summary>
/// Gives the corners of the faces of all rooms of a level their normals, tangents and binormals in the TombEngine level format. The normal of a vertex is the
/// average of the faces that share it, and at a portal also of the faces of the rooms behind it.
/// </summary>
internal sealed class TombEngineRoomNormals
{
    // The cosine of about 95 degrees. Faces at a portal with a larger angle between them keep an edge.
    private const float SmoothedPortalCosine = -0.1f;

    // The faces with a texture on both sides, each with its back.
    private readonly List<(TombEnginePolygon Front, TombEnginePolygon Back)> _backFaces = [];

    // The faces that extensions added, each with the vertices of its room.
    private readonly List<(TombEnginePolygon Polygon, IReadOnlyList<TombEngineVertex> Vertices, bool IsFlat)> _addedFaces = [];

    /// <summary>
    /// Gets the faces that the normal of a vertex is averaged over, for the vertices where they are more than the faces that share it. They are filled while
    /// the rooms are built.
    /// </summary>
    public Dictionary<TombEngineVertex, List<NormalHelper>> SmoothedFaces { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Adds the back of a face, which has the same vertices. It takes its normals from the front, because the normals of its vertices are those of one side
    /// only.
    /// </summary>
    /// <param name="front">The face.</param>
    /// <param name="back">Its back.</param>
    public void AddBackFace(TombEnginePolygon front, TombEnginePolygon back)
        => _backFaces.Add((front, back));

    /// <summary>Adds a face that an extension added.</summary>
    /// <param name="polygon">The face.</param>
    /// <param name="vertices">The vertices of its room.</param>
    /// <param name="isFlat">
    /// Whether all its corners have the normal of the face, also where other faces share its vertices. The vertices must not have such a face in their lists.
    /// </param>
    public void AddAddedFace(TombEnginePolygon polygon, IReadOnlyList<TombEngineVertex> vertices, bool isFlat)
        => _addedFaces.Add((polygon, vertices, isFlat));

    /// <summary>Gives the corners of the faces their normals, tangents and binormals. The faces must have their texture coordinates.</summary>
    /// <param name="rooms">The rooms of the level.</param>
    public void Assign(IReadOnlyCollection<TombEngineRoom> rooms)
    {
        foreach (TombEngineRoom room in rooms)
            SetTangents(room);

        foreach ((TombEnginePolygon polygon, IReadOnlyList<TombEngineVertex> vertices, bool isFlat) in _addedFaces)
        {
            SetTangentOfAdded(polygon, vertices);

            if (isFlat)
                AssignFlat(polygon);
        }

        foreach (TombEngineRoom room in rooms)
            AssignInside(room);

        foreach (List<Corner> corners in CornersAtPortals(rooms))
        {
            foreach (List<Corner> cluster in ClustersOf(corners))
                AssignAtPortal(cluster);
        }

        foreach ((TombEnginePolygon front, TombEnginePolygon back) in _backFaces)
            AssignBack(front, back);
    }

    private static void SetTangents(TombEngineRoom room)
    {
        foreach (NormalHelper helper in room.Vertices.SelectMany(vertex => vertex.NormalHelpers))
            SetTangent(helper.Polygon, room.Vertices);
    }

    private static void SetTangent(TombEnginePolygon polygon, IReadOnlyList<TombEngineVertex> vertices)
    {
        Vector3 origin = vertices[polygon.Indices[0]].Position;
        Vector3 edge1 = vertices[polygon.Indices[1]].Position - origin;
        Vector3 edge2 = vertices[polygon.Indices[2]].Position - origin;

        Vector2 uv1 = polygon.TextureCoordinates[1] - polygon.TextureCoordinates[0];
        Vector2 uv2 = polygon.TextureCoordinates[2] - polygon.TextureCoordinates[0];

        float r = 1.0f / ((uv1.X * uv2.Y) - (uv1.Y * uv2.X));
        polygon.Tangent = Vector3.Normalize(((edge1 * uv2.Y) - (edge2 * uv1.Y)) * r);
        polygon.Binormal = Vector3.Cross(polygon.Normal, polygon.Tangent);
    }

    // The side of a bump can show a line of the texture of its sector, which has no direction. The first edge is one then.
    private static void SetTangentOfAdded(TombEnginePolygon polygon, IReadOnlyList<TombEngineVertex> vertices)
    {
        SetTangent(polygon, vertices);

        if (!HasNaN(polygon.Tangent))
            return;

        polygon.Tangent = Vector3.Normalize(vertices[polygon.Indices[1]].Position - vertices[polygon.Indices[0]].Position);
        polygon.Binormal = Vector3.Cross(polygon.Normal, polygon.Tangent);
    }

    private void AssignInside(TombEngineRoom room)
    {
        for (int i = 0; i < room.Vertices.Count; i++)
        {
            TombEngineVertex vertex = room.Vertices[i];

            if (vertex.IsOnPortal || vertex.NormalHelpers.Count == 0)
                continue;

            Vector3 normal = AverageOf(SmoothedFaces.GetValueOrDefault(vertex, vertex.NormalHelpers));

            foreach (NormalHelper helper in vertex.NormalHelpers)
                SetCorner(new Corner(i, helper.Polygon), normal);
        }
    }

    private static Vector3 AverageOf(List<NormalHelper> faces)
    {
        Vector3 sum = Vector3.Zero;

        foreach (NormalHelper face in faces)
            sum += face.Polygon.Normal;

        Vector3 normal = -Vector3.Normalize(sum);

        if (!HasNaN(normal))
            return normal;

        // The faces cancel each other out, as the two sides of a thin wall do. Turning them all to the side of the first one leaves a direction.
        Vector3 reference = faces[0].Polygon.Normal;
        sum = Vector3.Zero;

        foreach (NormalHelper face in faces)
            sum += Vector3.Dot(reference, face.Polygon.Normal) < 0.0f ? -face.Polygon.Normal : face.Polygon.Normal;

        return -Vector3.Normalize(sum);
    }

    // The corners of the faces at each place in the level where a vertex lies on a portal.
    private static IEnumerable<List<Corner>> CornersAtPortals(IEnumerable<TombEngineRoom> rooms)
    {
        var cornersByPlace = new Dictionary<Vector3, List<Corner>>();

        foreach (TombEngineRoom room in rooms)
        {
            var roomPosition = new Vector3(room.Info.X, 0.0f, room.Info.Z);

            for (int i = 0; i < room.Vertices.Count; i++)
            {
                TombEngineVertex vertex = room.Vertices[i];

                if (!vertex.IsOnPortal)
                    continue;

                Vector3 place = roomPosition + vertex.Position;

                if (!cornersByPlace.TryGetValue(place, out List<Corner>? corners))
                    cornersByPlace.Add(place, corners = []);

                foreach (NormalHelper helper in vertex.NormalHelpers)
                    corners.Add(new Corner(i, helper.Polygon));
            }
        }

        return cornersByPlace.Values;
    }

    // Splits corners into groups whose faces look roughly the same way as the first face of the group.
    private static List<List<Corner>> ClustersOf(List<Corner> corners)
    {
        var clusters = new List<List<Corner>>();

        foreach (Corner corner in corners)
        {
            Vector3 normal = Vector3.Normalize(corner.Polygon.Normal);
            List<Corner>? cluster = clusters.Find(other => Vector3.Dot(normal, Vector3.Normalize(other[0].Polygon.Normal)) >= SmoothedPortalCosine);

            if (cluster is null)
                clusters.Add([corner]);
            else
                cluster.Add(corner);
        }

        return clusters;
    }

    private static void AssignAtPortal(List<Corner> cluster)
    {
        Vector3 sum = Vector3.Zero;

        foreach (Corner corner in cluster)
            sum += Vector3.Normalize(corner.Polygon.Normal);

        Vector3 normal = -Vector3.Normalize(sum / cluster.Count);

        if (HasNaN(normal))
            normal = -Vector3.Normalize(cluster[0].Polygon.Normal);

        foreach (Corner corner in cluster)
            SetCorner(corner, normal);
    }

    private static void AssignFlat(TombEnginePolygon polygon)
    {
        foreach (int vertex in polygon.Indices)
            SetCorner(new Corner(vertex, polygon), -polygon.Normal);
    }

    // Turns the normals of a face around for its back. The texture lies on the same place of both, so its directions are the same.
    private static void AssignBack(TombEnginePolygon front, TombEnginePolygon back)
    {
        back.Tangent = front.Tangent;
        back.Binormal = front.Binormal;

        for (int i = 0; i < back.Indices.Count; i++)
        {
            int frontCorner = front.Indices.IndexOf(back.Indices[i]);

            back.Normals[i] = -front.Normals[frontCorner];
            back.Tangents[i] = front.Tangents[frontCorner];
            back.Binormals[i] = front.Binormals[frontCorner];
        }
    }

    private static void SetCorner(Corner corner, Vector3 normal)
    {
        TombEnginePolygon polygon = corner.Polygon;
        int index = polygon.Indices.IndexOf(corner.Vertex);

        polygon.Normals[index] = normal;
        polygon.Tangents[index] = polygon.Tangent;
        polygon.Binormals[index] = polygon.Binormal;
    }

    private static bool HasNaN(Vector3 vector)
        => float.IsNaN(vector.X) || float.IsNaN(vector.Y) || float.IsNaN(vector.Z);

    /// <summary>A corner of a face.</summary>
    /// <param name="Vertex">The number of its vertex in the room of the face.</param>
    /// <param name="Polygon">The face.</param>
    private readonly record struct Corner(int Vertex, TombEnginePolygon Polygon);
}
