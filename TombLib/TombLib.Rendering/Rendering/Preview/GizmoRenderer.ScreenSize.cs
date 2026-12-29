#nullable enable

using System;
using System.Numerics;
using TombLib.Graphics;

namespace TombLib.Rendering.Preview;

// The look of a gizmo that keeps its size on the screen: only the dragged handle is drawn, flat squares lie on the sides of a box, and those on the far sides are faint.
public sealed partial class GizmoRenderer
{
    private const uint Dragged = 0xFF_40_E0_FFu; // Yellow
    private const float FarAlpha = 0.28f;

    private static readonly Vector3 s_light = Vector3.Normalize(new Vector3(-0.35f, 0.85f, 0.25f));

    // Returns the number of vertices of the faint handles, which come first and are below all others.
    private static int BuildScreenGeometry(in BaseGizmo.PublicState s, Vector3 eye, Span<GizmoVertex> v, ref int n)
    {
        EmitSquares(s, eye, isFaint: true, v, ref n);
        int faintCount = n;

        float size = s.Orientation == GizmoOrientation.UpsideDown ? -s.Size : s.Size;
        float lineRadius = s.LineThickness * 0.5f;

        if (s.SupportRotationY && IsShown(GizmoMode.RotateY, s))
        {
            Matrix4x4 rotation = s.ActiveMode == GizmoMode.RotateY ? s.FrozenRotateMatrixY : s.RotateMatrixY;
            EmitRing(s.Position, Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, rotation, s.Size, lineRadius, HandleColor(GizmoMode.RotateY, s, 1), v, ref n);
        }

        if (s.SupportRotationX && IsShown(GizmoMode.RotateX, s))
        {
            Matrix4x4 rotation = s.ActiveMode == GizmoMode.RotateX ? s.FrozenRotateMatrixX : s.RotateMatrixX;
            EmitRing(s.Position, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, rotation, s.Size, lineRadius, HandleColor(GizmoMode.RotateX, s, 0), v, ref n);
        }

        if (s.SupportRotationZ && IsShown(GizmoMode.RotateZ, s))
        {
            Matrix4x4 rotation = s.ActiveMode == GizmoMode.RotateZ ? s.FrozenRotateMatrixZ : s.RotateMatrixZ;
            EmitRing(s.Position, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, rotation, s.Size, lineRadius, HandleColor(GizmoMode.RotateZ, s, 2), v, ref n);
        }

        if (s.SupportScale)
        {
            float shift = size * 0.5f;
            float radius = lineRadius * 1.1f;
            GizmoAxes axes = s.ScaleAxes;

            if (IsShown(GizmoMode.ScaleX, s))
                EmitScaleHandle(s, axes.X * shift, axes.Y, axes.Z, radius, HandleColor(GizmoMode.ScaleX, s, 0), v, ref n);

            if (IsShown(GizmoMode.ScaleY, s))
                EmitScaleHandle(s, axes.Y * shift, axes.X, axes.Z, radius, HandleColor(GizmoMode.ScaleY, s, 1), v, ref n);

            if (IsShown(GizmoMode.ScaleZ, s))
                EmitScaleHandle(s, -axes.Z * shift, axes.X, axes.Y, radius, HandleColor(GizmoMode.ScaleZ, s, 2), v, ref n);
        }

        EmitSquares(s, eye, isFaint: false, v, ref n);

        if (s.SupportTranslateX && IsShown(GizmoMode.TranslateX, s))
            EmitAxisAndCone(s.Position, s.ArrowAxes.X, size, lineRadius, s.TranslationConeSize, HandleColor(GizmoMode.TranslateX, s, 0), v, ref n);

        if (s.SupportTranslateY && IsShown(GizmoMode.TranslateY, s))
            EmitAxisAndCone(s.Position, s.ArrowAxes.Y, size, lineRadius, s.TranslationConeSize, HandleColor(GizmoMode.TranslateY, s, 1), v, ref n);

        if (s.SupportTranslateZ && IsShown(GizmoMode.TranslateZ, s))
            EmitAxisAndCone(s.Position, -s.ArrowAxes.Z, size, lineRadius, s.TranslationConeSize, HandleColor(GizmoMode.TranslateZ, s, 2), v, ref n);

        EmitRotationPies(s, v, ref n);

        return faintCount;
    }

    private static bool IsShown(GizmoMode handle, in BaseGizmo.PublicState s)
        => s.ActiveMode is GizmoMode.None || s.ActiveMode == handle;

    private static uint HandleColor(GizmoMode handle, in BaseGizmo.PublicState s, int axis)
    {
        if (s.ActiveMode == handle)
            return Dragged;

        return axis switch
        {
            0 => AxisColor(handle, s, Cx, CxHi),
            1 => AxisColor(handle, s, Cy, CyHi),
            _ => AxisColor(handle, s, Cz, CzHi)
        };
    }

    // The flat squares on the sides of a box, those that are faint or all others.
    private static void EmitSquares(in BaseGizmo.PublicState s, Vector3 eye, bool isFaint, Span<GizmoVertex> v, ref int n)
    {
        if (s.Box is not { } box)
            return;

        for (int side = 0; side < GizmoBox.HandleCount; side++)
        {
            GizmoMode handle = GizmoBox.GetMode(side);

            if (!IsShown(handle, s))
                continue;

            // A handle that the pointer takes is never faint.
            bool isTaken = s.ActiveMode == handle || s.HoveredMode == handle;

            if ((box.IsFar(side) && !isTaken) != isFaint)
                continue;

            uint color = HandleColor(handle, s, side / 2);
            float alpha = isFaint ? FarAlpha : 1.0f;
            Vector3 anchor = s.Position + box.GetAnchor(side);
            Vector3 middle = s.Position + box.GetHandle(side);

            // A handle that stands off its side is tied to it. The line of a faint one ends in front of its square and comes first, so they do not blend with each other.
            Vector3 end = middle - (box.Axes[side / 2] * GizmoBox.GetOutward(side)[side / 2] * box.GetSquare(side)[side / 2]);

            if (Vector3.DistanceSquared(middle, s.Position) > Vector3.DistanceSquared(anchor, s.Position) * 1.0001f)
                EmitStem(anchor, end, box, side, eye, s.LineThickness * 0.4f, WithAlpha(color, 1.0f, alpha), v, ref n);

            EmitSquare(middle, box, side, eye, color, alpha, v, ref n);
        }
    }

    // Only the faces that look at the viewer: the others would shine through the faint ones.
    private static void EmitSquare(Vector3 middle, in GizmoBox box, int side, Vector3 eye, uint color, float alpha, Span<GizmoVertex> v, ref int n)
    {
        Vector3 half = box.GetSquare(side);

        for (int face = 0; face < GizmoBox.HandleCount; face++)
        {
            int axis = face / 2;
            Vector3 outward = box.Axes.ToWorld(GizmoBox.GetOutward(face));
            Vector3 center = middle + (outward * half[axis]);

            if (Vector3.Dot(outward, eye - center) <= 0.0f)
                continue;

            int next = (axis + 1) % 3;
            int last = (axis + 2) % 3;
            Vector3 p = box.Axes[next] * half[next];
            Vector3 q = box.Axes[last] * half[last];
            float light = 0.937f + (0.063f * Math.Max(0.0f, Vector3.Dot(outward, s_light)));

            EmitQuad(center - p - q, center + p - q, center + p + q, center - p + q, WithAlpha(color, light, alpha), v, ref n);
        }
    }

    private static void EmitStem(Vector3 from, Vector3 to, in GizmoBox box, int side, Vector3 eye, float radius, uint color, Span<GizmoVertex> v, ref int n)
    {
        Vector3 u = box.Axes[((side / 2) + 1) % 3];
        Vector3 w = box.Axes[((side / 2) + 2) % 3];

        for (int i = 0; i < AxisSegments; i++)
        {
            (float sin0, float cos0) = MathF.SinCos(i * MathF.Tau / AxisSegments);
            (float sin1, float cos1) = MathF.SinCos((i + 1) * MathF.Tau / AxisSegments);
            Vector3 first = ((u * cos0) + (w * sin0)) * radius;
            Vector3 second = ((u * cos1) + (w * sin1)) * radius;

            if (Vector3.Dot(first + second, eye - (from + ((first + second) * 0.5f))) > 0.0f)
                EmitQuad(from + first, from + second, to + second, to + first, color, v, ref n);
        }
    }

    private static uint WithAlpha(uint color, float light, float alpha)
        => (uint)((color & 0xFF) * light)
            | ((uint)(((color >> 8) & 0xFF) * light) << 8)
            | ((uint)(((color >> 16) & 0xFF) * light) << 16)
            | ((uint)(255.0f * alpha) << 24);
}
