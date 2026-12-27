#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// Finds the face of a room that a ray hits. In a large room it tests boxes around groups of faces first, which are made for the first pick after a build of the geometry.
/// </summary>
/// <param name="geometry">The geometry to pick in.</param>
public sealed class RoomPicker(RoomGeometry geometry)
{
    private const int FacesPerLeaf = 16;

    private PickBounds? _pickBounds;

    /// <summary>Finds the nearest front-facing sector within the inclusive distance in room units.</summary>
    public IntersectionInfo? RayIntersectsGeometry(Ray ray, float maxDistance = float.PositiveInfinity)
    {
        int count = geometry.VertexRangeLookup.Count;
        var result = new IntersectionInfo { Distance = maxDistance };

        if (count <= FacesPerLeaf)
            return PickFaces(ray, 0, count, ref result) ? result : null;

        PickBounds? bounds = _pickBounds;

        if (bounds is null || bounds.BuildCount != geometry.BuildCount)
            _pickBounds = bounds = new PickBounds(geometry.BuildCount, BuildPickBounds(count));

        return PickRange(ray, ray.Direction.Length(), bounds.Boxes, 1, 0, count, ref result) ? result : null;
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

        for (int face = start; face < end; face++)
        {
            var range = geometry.VertexRangeLookup.GetValueAtIndex(face);

            for (int i = range.Start; i < range.Start + range.Count; i++)
            {
                min = Vector3.Min(min, geometry.VertexPositions[i]);
                max = Vector3.Max(max, geometry.VertexPositions[i]);
            }
        }

        // Give flat surfaces and grazing rays some room for floating-point rounding.
        bounds[node] = new BoundingBox(min - Vector3.One, max + Vector3.One);
    }

    private bool PickRange(Ray ray, float directionLength, BoundingBox[] bounds, int node, int start, int end, ref IntersectionInfo result)
    {
        // Box intersections return a ray parameter, while sector hits use physical distance.
        if (!Collision.RayIntersectsBox(ray, bounds[node], out float entry) || entry * directionLength > result.Distance)
            return false;

        if (end - start <= FacesPerLeaf)
            return PickFaces(ray, start, end, ref result);

        int middle = (start + end) / 2;
        bool hit = PickRange(ray, directionLength, bounds, node * 2, start, middle, ref result);
        hit |= PickRange(ray, directionLength, bounds, node * 2 + 1, middle, end, ref result);
        return hit;
    }

    private bool PickFaces(Ray ray, int start, int end, ref IntersectionInfo result)
    {
        SortedList<SectorFaceIdentity, VertexRange> faces = geometry.VertexRangeLookup;
        List<Vector3> positions = geometry.VertexPositions;
        bool hit = false;

        for (int face = start; face < end; face++)
        {
            var range = faces.GetValueAtIndex(face);

            for (int i = range.Start; i < range.Start + range.Count; i += 3)
            {
                Vector3 p0 = positions[i];
                Vector3 p1 = positions[i + 1];
                Vector3 p2 = positions[i + 2];

                if (!Collision.RayIntersectsTriangle(ray, p0, p1, p2, true, out Vector3 hitPosition))
                    continue;

                float distance = (hitPosition - ray.Position).Length();
                Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0);

                // Later faces win ties at sector boundaries.
                if (Vector3.Dot(ray.Direction, normal) <= 0 && distance <= result.Distance)
                {
                    var identity = faces.GetKeyAtIndex(face);
                    result = new IntersectionInfo
                    {
                        Distance = distance,
                        Face = identity.Face,
                        Pos = identity.Position,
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
        /// <summary>The sector of the face.</summary>
        public VectorInt2 Pos;

        /// <summary>The face of the sector.</summary>
        public SectorFace Face;

        /// <summary>The distance from the start of the ray, in room units.</summary>
        public float Distance;

        /// <summary>The height of the hit in the room.</summary>
        public float VerticalCoord;
    }

    // The boxes around the groups of faces, with the build of the geometry that they belong to.
    private sealed record PickBounds(int BuildCount, BoundingBox[] Boxes);
}
