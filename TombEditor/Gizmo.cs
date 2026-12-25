#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Linq;
using System.Numerics;
using TombEditor.Controls.Panel3D;
using TombEditor.Objects;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Wad.Catalog;
using TombLib.WPF.Input;

namespace TombEditor
{
    public class Gizmo : BaseGizmo
    {
        private readonly Editor _editor;
        private readonly Func<Panel3DSettings> _view;

        // What the drag changes, as it was at the press; null once the drag has pushed it.
        private EditorUndoRedoInstance? _undoStep;

        internal Gizmo(Editor editor, Func<Panel3DSettings> view)
        {
            _editor = editor;
            _view = view;
        }

        // The edits of the open level, asked for at each use: the gizmo outlives the level.
        private ObjectTransforms Transforms
            => _editor.Service<ObjectTransforms>();

        /// <summary>Starts a drag of the selected object. The drag is one undo step, which is pushed when the object changes for the first time: a click on the gizmo leaves none.</summary>
        /// <param name="picking">The picked part of the gizmo.</param>
        internal void BeginDrag(PickingResultGizmo picking)
        {
            _undoStep = _editor.SelectedObject switch
            {
                PositionBasedObjectInstance instance => _editor.UndoManager.CreateObjectTransformed(instance),
                GhostBlockInstance ghost => new TransformGhostBlockUndoInstance(_editor.UndoManager, ghost),
                _ => null
            };

            ActivateGizmo(picking);
        }

        protected override void GizmoDragged()
        {
            if (_undoStep is not { } step || !step.HasChanged())
                return;

            _undoStep = null;
            _editor.UndoManager.Push(step);
        }

        protected override void GizmoMove(Vector3 newPos)
        {
            if (_editor.SelectedObject is not PositionBasedObjectInstance instance)
                return;

            Keys modifiers = KeyboardState.ModifierKeys;

            Vector3 precision = modifiers.HasFlag(Keys.Control) ? Vector3.Zero
                : modifiers.HasFlag(Keys.Shift) ? new Vector3(64.0f)
                : new Vector3(512.0f, 128.0f, 512.0f);

            Transforms.MoveTo(instance, newPos - instance.Room.WorldPos, precision, modifiers.HasFlag(Keys.Alt));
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
            if (_editor.SelectedObject is MoveableInstance obj)
            {
                return !TrCatalog.IsFreelyRotateable(_editor.Level.Settings.GameVersion, obj.WadObjectId.TypeId);
            }
            else
                return false;
        }

        private bool DisableCustomScale => (_editor.SelectedObject is StaticInstance || (_editor.SelectedObject is ObjectGroup grp && grp.Any(o => o is StaticInstance))) &&
                                           !_editor.Level.Settings.Engine.Objects.HasStaticScale;

        private bool SmoothRotationPreference => !(_editor.SelectedObject is ObjectGroup ||
                                                   _editor.SelectedObject is MoveableInstance ||
                                                   _editor.SelectedObject is StaticInstance ||
                                                   _editor.SelectedObject is VolumeInstance);

        protected override void GizmoRotateY(float newAngle)
            => TurnTo(RotationAxis.Y, newAngle);

        protected override void GizmoRotateX(float newAngle)
            => TurnTo(RotationAxis.X, -newAngle);

        protected override void GizmoRotateZ(float newAngle)
            => TurnTo(RotationAxis.Roll, newAngle);

        private void TurnTo(RotationAxis axis, float radians)
            => Transforms.TurnTo(_editor.SelectedObject, axis, (float)(radians * (180 / Math.PI)), RotationQuanization(SmoothRotationPreference), KeyboardState.ModifierKeys.HasFlag(Keys.Alt));

        protected override void GizmoScaleX(float scale)
            => ScaleTo(scale, static (size, edge) => size with { X = edge });

        protected override void GizmoScaleY(float scale)
            => ScaleTo(scale, static (size, edge) => size with { Y = edge });

        protected override void GizmoScaleZ(float scale)
            => ScaleTo(scale, static (size, edge) => size with { Z = edge });

        // An object with a scale gets the same one along all axes; one with a size changes along the dragged axis alone.
        private void ScaleTo(float scale, Func<Vector3, float, Vector3> setEdge)
        {
            switch (_editor.SelectedObject)
            {
                case IScaleable scaleable:
                    Transforms.ScaleTo(scaleable, scale, ScaleQuantization());
                    break;

                case ISizeable sizeable:
                    Transforms.ResizeTo(sizeable, setEdge(sizeable.Size, scale), SizeQuantization());
                    break;

                case ObjectGroup group:
                    foreach (IScaleable member in group.OfType<IScaleable>())
                        Transforms.ScaleTo(member, scale, ScaleQuantization());

                    break;
            }
        }

        protected override void GizmoMoveDelta(Vector3 delta)
        {
            if (_editor.SelectedObject is GhostBlockInstance)
                ((GhostBlockInstance)_editor.SelectedObject).Move((int)(delta.Y / 256) * _editor.IncrementReference);
        }

        protected override Vector3 Position
        {
            get
            {
                if (_editor.SelectedObject is GhostBlockInstance)
                {
                    var ghost = (GhostBlockInstance)_editor.SelectedObject;

                    if (ghost.SelectedCorner.HasValue)
                        return ghost.GetHandlePosition(ghost.SelectedFloor, ghost.SelectedCorner.Value, ghost.SelectedHalf);
                    else
                        return new Vector3();
                }
                else if (_editor.SelectedObject is PositionBasedObjectInstance)
                {
                    if (_editor.SelectedObject.Room == null)
                        return new Vector3();
                    else
                        return ((PositionBasedObjectInstance)_editor.SelectedObject).Position + _editor.SelectedObject.Room.WorldPos;
                }
                else
                    return new Vector3();
            }
        }

        protected override float RotationY => (float)(((IRotateableY)_editor.SelectedObject).RotationY * (Math.PI / 180));
        protected override float RotationX => (float)(((IRotateableYX)_editor.SelectedObject).RotationX * -(Math.PI / 180));
        protected override float RotationZ => (float)(((IRotateableYXRoll)_editor.SelectedObject).Roll * (Math.PI / 180));
        protected override Vector3 Scale
        {
            get
            {
                if (_editor.SelectedObject is IScaleable scalable)
                    return new Vector3(scalable.Scale);
                else if (_editor.SelectedObject is ISizeable sizeable)
                    return sizeable.Size;
                else
                    return new Vector3(1.0f);
            }
        }

        protected override float CenterCubeSize => _view().GizmoCenterCubeSize;
        protected override float TranslationConeSize => _view().GizmoTranslationConeSize;
        protected override float Size => _view().GizmoSize / (_editor.SelectedObject is GhostBlockInstance ? 2 : 1);
        protected override float ScaleCubeSize => _view().GizmoScaleCubeSize;
        protected override float LineThickness => _view().GizmoLineThickness;

        protected override GizmoOrientation Orientation => (_editor.SelectedObject is GhostBlockInstance &&
                                                           !((GhostBlockInstance)_editor.SelectedObject).SelectedFloor) ? GizmoOrientation.UpsideDown : GizmoOrientation.Normal;

        protected override bool SupportTranslateX => _editor.SelectedObject is PositionBasedObjectInstance;
        protected override bool SupportTranslateZ => _editor.SelectedObject is PositionBasedObjectInstance;

        protected override bool SupportTranslateY => _editor.SelectedObject is PositionBasedObjectInstance ||
                                                    (_editor.SelectedObject is GhostBlockInstance && ((GhostBlockInstance)_editor.SelectedObject).SelectedCorner.HasValue);

        protected override bool SupportScale => (_editor.SelectedObject is IScaleable || _editor.SelectedObject is ISizeable ||
                                                 (_editor.SelectedObject is ObjectGroup grp && grp.Any(o => o is IScaleable))) && !DisableCustomScale;

        protected override bool SupportRotationY => _editor.SelectedObject is IRotateableY;
        protected override bool SupportRotationX => _editor.SelectedObject is IRotateableYX && !DisableCustomRotation();
        protected override bool SupportRotationZ => _editor.SelectedObject is IRotateableYXRoll && !DisableCustomRotation();
    }
}
