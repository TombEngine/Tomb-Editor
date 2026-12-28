#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Graphics
{
    public enum GizmoOrientation : byte
    {
        Normal,
        UpsideDown
    }

    public enum GizmoMode : byte
    {
        None,
        TranslateX,
        TranslateY,
        TranslateZ,
        RotateZ,
        RotateX,
        RotateY,
        ScaleX,
        ScaleY,
        ScaleZ,

        // The handles on the sides and the corners of a box, as GizmoBox counts them.
        FirstBoxHandle,
        LastBoxHandle = FirstBoxHandle + GizmoBox.HandleCount - 1
    }

    public class PickingResultGizmo : PickingResult
    {
        internal float RotationPickAngle { get; set; }
        internal float RotationPickDistance { get; set; }
        internal GizmoMode Mode { get; set; }

        internal PickingResultGizmo(GizmoMode mode)
        {
            Mode = mode;
        }
        internal PickingResultGizmo(GizmoMode mode, float rotationPickAngle, float rotationPickDistance)
        {
            Mode = mode;
            RotationPickAngle = rotationPickAngle;
            RotationPickDistance = rotationPickDistance;
        }
    }

    public abstract class BaseGizmo
    {
        private const float _scaleSpeed = 0.0004f;

        private GizmoMode _mode;
        private Vector3 _scaleBase;
        private Vector3 _dragStart;
        private Vector3 _initialPosition;
        private Vector3? _cornerNormal;
        private float _rotationLastMouseAngle;
        private float _rotationLastMouseRadius;
        private float _rotationPickAngle;
        private float _rotationPickAngleOffset;

        private Matrix4x4 _frozenRotateMatrixY;
        private Matrix4x4 _frozenRotateMatrixX;
        private Matrix4x4 _frozenRotateMatrixZ;

        private GizmoMode _hoveredMode;

        private bool ConstructPlaneIntersection(Matrix4x4 viewProjection, Ray ray, Vector3 perpendicularVector0, Vector3 perpendicularVector1, out Vector3 intersection)
        {
            // Choose the perpendicular plane that is more parallel to the camera plane to
            // maximize the available accuracy in the view space.
            Vector3 viewDirection = new Vector3(viewProjection.M13, viewProjection.M23, viewProjection.M33);
            float perpendicularVector0Dot = Math.Abs(Vector3.Dot(viewDirection, perpendicularVector0));
            float perpendicularVector1Dot = Math.Abs(Vector3.Dot(viewDirection, perpendicularVector1));

            // Anchor the plane at the picked surface so an oblique ray preserves the grab offset.
            Vector3 normal = perpendicularVector0Dot > perpendicularVector1Dot ? perpendicularVector0 : perpendicularVector1;
            Plane plane = MathC.CreatePlaneAtPoint(Position + _initialPosition, normal);

            return Collision.RayIntersectsPlane(ray, plane, out intersection);
        }

        private static float SimplifyAngle(float angle)
        {
            return (float)(angle - Math.Round(angle / (2 * Math.PI)) * (2 * Math.PI));
        }

        /// <returns>true, if an iteraction with the gizmo is happening</returns>
        public bool MouseMoved(Matrix4x4 viewProjection, Ray ray)
        {
            if (!DrawGizmo || _mode == GizmoMode.None)
                return false;

            // Init movement variables
            bool upside = Orientation == GizmoOrientation.UpsideDown;
            var arrowShift = (upside ? -Size : Size) * GizmoArrow.ShaftFactor;

            switch (_mode)
            {
                case GizmoMode.TranslateX:
                    DragArrow(viewProjection, ray, 0, arrowShift);
                    break;
                case GizmoMode.TranslateY:
                    DragArrow(viewProjection, ray, 1, arrowShift);
                    break;
                case GizmoMode.TranslateZ:
                    DragArrow(viewProjection, ray, 2, arrowShift);
                    break;
                case GizmoMode.ScaleX:
                    if (TryGetHandleOffset(viewProjection, ray, 0, arrowShift, out float offsetX))
                        ScaleAlong(GetScaleAxis(), offsetX);
                    break;
                case GizmoMode.ScaleY:
                    if (TryGetHandleOffset(viewProjection, ray, 1, arrowShift, out float offsetY))
                        ScaleAlong(GetScaleAxis(), offsetY);
                    break;
                case GizmoMode.ScaleZ:
                    if (TryGetHandleOffset(viewProjection, ray, 2, arrowShift, out float offsetZ))
                        ScaleAlong(GetScaleAxis(), -offsetZ);
                    break;
                case GizmoMode.RotateY:
                case GizmoMode.RotateX:
                case GizmoMode.RotateZ:
                    DragRotation(ray);
                    break;
                default:
                    DragBoxHandle(viewProjection, ray);
                    break;
            }

            GizmoDragged();

            return true;
        }

        private void DragArrow(Matrix4x4 viewProjection, Ray ray, int axis, float arrowShift)
        {
            var axes = ArrowAxes;

            if (!TryGetHandleCoordinate(viewProjection, ray, axes, axis, arrowShift, out float coordinate))
                return;

            var newPosition = Position;

            // Along the axes of the world, the other two coordinates stay to the last digit.
            if (axes.IsWorld)
                newPosition[axis] = coordinate;
            else
                newPosition += axes[axis] * (coordinate - axes.ToLocal(Position)[axis]);

            GizmoMove(newPosition);

            // The target may have moved already.
            var delta = Vector3.Zero;
            delta[axis] = coordinate - axes.ToLocal(Position)[axis];
            GizmoMoveDelta(axes.ToWorld(delta));
        }

        private bool TryGetHandleOffset(Matrix4x4 viewProjection, Ray ray, int axis, float arrowShift, out float offset)
        {
            var axes = ScaleAxes;
            bool found = TryGetHandleCoordinate(viewProjection, ray, axes, axis, arrowShift, out float coordinate);

            offset = coordinate - axes.ToLocal(Position)[axis];
            return found;
        }

        // The place along an axis where the target has to be, so that the point that was grabbed is under the pointer.
        private bool TryGetHandleCoordinate(Matrix4x4 viewProjection, Ray ray, in GizmoAxes axes, int axis, float arrowShift, out float coordinate)
        {
            coordinate = 0.0f;

            if (!ConstructPlaneIntersection(viewProjection, ray, axes[axis == 0 ? 1 : 0], axes[axis == 2 ? 1 : 2], out Vector3 intersection))
                return false;

            var delta = axes.ToLocal(_initialPosition)[axis] - arrowShift;
            coordinate = axes.ToLocal(intersection)[axis] - arrowShift - delta;
            return true;
        }

        // The axis of the size that the pressed scale handle changes.
        private int GetScaleAxis()
        {
            if (_mode == GizmoMode.ScaleY)
                return 1;

            // Flip sizing dimensions if object is rotateable on Y axis, because the handles stay along the world while the sizes turn with the object
            bool flippedScale = SupportRotationY && !ScaleFollowsTarget && MathC.RadToDeg(RotationY) % 180.0f >= 45.0f;

            return _mode == GizmoMode.ScaleX != flippedScale ? 0 : 2;
        }

        private void ScaleAlong(int axis, float offset)
        {
            float scale = _scaleBase[axis] * (float)Math.Exp(_scaleSpeed * offset);

            switch (axis)
            {
                case 0:
                    GizmoScaleX(scale);
                    break;
                case 1:
                    GizmoScaleY(scale);
                    break;
                default:
                    GizmoScaleZ(scale);
                    break;
            }
        }

        private void DragBoxHandle(Matrix4x4 viewProjection, Ray ray)
        {
            var axes = GizmoAxes.Of(TargetRotation);
            var outward = new GizmoDrag(_mode, 0.0f).Outward;
            Vector3 way;

            // The middle of the box moves with the handle, so the way counts from the place at the press.
            if (outward.X != 0.0f && outward.Z != 0.0f)
            {
                if (!TryGetWayOfCorner(ray, axes, out way))
                    return;
            }
            else
            {
                int axis = outward.X != 0.0f ? 0 : outward.Y != 0.0f ? 1 : 2;

                if (!TryGetHandleCoordinate(viewProjection, ray, axes, axis, 0.0f, out float coordinate))
                    return;

                way = new Vector3(coordinate - axes.ToLocal(_dragStart)[axis]);
            }

            GizmoResize(outward, way * outward);
        }

        // The corner goes over the flat plane of the box. Where the pointer looks along that plane, a small move of it would be a long way there, so the corner goes over the plane that faces
        // the pointer and only the length that can be seen changes. The first move after the press decides, as the box must not jump from one plane to the other during a drag.
        private bool TryGetWayOfCorner(Ray ray, in GizmoAxes axes, out Vector3 way)
        {
            Vector3 toCorner = Vector3.Normalize(ray.Direction);
            Vector3 normal = _cornerNormal ??= Math.Abs(Vector3.Dot(toCorner, axes.Y)) >= 0.2f ? axes.Y : toCorner;
            Vector3 grabbed = _dragStart + _initialPosition;
            bool found = Collision.RayIntersectsPlane(ray, MathC.CreatePlaneAtPoint(grabbed, normal), out Vector3 intersection);

            way = axes.ToLocal(intersection - grabbed);
            return found;
        }

        private void DragRotation(Ray ray)
        {
            var rotation = _mode switch
            {
                GizmoMode.RotateX => _frozenRotateMatrixX,
                GizmoMode.RotateY => _frozenRotateMatrixY,
                _ => _frozenRotateMatrixZ
            };

            if (!TryGetRingAngle(ray, _mode, rotation, out float angle, out float radius))
                return;

            _rotationLastMouseRadius = radius;
            _rotationLastMouseAngle = angle;
            float target = SimplifyAngle(_rotationPickAngleOffset + angle);

            switch (_mode)
            {
                case GizmoMode.RotateX:
                    GizmoRotateX(target);
                    break;
                case GizmoMode.RotateY:
                    GizmoRotateY(target);
                    break;
                case GizmoMode.RotateZ:
                    GizmoRotateZ(target);
                    break;
            }
        }

        private bool TryGetRingAngle(Ray ray, GizmoMode mode, Matrix4x4 rotation, out float angle, out float radius)
        {
            angle = radius = 0.0f;
            var axis = mode switch
            {
                GizmoMode.RotateX => Vector3.UnitX,
                GizmoMode.RotateY => Vector3.UnitY,
                _ => Vector3.UnitZ
            };
            Vector3 center = Position;
            var plane = MathC.CreatePlaneAtPoint(center, Vector3.TransformNormal(axis, rotation));

            if (!Collision.RayIntersectsPlane(ray, plane, out Vector3 intersection))
                return false;

            // Measure in the same local frame as the rendered ring, even when it is vertical.
            Vector3 local = Vector3.TransformNormal(intersection - center, Matrix4x4.Transpose(rotation));
            radius = local.Length();

            // The pivot has no defined angle. Keep the last valid rotation until the pointer leaves it.
            if (radius <= 0.00001f)
                return false;

            angle = mode switch
            {
                GizmoMode.RotateX => MathF.Atan2(-local.Y, local.Z),
                GizmoMode.RotateY => MathF.Atan2(-local.Z, local.X),
                _ => MathF.Atan2(-local.Y, -local.X)
            };
            return true;
        }

        /// <returns>If the parent should be redrawn</returns>
        public bool MouseUp()
        {
            GizmoMode oldMode = _mode;
            _mode = GizmoMode.None;
            return oldMode != GizmoMode.None;
        }

        /// <summary>Clears the active drag and hover when the handle or its target changes.</summary>
        public void ResetInteraction()
        {
            _mode = GizmoMode.None;
            _hoveredMode = GizmoMode.None;
        }

        private void CalculateInitialPosition(Vector3 pickPosition)
        { 
            if (_mode == GizmoMode.None) 
                _initialPosition = pickPosition - Position; 
        }

        public PickingResultGizmo? DoPicking(Ray ray)
        {
            if (!DrawGizmo)
                return null;

            // Init movement variables
            var upsideSize = Orientation == GizmoOrientation.UpsideDown ? -Size : Size;
            var scaleShift = upsideSize  / 2.0f;

            // The handles of a box come first, because the shaft of an arrow goes through three of them.
            if (Box is { } box && TryPickBoxHandle(ray, box, out var boxHandle))
                return boxHandle;

            // Check for translation
            var arrowAxes = ArrowAxes;

            if (SupportTranslateX && TryPickArrow(ray, arrowAxes.X, upsideSize, GizmoMode.TranslateX, out var arrowX))
                return arrowX;

            if (SupportTranslateY && TryPickArrow(ray, arrowAxes.Y, upsideSize, GizmoMode.TranslateY, out var arrowY))
                return arrowY;

            if (SupportTranslateZ && TryPickArrow(ray, -arrowAxes.Z, upsideSize, GizmoMode.TranslateZ, out var arrowZ))
                return arrowZ;

            // Check for scale
            if (SupportScale)
            {
                var scaleAxes = ScaleAxes;

                if (TryPickCube(ray, scaleAxes, Vector3.UnitX * scaleShift, GizmoMode.ScaleX, out var cubeX))
                    return cubeX;

                if (TryPickCube(ray, scaleAxes, Vector3.UnitY * scaleShift, GizmoMode.ScaleY, out var cubeY))
                    return cubeY;

                if (TryPickCube(ray, scaleAxes, -Vector3.UnitZ * scaleShift, GizmoMode.ScaleZ, out var cubeZ))
                    return cubeZ;
            }

            float pickRadius = LineThickness / 2 + (Size * 0.045f);

            if (SupportRotationZ && TryPickRing(ray, GizmoMode.RotateZ, RotateMatrixZ, pickRadius, out var z))
                return z;

            if (SupportRotationX && TryPickRing(ray, GizmoMode.RotateX, RotateMatrixX, pickRadius, out var x))
                return x;

            if (SupportRotationY && TryPickRing(ray, GizmoMode.RotateY, RotateMatrixY, pickRadius, out var y))
                return y;

            return null;
        }

        private bool TryPickArrow(Ray ray, Vector3 direction, float size, GizmoMode mode, [NotNullWhen(true)] out PickingResultGizmo? hit)
        {
            hit = null;

            if (!new GizmoArrow(Position, direction, size, TranslationConeSize).TryPick(ray, out var pickPosition))
                return false;

            CalculateInitialPosition(pickPosition);
            hit = new PickingResultGizmo(mode);
            return true;
        }

        // The nearest one, as the handles of a flat box can cover each other.
        private bool TryPickBoxHandle(Ray ray, in GizmoBox box, [NotNullWhen(true)] out PickingResultGizmo? hit)
        {
            hit = null;
            float nearest = float.PositiveInfinity;

            for (int i = 0; i < GizmoBox.HandleCount; i++)
            {
                if (!box.HasHandle(i) || !TryHitCube(ray, box.Axes, box.GetHandleShift(i), box.GetCubeSize(i), out var position))
                    continue;

                float distance = Vector3.Distance(ray.Position, position);

                if (distance >= nearest)
                    continue;

                nearest = distance;
                CalculateInitialPosition(position);
                hit = new PickingResultGizmo(GizmoBox.GetMode(i));
            }

            return hit is not null;
        }

        private bool TryPickCube(Ray ray, in GizmoAxes axes, Vector3 shift, GizmoMode mode, [NotNullWhen(true)] out PickingResultGizmo? hit)
        {
            hit = null;

            if (!TryHitCube(ray, axes, shift, ScaleCubeSize, out var position))
                return false;

            CalculateInitialPosition(position);
            hit = new PickingResultGizmo(mode);
            return true;
        }

        private bool TryHitCube(Ray ray, in GizmoAxes axes, Vector3 shift, float cubeSize, out Vector3 position)
        {
            var center = Position;

            // The cube is a box along the axes of the handles, so the ray turns instead.
            if (!axes.IsWorld)
                ray = new Ray(center + axes.ToLocal(ray.Position - center), axes.ToLocal(ray.Direction));

            var half = new Vector3(cubeSize / 2.0f);

            if (!Collision.RayIntersectsBox(ray, new BoundingBox(center + shift - half, center + shift + half), out position))
                return false;

            if (!axes.IsWorld)
                position = center + axes.ToWorld(position - center);

            return true;
        }

        private bool TryPickRing(Ray ray, GizmoMode mode, Matrix4x4 rotation, float tolerance, [NotNullWhen(true)] out PickingResultGizmo? hit)
        {
            hit = null;

            if (!TryGetRingAngle(ray, mode, rotation, out float angle, out float radius) || Math.Abs(radius - Size) > tolerance)
                return false;

            hit = new PickingResultGizmo(mode, angle, radius);
            return true;
        }

        public void ActivateGizmo(PickingResultGizmo pickingResult)
        {
            _mode = pickingResult.Mode;

            _dragStart = Position;
            _cornerNormal = null;
            _scaleBase = SupportScale ? Scale : Vector3.One;
            _rotationPickAngle = SimplifyAngle(pickingResult.RotationPickAngle);
            _rotationPickAngleOffset = SimplifyAngle(
                (pickingResult.Mode == GizmoMode.RotateY ? RotationY :
                 pickingResult.Mode == GizmoMode.RotateX ? RotationX :
                 pickingResult.Mode == GizmoMode.RotateZ ? RotationZ : 0.0f) - pickingResult.RotationPickAngle);
            _rotationLastMouseAngle = SimplifyAngle(pickingResult.RotationPickAngle);
            _rotationLastMouseRadius = pickingResult.RotationPickDistance;

            _frozenRotateMatrixY = RotateMatrixY;
            _frozenRotateMatrixX = RotateMatrixX;
            _frozenRotateMatrixZ = RotateMatrixZ;
        }

        /// <summary>Gets what the drag changed since the press, or <see langword="null"/> while no handle is dragged.</summary>
        public GizmoDrag? Drag
        {
            get
            {
                if (_mode == GizmoMode.None)
                    return null;

                var drag = new GizmoDrag(_mode, 0.0f);

                if (drag.IsMove)
                    return drag with { Amount = ArrowAxes.ToLocal(Position - _dragStart)[drag.Axis] };

                if (drag.IsTurn)
                    return drag with { Amount = SimplifyAngle(_rotationLastMouseAngle - _rotationPickAngle) * (180.0f / MathF.PI) };

                if (drag.IsResize)
                    return drag;

                int axis = GetScaleAxis();
                return drag with { Amount = _scaleBase[axis] > 0.0f ? Scale[axis] / _scaleBase[axis] : 1.0f };
            }
        }

        /// <returns>If the parent should be redrawn</returns>
        public bool GizmoUpdateHoverEffect(PickingResultGizmo? pickingResult)
        {
            GizmoMode oldHoveredMode = _hoveredMode;

            // Disable hover mode
            if (pickingResult == null)
            {
                _hoveredMode = GizmoMode.None;
                return oldHoveredMode != _hoveredMode;
            }

            // Set hover mode
            _hoveredMode = pickingResult.Mode;
            return oldHoveredMode != _hoveredMode;
        }

        private Matrix4x4 RotateMatrixY => Matrix4x4.Identity;
        private Matrix4x4 RotateMatrixX => RotateMatrixY * Matrix4x4.CreateRotationY(SupportRotationY ? RotationY : 0.0f);
        private Matrix4x4 RotateMatrixZ => RotateMatrixX * Matrix4x4.CreateRotationX(SupportRotationX ? RotationX : 0.0f);

        private GizmoAxes ArrowAxes => ArrowsFollowTarget ? GizmoAxes.Of(TargetRotation) : GizmoAxes.World;
        private GizmoAxes ScaleAxes => ScaleFollowsTarget ? GizmoAxes.Of(TargetRotation) : GizmoAxes.World;

        /// <summary>Gets the rotation of the target, which the handles follow that are told to.</summary>
        protected virtual Quaternion TargetRotation => Quaternion.Identity;

        /// <summary>Gets a value indicating whether the arrows point along the axes of the target instead of those of the world. The new position stays one of the world.</summary>
        protected virtual bool ArrowsFollowTarget => false;

        /// <summary>
        /// Gets a value indicating whether the scale handles point along the axes of the target instead of those of the world. Each handle changes the scale of its own axis then; along the world,
        /// those of X and Z swap when the target is turned by a quarter.
        /// </summary>
        protected virtual bool ScaleFollowsTarget => false;

        /// <summary>Gets the size of the box whose sides and corners have handles, or <see langword="null"/> when the target has none. The handles turn with the target.</summary>
        protected virtual Vector3? BoxSize => null;

        /// <summary>Called when a side or a corner of the box is dragged.</summary>
        /// <param name="outward">For each axis of the box 1 when the end along the axis moves, -1 when the other end does, and 0 when the length stays.</param>
        /// <param name="distance">How far the pointer went outward along each of these axes since the press.</param>
        protected virtual void GizmoResize(Vector3 outward, Vector3 distance)
        { }

        private GizmoBox? Box
            => BoxSize is { } size ? new GizmoBox(size, GizmoAxes.Of(TargetRotation), Size, TranslationConeSize, ScaleCubeSize) : null;

        // They are called both, just leave the implementation empty if not needed, don't use exceptions
        protected abstract void GizmoMove(Vector3 newPos);
        protected abstract void GizmoMoveDelta(Vector3 delta);
        protected abstract void GizmoScaleY(float newScale);
        protected abstract void GizmoScaleX(float newScale);
        protected abstract void GizmoScaleZ(float newScale);
        protected abstract void GizmoRotateY(float newAngle);
        protected abstract void GizmoRotateX(float newAngle);
        protected abstract void GizmoRotateZ(float newAngle);

        /// <summary>Called after each move of the mouse in a drag, once the part of the gizmo that is dragged was applied.</summary>
        protected virtual void GizmoDragged()
        { }

        protected abstract Vector3 Position { get; }
        protected abstract float RotationY { get; }
        protected abstract float RotationX { get; }
        protected abstract float RotationZ { get; }
        protected abstract Vector3 Scale { get; }
        protected abstract float CenterCubeSize { get; }
        protected abstract float TranslationConeSize { get; }
        protected abstract float ScaleCubeSize { get; }
        protected abstract float Size { get; }
        protected abstract float LineThickness { get; }
        protected abstract GizmoOrientation Orientation { get; }
        protected abstract bool SupportTranslateX { get; }
        protected abstract bool SupportTranslateY { get; }
        protected abstract bool SupportTranslateZ { get; }
        protected abstract bool SupportScale { get; }
        protected abstract bool SupportRotationY { get; }
        protected abstract bool SupportRotationX { get; }
        protected abstract bool SupportRotationZ { get; }
        protected virtual bool DrawGizmo => SupportTranslateX || SupportTranslateY || SupportTranslateZ || SupportScale || BoxSize is not null || SupportRotationY || SupportRotationX || SupportRotationZ;
        public readonly struct PublicState
        {
            public readonly Vector3 Position;
            public readonly float   Size;
            public readonly float   CentreCubeSize;
            public readonly float   TranslationConeSize;
            public readonly float   ScaleCubeSize;
            public readonly float   LineThickness;
            public readonly GizmoOrientation Orientation;
            public readonly bool    SupportTranslateX, SupportTranslateY, SupportTranslateZ;
            public readonly bool    SupportScale;
            public readonly bool    SupportRotationX, SupportRotationY, SupportRotationZ;
            public readonly float   RotationX, RotationY, RotationZ;
            public readonly Vector3 Scale;
            public readonly GizmoMode ActiveMode;
            public readonly GizmoMode HoveredMode;
            public readonly bool    DrawGizmo;

            // The directions of the arrows and of the scale handles.
            public readonly GizmoAxes ArrowAxes, ScaleAxes;

            // The handles that resize a box, or null when the target has none.
            public readonly GizmoBox? Box;

            // Rotation matrices applied to each ring. When ActiveMode is the
            // matching RotateX/Y/Z the renderer should use the frozen matrix
            // instead of the live one, so the ring stays visually pinned
            // while the user drags.
            public readonly Matrix4x4 RotateMatrixX, RotateMatrixY, RotateMatrixZ;
            public readonly Matrix4x4 FrozenRotateMatrixX, FrozenRotateMatrixY, FrozenRotateMatrixZ;

            // Rotation pie helper (only meaningful while ActiveMode is a Rotate*).
            public readonly float RotationPickAngle;
            public readonly float RotationLastMouseAngle;
            public readonly float RotationLastMouseRadius;

            internal PublicState(BaseGizmo g)
            {
                Position             = g.Position;
                Size                 = g.Size;
                CentreCubeSize       = g.CenterCubeSize;
                TranslationConeSize  = g.TranslationConeSize;
                ScaleCubeSize        = g.ScaleCubeSize;
                LineThickness        = g.LineThickness;
                Orientation          = g.Orientation;
                SupportTranslateX    = g.SupportTranslateX;
                SupportTranslateY    = g.SupportTranslateY;
                SupportTranslateZ    = g.SupportTranslateZ;
                SupportScale         = g.SupportScale;
                SupportRotationX     = g.SupportRotationX;
                SupportRotationY     = g.SupportRotationY;
                SupportRotationZ     = g.SupportRotationZ;
                // Reads of g.RotationX / RotationY / RotationZ on the
                // concrete gizmo cast to IRotateableY[X[Roll]]. Skipping the
                // cast when the axis isn't supported matches what
                // RotateMatrix* do internally -- otherwise selecting a
                // StaticInstance (IRotateableY only) would throw on the
                // RotationX/Z reads here.
                RotationY            = g.SupportRotationY ? g.RotationY : 0.0f;
                RotationX            = g.SupportRotationX ? g.RotationX : 0.0f;
                RotationZ            = g.SupportRotationZ ? g.RotationZ : 0.0f;
                Scale                = g.SupportScale ? g.Scale : Vector3.One;
                ActiveMode           = g._mode;
                HoveredMode          = g._hoveredMode;
                DrawGizmo            = g.DrawGizmo;
                ArrowAxes            = g.ArrowAxes;
                ScaleAxes            = g.ScaleAxes;
                Box                  = g.Box;

                RotateMatrixY        = g.RotateMatrixY;
                RotateMatrixX        = g.RotateMatrixX;
                RotateMatrixZ        = g.RotateMatrixZ;
                FrozenRotateMatrixY  = g._frozenRotateMatrixY;
                FrozenRotateMatrixX  = g._frozenRotateMatrixX;
                FrozenRotateMatrixZ  = g._frozenRotateMatrixZ;
                RotationPickAngle       = g._rotationPickAngle;
                RotationLastMouseAngle  = g._rotationLastMouseAngle;
                RotationLastMouseRadius = g._rotationLastMouseRadius;
            }
        }

        public PublicState GetPublicState() => new PublicState(this);
    }
}
