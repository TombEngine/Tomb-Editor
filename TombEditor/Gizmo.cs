#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Linq;
using System.Numerics;
using TombEditor.Controls.Panel3D;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Wad.Catalog;
using TombLib.WPF.Input;

namespace TombEditor
{
    internal class Gizmo : BaseGizmo
    {
        private readonly ICurrent<ISelectionService> _selection;
        private readonly ICurrent<ObjectTransforms> _transforms;
        private readonly ICurrent<EditorUndoManager> _history;
        private readonly ICurrent<ILevelDocument> _document;
        private readonly Func<Panel3DSettings> _view;

        // What the drag changes, as it was at the press; null once the drag has pushed it.
        private EditorUndoRedoInstance? _undoStep;

        // The selected object at the press, for the way that it went since then.
        private DragStart _dragStart;

        /// <summary>Initializes a new instance of the <see cref="Gizmo"/> class.</summary>
        /// <param name="selection">The selection of the open level.</param>
        /// <param name="transforms">Moves, turns and scales the objects of the open level.</param>
        /// <param name="history">The undo history of the open level.</param>
        /// <param name="document">The document of the open level, with the step height.</param>
        /// <param name="view">Reads the settings of the view.</param>
        public Gizmo(
            ICurrent<ISelectionService> selection,
            ICurrent<ObjectTransforms> transforms,
            ICurrent<EditorUndoManager> history,
            ICurrent<ILevelDocument> document,
            Func<Panel3DSettings> view)
        {
            _selection = selection;
            _transforms = transforms;
            _history = history;
            _document = document;
            _view = view;
        }

        private ObjectInstance? Selected
            => _selection.Value.Object;

        /// <summary>Starts a drag of the selected object. The drag is one undo step, which is pushed when the object changes for the first time: a click on the gizmo leaves none.</summary>
        /// <param name="picking">The picked part of the gizmo.</param>
        internal void BeginDrag(PickingResultGizmo picking)
        {
            EditorUndoManager history = _history.Value;

            _undoStep = Selected switch
            {
                PositionBasedObjectInstance instance => history.CreateObjectTransformed(instance),
                GhostBlockInstance ghost => new TransformGhostBlockUndoInstance(history, ghost),
                _ => null
            };

            _dragStart = new DragStart(Position, (Selected as PositionBasedObjectInstance)?.Position ?? Vector3.Zero, GetAngles(Selected), GetScale(Selected));
            ActivateGizmo(picking);
        }

        /// <summary>Tells what the drag has changed since the press.</summary>
        /// <returns>The words, or <see langword="null"/> while no handle is dragged.</returns>
        internal string? DescribeDrag()
        {
            if (Drag is not { } drag || Selected is not { } selected)
                return null;

            if (drag.IsResize)
                return DescribeResize(drag.Outward, GetScale(selected) - _dragStart.Scale);

            char axis = "XYZ"[drag.Axis];

            if (drag.IsMove)
            {
                if (!DragAxes.IsWorld)
                    return $"Moved by {drag.Amount:0.##} along its own {axis}";

                // The position that the view writes beside the object counts Y downward.
                return drag.Mode == GizmoMode.TranslateY
                    ? $"Moved {(drag.Amount < 0.0f ? "down" : "up")} by {Math.Abs(drag.Amount):0.##}"
                    : $"Moved by {drag.Amount:0.##} along {axis}";
            }

            // The object turns and grows in steps, so the way of the pointer is not the one of the object.
            if (drag.IsTurn)
            {
                float turned = GetAngles(selected)[drag.Axis] - _dragStart.Angles[drag.Axis];
                turned -= MathF.Round(turned / 360.0f) * 360.0f;

                return $"Turned by {turned:0.##} degrees around {axis}";
            }

            return $"Scaled from {_dragStart.Scale.X:0.###} to {GetScale(selected).X:0.###}";
        }

        private static string DescribeResize(Vector3 outward, Vector3 change)
        {
            if (outward.X != 0.0f && outward.Z != 0.0f)
                return $"Size X changed by {change.X:0.##}, Z by {change.Z:0.##}";

            int axis = outward.X != 0.0f ? 0 : outward.Y != 0.0f ? 1 : 2;

            return $"Size {"XYZ"[axis]} changed by {change[axis]:0.##}";
        }

        // The turn around X, Y and Z in degrees, as the windows of the objects show it.
        private static Vector3 GetAngles(ObjectInstance? instance)
            => new((instance as IRotateableYX)?.RotationX ?? 0.0f, (instance as IRotateableY)?.RotationY ?? 0.0f, (instance as IRotateableYXRoll)?.Roll ?? 0.0f);

        private static Vector3 GetScale(ObjectInstance? instance) => instance switch
        {
            IScaleable scaleable => new Vector3(scaleable.Scale),
            ISizeable sizeable => sizeable.Size,
            ObjectGroup group when group.OfType<IScaleable>().FirstOrDefault() is { } member => new Vector3(member.Scale),
            _ => Vector3.One
        };

        protected override void GizmoDragged()
        {
            if (_undoStep is not { } step || !step.HasChanged())
                return;

            _undoStep = null;
            _history.Value.Push(step);
        }

        protected override void GizmoMove(Vector3 newPos)
        {
            if (Selected is not PositionBasedObjectInstance instance)
                return;

            Keys modifiers = KeyboardState.ModifierKeys;

            Vector3 precision = modifiers.HasFlag(Keys.Control) ? Vector3.Zero
                : modifiers.HasFlag(Keys.Shift) ? new Vector3(64.0f)
                : new Vector3(512.0f, 128.0f, 512.0f);

            if (Drag is { } drag && !DragAxes.IsWorld)
                (newPos, precision) = GetStepAlong(DragAxes[drag.Axis], newPos, precision, precision[drag.Axis]);

            // The place in the level has fewer digits than the one in the room, so only the way is taken from it: the axes that are not dragged stay exactly as they are.
            _transforms.Value.MoveTo(instance, instance.Position + (newPos - Position), precision, modifiers.HasFlag(Keys.Alt));
        }

        // The position on the way of an arrow that follows the object. Only an arrow along the grid can keep to it; any other one counts its steps from the press.
        private (Vector3 Position, Vector3 Precision) GetStepAlong(Vector3 direction, Vector3 position, Vector3 grid, float step)
        {
            for (int i = 0; i < 3; i++)
            {
                if (Math.Abs(direction[i]) > 0.99999f)
                {
                    Vector3 alongGrid = Position;
                    alongGrid[i] = position[i];
                    return (alongGrid, grid);
                }
            }

            float distance = Vector3.Dot(position - _dragStart.Position, direction);

            if (step > 0.0f)
                distance = MathF.Round(distance / step) * step;

            return (_dragStart.Position + direction * distance, Vector3.Zero);
        }

        private float RotationQuanization(bool smoothByDefault = true)
        {
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift))
                return 5.0f;
            else if (KeyboardState.ModifierKeys.HasFlag(Keys.Control))
                return smoothByDefault ? 45.0f : 0.0f;
            else
                return smoothByDefault ? 0.0f : 45.0f;
        }

        private float SizeQuantization()
        {
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift))
                return 128.0f;
            else if (KeyboardState.ModifierKeys.HasFlag(Keys.Control))
                return 1.0f;
            else
                return 512.0f;
        }

        private float ScaleQuantization()
        {
            if (KeyboardState.ModifierKeys.HasFlag(Keys.Shift))
                return 1.5f;
            else if (KeyboardState.ModifierKeys.HasFlag(Keys.Control))
                return 2.0f;
            else
                return 0.0f;
        }

        private bool DisableCustomRotation()
        {
            if (Selected is MoveableInstance obj)
            {
                return !TrCatalog.IsFreelyRotateable(_document.Value.Level.Settings.GameVersion, obj.WadObjectId.TypeId);
            }
            else
                return false;
        }

        private static bool HasStatic(ObjectInstance? selected)
            => selected is StaticInstance || (selected is ObjectGroup grp && grp.Any(o => o is StaticInstance));

        private bool DisableCustomScale(ObjectInstance? selected)
            => HasStatic(selected) && !_document.Value.Level.Settings.Engine.Objects.HasStaticScale;

        private bool SmoothRotationPreference => Selected is not (ObjectGroup or MoveableInstance or StaticInstance or VolumeInstance);

        protected override void GizmoRotateY(float newAngle)
            => TurnTo(RotationAxis.Y, newAngle);

        protected override void GizmoRotateX(float newAngle)
            => TurnTo(RotationAxis.X, -newAngle);

        protected override void GizmoRotateZ(float newAngle)
            => TurnTo(RotationAxis.Roll, newAngle);

        private void TurnTo(RotationAxis axis, float radians)
            => _transforms.Value.TurnTo(Selected, axis, (float)(radians * (180 / Math.PI)), RotationQuanization(SmoothRotationPreference), KeyboardState.ModifierKeys.HasFlag(Keys.Alt));

        protected override void GizmoScaleX(float scale)
            => ScaleTo(scale);

        protected override void GizmoScaleY(float scale)
            => ScaleTo(scale);

        protected override void GizmoScaleZ(float scale)
            => ScaleTo(scale);

        // An object with a scale gets the same one along all axes.
        private void ScaleTo(float scale)
        {
            switch (Selected)
            {
                case IScaleable scaleable:
                    _transforms.Value.ScaleTo(scaleable, scale, ScaleQuantization());
                    break;

                case ObjectGroup group:
                    foreach (IScaleable member in group.OfType<IScaleable>())
                        _transforms.Value.ScaleTo(member, scale, ScaleQuantization());

                    break;
            }
        }

        /// <inheritdoc/>
        protected override Vector3? BoxSize => (Selected as BoxVolumeInstance)?.Size;

        /// <inheritdoc/>
        protected override void GizmoResize(Vector3 outward, Vector3 distance)
        {
            if (Selected is not BoxVolumeInstance box)
                return;

            var start = (_dragStart.Scale, _dragStart.PositionInRoom);
            _transforms.Value.Resize(box, start, outward, distance, SizeQuantization(), KeyboardState.ModifierKeys.HasFlag(Keys.Alt));
        }

        protected override void GizmoMoveDelta(Vector3 delta)
        {
            if (Selected is GhostBlockInstance ghost)
                ghost.Move((int)(delta.Y / 256) * _document.Value.IncrementReference);
        }

        protected override Vector3 Position
        {
            get
            {
                ObjectInstance? selected = Selected;

                if (selected is GhostBlockInstance ghost)
                {
                    if (ghost.SelectedCorner.HasValue)
                        return ghost.GetHandlePosition(ghost.SelectedFloor, ghost.SelectedCorner.Value, ghost.SelectedHalf);
                    else
                        return new Vector3();
                }
                else if (selected is PositionBasedObjectInstance instance)
                {
                    if (instance.Room == null)
                        return new Vector3();
                    else
                        return instance.Position + instance.Room.WorldPos;
                }
                else
                    return new Vector3();
            }
        }

        protected override float RotationY => (float)(((IRotateableY)Selected!).RotationY * (Math.PI / 180));
        protected override float RotationX => (float)(((IRotateableYX)Selected!).RotationX * -(Math.PI / 180));
        protected override float RotationZ => (float)(((IRotateableYXRoll)Selected!).Roll * (Math.PI / 180));
        protected override Vector3 Scale
        {
            get
            {
                ObjectInstance? selected = Selected;

                if (selected is IScaleable scalable)
                    return new Vector3(scalable.Scale);
                else
                    return new Vector3(1.0f);
            }
        }

        private GizmoAxes DragAxes
            => ArrowsFollowTarget ? GizmoAxes.Of(TargetRotation) : GizmoAxes.World;

        /// <inheritdoc/>
        protected override Quaternion TargetRotation => Quaternion.CreateFromYawPitchRoll(
            (Selected as IRotateableY)?.GetRotationYRadians() ?? 0.0f,
            -(Selected as IRotateableYX)?.GetRotationXRadians() ?? 0.0f,
            (Selected as IRotateableYXRoll)?.GetRotationRollRadians() ?? 0.0f);

        /// <inheritdoc/>
        /// <remarks>A light that shines in all directions stores a turn too, which nothing shows.</remarks>
        protected override bool ArrowsFollowTarget
            => _view().GizmoArrowsFollowObject && Selected is IRotateableY and not LightInstance { Type: not (LightType.Sun or LightType.Spot) };

        /// <inheritdoc/>
        /// <remarks>The handles of the size stand on the arrows.</remarks>
        protected override bool ScaleFollowsTarget => ArrowsFollowTarget;

        protected override float CenterCubeSize => _view().GizmoCenterCubeSize;
        protected override float TranslationConeSize => _view().GizmoTranslationConeSize;
        protected override float Size => _view().GizmoSize / (Selected is GhostBlockInstance ? 2 : 1);
        protected override float ScaleCubeSize => _view().GizmoScaleCubeSize;
        protected override float LineThickness => _view().GizmoLineThickness;

        protected override GizmoOrientation Orientation => Selected is GhostBlockInstance { SelectedFloor: false } ? GizmoOrientation.UpsideDown : GizmoOrientation.Normal;

        protected override bool SupportTranslateX => Selected is PositionBasedObjectInstance;
        protected override bool SupportTranslateZ => Selected is PositionBasedObjectInstance;

        protected override bool SupportTranslateY => Selected is PositionBasedObjectInstance or GhostBlockInstance { SelectedCorner: not null };

        protected override bool SupportScale
        {
            get
            {
                ObjectInstance? selected = Selected;

                return (selected is IScaleable || (selected is ObjectGroup grp && grp.Any(o => o is IScaleable))) && !DisableCustomScale(selected);
            }
        }

        protected override bool SupportRotationY => Selected is IRotateableY;
        protected override bool SupportRotationX => Selected is IRotateableYX && !DisableCustomRotation();
        protected override bool SupportRotationZ => Selected is IRotateableYXRoll && !DisableCustomRotation();

        private readonly record struct DragStart(Vector3 Position, Vector3 PositionInRoom, Vector3 Angles, Vector3 Scale);
    }
}
