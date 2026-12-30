#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// Finds the face of a room that a ray hits. In a large room it tests boxes around groups of faces first, which are made for the first pick after a build of the room.
/// </summary>
/// <param name="faces">The faces to pick from.</param>
public sealed class RoomPicker(RoomFaces faces)
{
    private const int FacesPerLeaf = 16;

    private PickBounds? _pickBounds;

    /// <summary>Finds the nearest face that a ray hits from the front, within the inclusive distance in room units.</summary>
    /// <param name="ray">The ray in the room.</param>
    /// <param name="maxDistance">The distance.</param>
    /// <param name="added">The added faces of the room when the faces that they cover are not hit, or <see langword="null"/>.</param>
    /// <returns>The hit, or <see langword="null"/> for none.</returns>
    public IntersectionInfo? RayIntersectsGeometry(Ray ray, float maxDistance = float.PositiveInfinity, AddedRoomFaces? added = null)
    {
        int count = faces.SortedFaces.Count;
        var result = new IntersectionInfo { Distance = maxDistance };

        if (count <= FacesPerLeaf)
            return PickFaces(ray, 0, count, added, ref result) ? result : null;

        PickBounds? bounds = _pickBounds;

        if (bounds is null || bounds.BuildCount != faces.BuildCount)
            _pickBounds = bounds = new PickBounds(faces.BuildCount, BuildPickBounds(count));

        return PickRange(ray, ray.Direction.Length(), bounds.Boxes, 1, 0, count, added, ref result) ? result : null;
    }

    // Sector ordering already groups neighboring faces. Keep it intact so shared edges
    // select the same face when two triangles are at exactly the same distance.
    private BoundingBox[] BuildPickBounds(int count)
    {
        int leaves = (int)BitOperations.RoundUpToPowerOf2((uint)((count + FacesPerLeaf - 1) / FacesPerLeaf));
        var bounds = new BoundingBox[2 * leaves];
        BuildRange(bounds, 1, 0, count);
        return bounds;
    }

    private void BuildRange(BoundingBox[] bounds, int node, int start, int end)
    {
        if (end - start > FacesPerLeaf)
        {
            int middle = (start + end) / 2;
            BuildRange(bounds, node * 2, start, middle);
            BuildRange(bounds, node * 2 + 1, middle, end);
            bounds[node] = bounds[node * 2].Union(bounds[node * 2 + 1]);
            return;
        }

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);

        foreach (ref readonly RoomFace face in faces.SortedFaceSpan[start..end])
        {
            foreach (Vector3 position in faces.PositionSpan.Slice(face.FirstVertex, face.VertexCount))
            {
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }
        }

        // Give flat surfaces and grazing rays some room for floating-point rounding.
        bounds[node] = new BoundingBox(min - Vector3.One, max + Vector3.One);
    }

    private bool PickRange(Ray ray, float directionLength, BoundingBox[] bounds, int node, int start, int end, AddedRoomFaces? added, ref IntersectionInfo result)
    {
        // Box intersections return a ray parameter, while hits of faces use physical distance.
        if (!Collision.RayIntersectsBox(ray, bounds[node], out float entry) || entry * directionLength > result.Distance)
            return false;

        if (end - start <= FacesPerLeaf)
            return PickFaces(ray, start, end, added, ref result);

        int middle = (start + end) / 2;
        bool hit = PickRange(ray, directionLength, bounds, node * 2, start, middle, added, ref result);
        hit |= PickRange(ray, directionLength, bounds, node * 2 + 1, middle, end, added, ref result);
        return hit;
    }

    private bool PickFaces(Ray ray, int start, int end, AddedRoomFaces? added, ref IntersectionInfo result)
    {
        ReadOnlySpan<Vector3> positions = faces.PositionSpan;
        bool hit = false;

        foreach (ref readonly RoomFace face in faces.SortedFaceSpan[start..end])
        {
            for (int i = face.FirstVertex; i < face.FirstVertex + face.VertexCount; i += 3)
            {
                Vector3 p0 = positions[i];
                Vector3 p1 = positions[i + 1];
                Vector3 p2 = positions[i + 2];

                if (!Collision.RayIntersectsTriangle(ray, p0, p1, p2, true, out Vector3 hitPosition))
                    continue;

                float distance = (hitPosition - ray.Position).Length();
                Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0);

                // Later faces win ties at sector boundaries.
                if (Vector3.Dot(ray.Direction, normal) <= 0 && distance <= result.Distance && added?.Covers(face.Id) != true)
                {
                    result = new IntersectionInfo
                    {
                        Distance = distance,
                        Face = face.Id,
                        FirstVertex = i,
                        VerticalCoord = hitPosition.Y
                    };
                    hit = true;
                }
            }
        }

        return hit;
    }

    /// <summary>
    /// The place where a ray hits a face.
    /// </summary>
    public struct IntersectionInfo
    {
        /// <summary>The name of the face.</summary>
        public FaceId Face;

        /// <summary>The index of the first vertex of the triangle that was hit.</summary>
        public int FirstVertex;

        /// <summary>The distance from the start of the ray, in room units.</summary>
        public float Distance;

        /// <summary>The height of the hit in the room.</summary>
        public float VerticalCoord;
    }

    // The boxes around the groups of faces, with the build of the room that they belong to.
    private sealed record PickBounds(int BuildCount, BoundingBox[] Boxes);
}
