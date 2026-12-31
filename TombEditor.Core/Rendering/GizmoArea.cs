using System;
using System.Numerics;
using TombLib.Graphics;

namespace TombEditor.Rendering;

/// <summary>The round area on the screen that a gizmo needs for itself, so that lines end before it.</summary>
internal readonly struct GizmoArea
{
    // The free space round the gizmo, in pixels of a screen without scaling.
    private const float Margin = 6.0f;

    private readonly Matrix4x4 _toPixels;
    private readonly Vector2 _center;
    private readonly float _radius;

    private GizmoArea(in Matrix4x4 toPixels, Vector2 center, float radius)
    {
        _toPixels = toPixels;
        _center = center;
        _radius = radius;
    }

    /// <summary>Finds the area of the gizmo of a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <returns>The area, or <see langword="null"/> when no gizmo is drawn or it is behind the viewer.</returns>
    public static GizmoArea? TryCreate(in RenderScene scene)
    {
        if (scene.GizmoState is not { DrawGizmo: true } gizmo)
            return null;

        float pixel = new PixelSize(scene.ViewProjection, scene.ViewportSize.Height).At(gizmo.Position);

        if (pixel <= 0.0f)
            return null;

        // The tips of the arrows reach further than the rings, and the squares of a box can stand beyond the tips.
        float reach = new GizmoArrow(Vector3.Zero, Vector3.UnitX, gizmo.Size, gizmo.TranslationConeSize).Apex.X;

        if (gizmo.Box is not null)
            reach += gizmo.ScaleCubeSize * 2.0f;

        // An arrow that comes near to the viewer looks longer, as a ball looks larger than a disk.
        float nearness = reach / Vector3.Distance(gizmo.Position, scene.Camera.GetPosition());
        float radius = reach / (pixel * MathF.Sqrt(MathF.Max(1.0f - (nearness * nearness), 0.1f)));

        Matrix4x4 toPixels = scene.ViewProjection * Matrix4x4.CreateScale(scene.ViewportSize.Width * 0.5f, scene.ViewportSize.Height * 0.5f, 1.0f);
        Vector4 center = Vector4.Transform(gizmo.Position, toPixels);

        return new GizmoArea(toPixels, new Vector2(center.X, center.Y) / center.W, radius + (Margin * scene.DisplayScale));
    }

    /// <summary>Finds the part of a line that is in the area.</summary>
    /// <param name="start">The start of the line, in front of the viewer.</param>
    /// <param name="end">The end of the line, in front of the viewer.</param>
    /// <returns>Where the line comes into the area and where it leaves it, from 0 at the start to 1 at the end. Both are 1 for a line that is not in it.</returns>
    public (float Enter, float Leave) FindPart(Vector3 start, Vector3 end)
    {
        (Vector2 first, float firstRadius) = Project(start);
        (Vector2 last, float lastRadius) = Project(end);
        bool startsInside = first.LengthSquared() < firstRadius * firstRadius;
        bool endsInside = last.LengthSquared() < lastRadius * lastRadius;

        // The area is round, so what lies between two places in it is in it too.
        if (startsInside && endsInside)
            return (0.0f, 1.0f);

        Vector2 way = last - first;
        float widening = lastRadius - firstRadius;
        float a = way.LengthSquared() - (widening * widening);
        float b = Vector2.Dot(first, way) - (firstRadius * widening);
        float c = first.LengthSquared() - (firstRadius * firstRadius);

        if (startsInside || endsInside)
        {
            float border = FindBorder(a, b, c);

            return startsInside ? (0.0f, border) : (border, 1.0f);
        }

        // Both ends are outside, and the way between them can still cross the area.
        float inside = (b * b) - (a * c);

        if (a <= 0.0f || b >= 0.0f || inside <= 0.0f || -b >= a)
            return (1.0f, 1.0f);

        float half = MathF.Sqrt(inside);

        return ((-b - half) / a, (-b + half) / a);
    }

    // The place on the screen from the middle of the area and the radius there, both times the depth: these change evenly along a line in the world.
    private (Vector2 Place, float Radius) Project(Vector3 position)
    {
        Vector4 pixels = Vector4.Transform(position, _toPixels);

        return (new Vector2(pixels.X, pixels.Y) - (_center * pixels.W), _radius * pixels.W);
    }

    // Solves a * t^2 + 2 * b * t + c = 0 for the one place between 0 and 1.
    private static float FindBorder(float a, float b, float c)
    {
        float root = MathF.Sqrt(MathF.Max((b * b) - (a * c), 0.0f));

        // This way of writing it loses no digits, also when a is nearly 0.
        float q = -(b + MathF.CopySign(root, b));
        float first = q != 0.0f ? c / q : 0.0f;

        if (first is >= 0.0f and <= 1.0f)
            return first;

        return a != 0.0f ? Math.Clamp(q / a, 0.0f, 1.0f) : 0.0f;
    }
}
