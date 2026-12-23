#nullable enable

using System.Numerics;

namespace TombLib.Graphics;

/// <summary>Conservative visibility tests for a row-vector projection with depth in [0, 1].</summary>
public sealed class Frustum
{
    private readonly Plane[] _planes = new Plane[6];

    public void Update(Matrix4x4 viewProjection)
    {
        var x = new Vector4(viewProjection.M11, viewProjection.M21, viewProjection.M31, viewProjection.M41);
        var y = new Vector4(viewProjection.M12, viewProjection.M22, viewProjection.M32, viewProjection.M42);
        var z = new Vector4(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        var w = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);

        // Leave space for objects extending beyond the room bounds.
        var margin = w * 1.2f;
        _planes[0] = Normalize(margin + x);
        _planes[1] = Normalize(margin - x);
        _planes[2] = Normalize(margin + y);
        _planes[3] = Normalize(margin - y);
        _planes[4] = Normalize(z);
        _planes[5] = Normalize(w - z);
    }

    private static Plane Normalize(Vector4 coefficients)
    {
        var plane = new Plane(coefficients);
        return plane.Normal.LengthSquared() > 0.0f ? Plane.Normalize(plane) : default;
    }

    public bool Contains(BoundingBox box)
    {
        foreach (var plane in _planes)
        {
            var normal = plane.Normal;
            var extreme = new Vector3(
                normal.X >= 0.0f ? box.Maximum.X : box.Minimum.X,
                normal.Y >= 0.0f ? box.Maximum.Y : box.Minimum.Y,
                normal.Z >= 0.0f ? box.Maximum.Z : box.Minimum.Z);

            if (Plane.DotCoordinate(plane, extreme) < 0.0f)
                return false;
        }

        return true;
    }

    public bool Contains(Vector3 point) => Contains(new BoundingSphere(point, 0.0f));

    public bool Contains(BoundingSphere sphere)
    {
        foreach (var plane in _planes)
        {
            if (Plane.DotCoordinate(plane, sphere.Center) < -sphere.Radius)
                return false;
        }

        return true;
    }
}
