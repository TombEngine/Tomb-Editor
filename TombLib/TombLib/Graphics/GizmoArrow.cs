#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Graphics;

/// <summary>Geometry shared by the translation handle and its pointer hit test.</summary>
public readonly struct GizmoArrow
{
    internal const float ShaftFactor = 1.13f;
    public const int Segments = 16;
    private static readonly Vector2[] s_circle = CreateCircle();
    private readonly float _diameter;

    public Vector3 ShaftEnd { get; }
    public Vector3 Apex { get; }
    public Vector3 BaseCenter { get; }
    public Vector3 Right { get; }
    public Vector3 Up { get; }

    /// <summary>A negative size reverses the handle for ceiling controls.</summary>
    public GizmoArrow(Vector3 origin, Vector3 axis, float size, float diameter)
    {
        _diameter = diameter;
        float length = size * ShaftFactor;
        ShaftEnd = origin + axis * length;
        Apex = origin + axis * (length * 1.1f);
        BaseCenter = Apex - axis * MathF.CopySign(1.3f * diameter, length);
        Right = Vector3.Normalize(Vector3.Cross(Math.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, axis));
        Up = Vector3.Cross(axis, Right);
    }

    private static Vector2[] CreateCircle()
    {
        var points = new Vector2[Segments];

        for (int i = 0; i < Segments; i++)
        {
            float angle = (float)(i * Math.Tau / Segments);
            points[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        return points;
    }

    public Vector3 RimPoint(int index)
    {
        var point = s_circle[index % Segments];
        return BaseCenter + (Right * point.X + Up * point.Y) * (_diameter * 0.5f);
    }

    internal bool TryPick(Ray ray, out Vector3 position)
    {
        // Preserve the grab tolerance even when the pointer lies just outside the cone.
        return Collision.RayIntersectsSphere(ray, new BoundingSphere(ShaftEnd, _diameter / 1.5f), out position) || TryPickTip(ray, out position);
    }

    // The tip as it is drawn, without a tolerance.
    internal bool TryPickTip(Ray ray, out Vector3 position)
    {
        position = default;
        var center = (BaseCenter + Apex) * 0.5f;

        if (!Collision.RayIntersectsSphere(ray, new BoundingSphere(center, _diameter), out float _))
            return false;

        float nearest = float.PositiveInfinity;
        var previous = RimPoint(0);

        for (int i = 1; i <= Segments; i++)
        {
            var next = RimPoint(i);

            if (Collision.RayIntersectsTriangle(ray, previous, next, Apex, true, out float side))
                nearest = Math.Min(nearest, side);

            if (Collision.RayIntersectsTriangle(ray, previous, next, BaseCenter, true, out float cap))
                nearest = Math.Min(nearest, cap);

            previous = next;
        }

        if (!float.IsFinite(nearest))
            return false;

        position = ray.Position + ray.Direction * nearest;
        return true;
    }
}
