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

            ActivateGizmo(picking);
        }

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

            _transforms.Value.MoveTo(instance, newPos - instance.Room.WorldPos, precision, modifiers.HasFlag(Keys.Alt));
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
            => ScaleTo(scale, static (size, edge) => size with { X = edge });

        protected override void GizmoScaleY(float scale)
            => ScaleTo(scale, static (size, edge) => size with { Y = edge });

        protected override void GizmoScaleZ(float scale)
            => ScaleTo(scale, static (size, edge) => size with { Z = edge });

        // An object with a scale gets the same one along all axes; one with a size changes along the dragged axis alone.
        private void ScaleTo(float scale, Func<Vector3, float, Vector3> setEdge)
        {
            switch (Selected)
            {
                case IScaleable scaleable:
                    _transforms.Value.ScaleTo(scaleable, scale, ScaleQuantization());
                    break;

                case ISizeable sizeable:
                    _transforms.Value.ResizeTo(sizeable, setEdge(sizeable.Size, scale), SizeQuantization());
                    break;

                case ObjectGroup group:
                    foreach (IScaleable member in group.OfType<IScaleable>())
                        _transforms.Value.ScaleTo(member, scale, ScaleQuantization());

                    break;
            }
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
                else if (selected is ISizeable sizeable)
                    return sizeable.Size;
                else
                    return new Vector3(1.0f);
            }
        }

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

                return (selected is IScaleable or ISizeable || (selected is ObjectGroup grp && grp.Any(o => o is IScaleable))) && !DisableCustomScale(selected);
            }
        }

        protected override bool SupportRotationY => Selected is IRotateableY;
        protected override bool SupportRotationX => Selected is IRotateableYX && !DisableCustomRotation();
        protected override bool SupportRotationZ => Selected is IRotateableYXRoll && !DisableCustomRotation();
    }
}
