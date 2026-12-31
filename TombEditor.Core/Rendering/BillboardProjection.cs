using System;
using System.Drawing;
using System.Numerics;
using TombLib;

namespace TombEditor.Rendering;

/// <summary>Camera-facing axes and hit tests for a perspective viewport, including flyby roll.</summary>
internal readonly struct BillboardProjection
{
    private readonly Vector3 _forward;
    private readonly Vector2 _scale;
    private readonly float _depthOffset;
    private readonly Vector3 _depth;
    private readonly float _wOffset;

    public Vector3 Right { get; }
    public Vector3 Up { get; }

    public BillboardProjection(in Matrix4x4 projection)
    {
        var horizontal = new Vector3(projection.M11, projection.M21, projection.M31);
        var vertical = new Vector3(projection.M12, projection.M22, projection.M32);
        _scale = new Vector2(horizontal.Length(), vertical.Length());
        Right = horizontal / _scale.X;
        Up = vertical / _scale.Y;
        _forward = new Vector3(projection.M14, projection.M24, projection.M34);
        _depth = new Vector3(projection.M13, projection.M23, projection.M33);
        _depthOffset = projection.M43;
        _wOffset = projection.M44;
    }

    // Convert a normalized screen offset to the camera-facing plane without changing depth.
    public Vector3 OffsetCenter(Vector3 center, Vector2 offset)
    {
        float w = Vector3.Dot(center, _forward) + _wOffset;
        var shift = offset * w / _scale;
        return center + Right * shift.X + Up * shift.Y;
    }

    public bool IntersectsViewport(Vector4 clip, float halfExtent, float shadowOffset)
    {
        if (clip.W <= 0.0f || clip.Z < 0.0f || clip.Z > clip.W)
            return false;

        var limit = new Vector2(clip.W) + _scale * halfExtent;
        float padding = shadowOffset * clip.W;
        return clip.X >= -limit.X - padding && clip.X <= limit.X &&
               clip.Y >= -limit.Y && clip.Y <= limit.Y + padding;
    }

    // Perspective icons span DisplaySize * viewport height / camera distance in pixels.
    // Convert that size back to the billboard plane so the shader and hit test share the same bounds.
    public float MarkerHalfExtent(Vector3 center, float cameraDistance)
    {
        if (_forward == Vector3.Zero)
            return 192.0f;

        float w = Vector3.Dot(center, _forward) + _wOffset;
        return ServiceIconAtlas.DisplaySize * w / (_scale.Y * MathF.Max(cameraDistance, 1.0f));
    }

    public bool TryPickMarker(Ray ray, Vector3 camera, Vector3 center, out float distance, out Vector2 uv)
        => TryPickMarker(ray, center, Vector3.Distance(camera, center), out distance, out uv);

    // The icon has the size that it has from the given distance.
    public bool TryPickMarker(Ray ray, Vector3 center, float iconDistance, out float distance, out Vector2 uv)
    {
        uv = default;

        if (!TryIntersect(ray, center, out distance, out var offset, out _))
            return false;

        float extent = MarkerHalfExtent(center, iconDistance);

        if (MathF.Abs(offset.X) > extent || MathF.Abs(offset.Y) > extent)
            return false;

        uv = new Vector2(0.5f) + new Vector2(offset.X, -offset.Y) / (2.0f * extent);
        return true;
    }

    // WAD bounds use upward Y after projection and a mirrored horizontal origin.
    public static Vector4 SpriteBounds(Vector3 camera, Vector3 center, RectangleInt2 alignment, Size viewport)
    {
        float distance = Vector3.Distance(camera, center);
        float scale = viewport.Height / (distance > 0.0f ? distance : 1.0f);
        return new Vector4(-alignment.X1, alignment.Y0, -alignment.X0, alignment.Y1) * scale;
    }

    public bool TryPickSprite(Ray ray, Vector3 camera, Vector3 center, RectangleInt2 alignment, Size viewport,
        out float distance, out Vector2 uv)
    {
        uv = default;

        if (!TryIntersect(ray, center, out distance, out var offset, out float w))
            return false;

        var bounds = SpriteBounds(camera, center, alignment, viewport);
        var pixels = offset * _scale * new Vector2(viewport.Width, -viewport.Height) / (2.0f * w);
        var origin = new Vector2(bounds.X, bounds.Y);
        var extent = new Vector2(bounds.Z, bounds.W) - origin;

        if (extent.X == 0.0f || extent.Y == 0.0f)
            return false;

        uv = (pixels - origin) / extent;
        return uv.X is >= 0.0f and <= 1.0f && uv.Y is >= 0.0f and <= 1.0f;
    }

    private bool TryIntersect(Ray ray, Vector3 center, out float distance, out Vector2 offset, out float w)
    {
        distance = 0.0f;
        offset = default;
        w = Vector3.Dot(center, _forward) + _wOffset;
        float z = Vector3.Dot(center, _depth) + _depthOffset;
        float denominator = Vector3.Dot(ray.Direction, _forward);

        if (w <= 0.0f || z < 0.0f || z >= w || denominator <= 0.0f)
            return false;

        var delta = center - ray.Position;
        distance = Vector3.Dot(delta, _forward) / denominator;
        var hit = distance * ray.Direction - delta;
        offset = new Vector2(Vector3.Dot(hit, Right), Vector3.Dot(hit, Up));
        return distance >= 0.0f;
    }
}
