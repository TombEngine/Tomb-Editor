#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombLib.Graphics
{
    // Picking of a gizmo that keeps its size on the screen: what is seen under the pointer is taken, and where no handle is drawn the nearest one that is a little beside it.
    public abstract partial class BaseGizmo
    {
        private PickingResultGizmo? PickOnScreen(Ray ray, in GizmoSizes sizes, float arrowSize, in GizmoBox? box)
            => PickOnScreen(ray, sizes, arrowSize, box, asDrawn: true) ?? PickOnScreen(ray, sizes, arrowSize, box, asDrawn: false);

        // In the order of the drawing: the solid handles by their distance, then the thin rings, and the faint squares below all others.
        private PickingResultGizmo? PickOnScreen(Ray ray, in GizmoSizes sizes, float arrowSize, in GizmoBox? box, bool asDrawn)
        {
            var hit = new HandleHit(ray.Position);

            if (box is { } near)
                HitSquares(ray, near, isFar: false, asDrawn, ref hit);

            GizmoAxes arrows = ArrowAxes;

            if (SupportTranslateX)
                HitArrow(ray, arrows.X, arrowSize, sizes.TranslationCone, GizmoMode.TranslateX, asDrawn, ref hit);

            if (SupportTranslateY)
                HitArrow(ray, arrows.Y, arrowSize, sizes.TranslationCone, GizmoMode.TranslateY, asDrawn, ref hit);

            if (SupportTranslateZ)
                HitArrow(ray, -arrows.Z, arrowSize, sizes.TranslationCone, GizmoMode.TranslateZ, asDrawn, ref hit);

            if (SupportScale)
            {
                HitScaleCube(ray, Vector3.UnitX * arrowSize, sizes.ScaleCube, GizmoMode.ScaleX, ref hit);
                HitScaleCube(ray, Vector3.UnitY * arrowSize, sizes.ScaleCube, GizmoMode.ScaleY, ref hit);
                HitScaleCube(ray, -Vector3.UnitZ * arrowSize, sizes.ScaleCube, GizmoMode.ScaleZ, ref hit);
            }

            if (hit.Mode != GizmoMode.None)
                return Take(hit);

            if (SupportRotationZ && TryPickRing(ray, GizmoMode.RotateZ, RotateMatrixZ, Vector3.UnitZ, sizes, asDrawn, out var z))
                return z;

            if (SupportRotationX && TryPickRing(ray, GizmoMode.RotateX, RotateMatrixX, Vector3.UnitX, sizes, asDrawn, out var x))
                return x;

            if (SupportRotationY && TryPickRing(ray, GizmoMode.RotateY, RotateMatrixY, Vector3.UnitY, sizes, asDrawn, out var y))
                return y;

            if (box is { } far)
                HitSquares(ray, far, isFar: true, asDrawn, ref hit);

            return hit.Mode != GizmoMode.None ? Take(hit) : null;
        }

        private bool TryPickRing(Ray ray, GizmoMode mode, Matrix4x4 rotation, Vector3 axis, in GizmoSizes sizes, bool asDrawn, [NotNullWhen(true)] out PickingResultGizmo? hit)
        {
            if (!asDrawn)
                return TryPickRing(ray, mode, rotation, sizes, out hit);

            hit = null;

            if (!TryGetRingAngle(ray, mode, rotation, out float angle, out float radius))
                return false;

            // How fast the radius grows while the ray moves sideways: a ring that is seen from the side looks much narrower than it is.
            Vector3 normal = Vector3.TransformNormal(axis, rotation);
            float slope = Vector3.Dot(ray.Direction, normal);
            Vector3 onPlane = ray.Position + (ray.Direction * (Vector3.Dot(Position - ray.Position, normal) / slope));
            Vector3 outward = (onPlane - Position) / radius;
            float growth = (outward - (normal * (Vector3.Dot(outward, ray.Direction) / slope))).Length();

            // Twice as thick as it is drawn, since a thin line is hard to hit.
            if (Math.Abs(radius - sizes.Size) > sizes.Line * growth)
                return false;

            hit = new PickingResultGizmo(mode, angle, radius);
            return true;
        }

        private PickingResultGizmo Take(in HandleHit hit)
        {
            CalculateInitialPosition(hit.Position);
            return new PickingResultGizmo(hit.Mode);
        }

        private void HitSquares(Ray ray, in GizmoBox box, bool isFar, bool asDrawn, ref HandleHit hit)
        {
            for (int side = 0; side < GizmoBox.HandleCount; side++)
            {
                if (box.IsFar(side) == isFar && TryHitBox(ray, box.Axes, box.GetHandleShift(side), asDrawn ? box.GetSquare(side) : box.GetPickedSize(side), out Vector3 position))
                    hit.Add(GizmoBox.GetMode(side), position);
            }
        }

        private void HitArrow(Ray ray, Vector3 direction, float size, float coneSize, GizmoMode mode, bool asDrawn, ref HandleHit hit)
        {
            var arrow = new GizmoArrow(Position, direction, size, coneSize);

            if (asDrawn ? arrow.TryPickTip(ray, out Vector3 position) : arrow.TryPick(ray, out position))
                hit.Add(mode, position);
        }

        private void HitScaleCube(Ray ray, Vector3 arrow, float cubeSize, GizmoMode mode, ref HandleHit hit)
        {
            if (TryHitBox(ray, ScaleAxes, arrow * 0.5f, new Vector3(cubeSize * 0.5f), out Vector3 position))
                hit.Add(mode, position);
        }

        // The nearest handle that the pointer hits.
        private struct HandleHit(Vector3 viewer)
        {
            private float _distance = float.PositiveInfinity;

            public GizmoMode Mode { get; private set; }

            public Vector3 Position { get; private set; }

            public void Add(GizmoMode mode, Vector3 position)
            {
                float distance = Vector3.DistanceSquared(viewer, position);

                if (distance >= _distance)
                    return;

                _distance = distance;
                Mode = mode;
                Position = position;
            }
        }
    }
}
