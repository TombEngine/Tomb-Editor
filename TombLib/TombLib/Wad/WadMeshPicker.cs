#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Tests rays against CPU mesh data, caching local bounds across changes of pose.</summary>
public sealed class WadMeshPicker
{
    private readonly Dictionary<WadMesh, BoundingBox> _bounds = new(ReferenceEqualityComparer.Instance);

    /// <summary>Discard bounds after editing vertices or replacing the loaded WAD.</summary>
    public void Clear() => _bounds.Clear();

    /// <summary>Tests a normalized world ray and keeps the nearest distance in world units.</summary>
    public bool TryPick(WadMesh mesh, Matrix4x4 transform, Ray ray, ref float nearest)
    {
        if (mesh.Polys.Count == 0 || !Matrix4x4.Invert(transform, out var inverse))
            return false;

        if (!_bounds.TryGetValue(mesh, out var bounds))
        {
            bounds = mesh.CalculateBoundingBox();
            _bounds.Add(mesh, bounds);
        }

        var direction = Vector3.TransformNormal(ray.Direction, inverse);
        float scale = direction.Length();

        if (!(scale > 0.0f))
            return false;

        var local = new Ray(Vector3.Transform(ray.Position, inverse), direction / scale);
        float limit = nearest * scale;

        if (!Collision.RayIntersectsBox(local, bounds, out float entry) || entry >= limit)
            return false;

        var positions = mesh.VertexPositions;
        float closest = limit;

        foreach (var face in mesh.Polys)
        {
            var first = positions[face.Index0];
            var third = positions[face.Index2];

            if (Collision.RayIntersectsTriangle(local, first, positions[face.Index1], third, true, out float distance) && distance < closest)
                closest = distance;

            if (!face.IsTriangle && Collision.RayIntersectsTriangle(local, first, third, positions[face.Index3], true, out distance) && distance < closest)
                closest = distance;
        }

        if (closest >= limit)
            return false;

        nearest = closest / scale;
        return true;
    }
}
