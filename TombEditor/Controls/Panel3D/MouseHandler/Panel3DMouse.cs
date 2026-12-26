#nullable enable

using DataFormats = System.Windows.DataFormats;
using DragDropEffects = TombLib.Input.TransferEffects;
using DragEventArgs = TombLib.Input.PointerDragEventArgs;
using Keys = TombLib.Input.EditorKey;
using MouseButtons = TombLib.Input.PointerButtons;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.LevelFiles;
using TombEditor.LevelResources;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Input;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        private const float RightClickThresholdSquared = 4.0f * 4.0f;
        private bool _rightClickPending;

        private void OnMouseButtonUp(MouseButtons button, Point location)
        {
            if (_viewport.FlyMode)
                return;

            _lastMousePosition = location;

            if ((PressedButtons & MouseButtons.Left) != 0)
                return;

            switch (button)
            {
                case MouseButtons.Left:
                    OnMouseButtonUpLeft(location);
                    break;

                case MouseButtons.Right when _rightClickPending:
                    _rightClickPending = false;
                    OnMouseButtonUpRight(location);
                    break;
            }

            // Click outside room
            if (_noSelectionConfirm)
            {
                _editor.SelectedSectors = SectorSelection.None;
                _editor.SelectedObject = null;

                // It gets already set on MouseMove, but it's better
                // to prevent obscure errors and unwanted behavior later on.

                _noSelectionConfirm = false;
            }

            EndGesture();
        }

        protected override void OnPointerCanceled()
        {
            _rightClickPending = false;
            _noSelectionConfirm = false;
            _objectPlaced = false;
            EndGesture();
        }

        private void EndGesture()
        {
            _toolHandler?.Disengage();
            _doSectorSelection = false;
            _sectorRegionDrag = null;
            _sectorClick = null;
            _gizmoEnabled = false;
            _dragObjectMoved = false;
            _dragObjectPicked = false;
            HandleBrushMouseUp();
            _gizmo?.MouseUp();
            Invalidate();
        }
        private void OnMouseButtonDown(MouseButtons button, Point location)
        {
            if (_viewport.FlyMode || _viewport.CameraPreview != CameraPreviewType.None)
            {
                CancelPointer();

                if (_viewport.CameraPreview != CameraPreviewType.None)
                    ToggleCameraPreview(false);

                return;
            }

            _lastMousePosition = location;
            _rightClickPending = button == MouseButtons.Right && PressedButtons == MouseButtons.Right;

            // Secondary buttons must leave the active selection or placement gesture intact.
            if (button != MouseButtons.Left && (PressedButtons & MouseButtons.Left) != 0)
                return;

            _doSectorSelection = false;
            _sectorRegionDrag = null;
            _sectorClick = null;
            _objectPlaced = false;

            switch (button)
            {
                case MouseButtons.Left:
                    OnMouseButtonDownLeft(location);
                    break;

                case MouseButtons.Right:
                    OnMouseButtonDownRight(location);
                    break;
            }
        }

        private void OnMouseMoved(MouseButtons button, Point location)
        {
            if (_viewport.FlyMode || _viewport.CameraPreview != CameraPreviewType.None)
                return;

            // Reset internal bool for deselection
            var distance = new Vector2(_startMousePosition.X, _startMousePosition.Y) - new Vector2(location.X, location.Y);

            if (distance.LengthSquared() >= RightClickThresholdSquared)
                _rightClickPending = false;

            if (distance.LengthSquared() > 8.0f * 8.0f)
                _noSelectionConfirm = false;

            bool redrawWindow = false;

            switch (button)
            {
                case MouseButtons.Left:
                    redrawWindow = OnMouseMovedLeft(location);
                    break;

                case MouseButtons.Right:
                    redrawWindow = OnMouseMovedRight(location, ModifierKeys.HasFlag(Keys.Shift));
                    break;

                case MouseButtons.Middle:
                    redrawWindow = OnMouseMovedRight(location, true);
                    break;

                default:
                    redrawWindow = OnMouseMovedNone(location);
                    break;
            }

            if (!redrawWindow && _gizmo is not null)
            {
                // Hover effect on gizmo
                redrawWindow = CanUseGizmo()
                    ? _gizmo.GizmoUpdateHoverEffect(_gizmo.DoPicking(GetRay(location.X, location.Y)))
                    : _gizmo.GizmoUpdateHoverEffect(null);
            }

            if (redrawWindow)
            {
                Invalidate();
                Update(); // Magic fix for gizmo stiffness!
            }

            _lastMousePosition = location;
        }

        private void OnMouseDoubleClicked(MouseButtons button, Point location)
        {
            _objectPlaced = false;

            switch (button)
            {
                case MouseButtons.Left:
                    OnMouseDoubleClickedLeft(location);
                    break;

                case MouseButtons.Right:
                    OnMouseDoubleClickedRight(location);
                    break;
            }
        }

        private void OnMouseWheelScroll(int delta, Point location)
        {
            if (_viewport.FlyMode || _viewport.CameraPreview != CameraPreviewType.None)
                return;

            if (_movementTimer.Animating)
                return;

            if (HandleBrushWheelScroll(delta, location, ModifierKeys))
                return;

            Camera.Zoom(-delta * _editor.Settings.Get(ViewportSettings.NavigationSpeedMouseWheelZoom));
            Invalidate();
        }

        private void OnMouseEntered()
        {
            // Hover only focuses the viewport while its owner is already active.
            if (!Focused && GetForegroundWindow() == GetAncestor(Handle, GA_ROOT) && HoverFocus.MayTake(this))
            {
                Focus(); // Enable keyboard interaction
                _viewport.HideSelection(false); // Restore hidden selection, if any
            }
        }

        private void OnMouseDragAndDrop(DragEventArgs e)
        {
            // Check if we are done with all common file tasks
            var filesToProcess = DroppedFiles.Open(_editor, e, this);

            if (filesToProcess == 0)
                return;

            // Now try to put data on pointed sector
            Point loc = PointToClient(new Point(e.X, e.Y));
            PickingResult newPicking = DoPicking(GetRay(loc.X, loc.Y), _editor.Settings.Get(ViewportSettings.AutoswitchCurrentRoom));

            if (newPicking is PickingResultSector)
            {
                var newSectorPicking = (PickingResultSector)newPicking;

                // Switch room if needed
                if (newSectorPicking.Room != _editor.SelectedRoom)
                    _editor.SelectedRoom = newSectorPicking.Room;

                // Check for a single IWadObject.
                var obj = e.Data.GetData(e.Data.GetFormats()[0]) as IWadObject;

                // Check for multiple IWadObject[] (multi-selection drag from Content Browser).
                var objArray = e.Data.GetData(e.Data.GetFormats()[0]) as IWadObject[];

                if (obj != null)
                {
                    PositionBasedObjectInstance instance = null;

                    if (obj is ImportedGeometry)
                        instance = new ImportedGeometryInstance { Model = (ImportedGeometry)obj };
                    else if (obj is WadMoveable)
                        instance = ItemInstance.FromItemType(new ItemType(((WadMoveable)obj).Id, _editor?.Level?.Settings));
                    else if (obj is WadStatic)
                        instance = ItemInstance.FromItemType(new ItemType(((WadStatic)obj).Id, _editor?.Level?.Settings));

                    // Put item from object browser
                    if (instance != null)
                        ObjectPlacement.Place(_editor, instance, _editor.SelectedRoom, newSectorPicking.Pos);
                }
                else if (objArray != null && objArray.Length > 0)
                {
                    // Build a list of instances for all dragged wad objects
                    var instances = new List<PositionBasedObjectInstance>();
                    foreach (var wadObj in objArray)
                    {
                        PositionBasedObjectInstance instance = null;

                        if (wadObj is ImportedGeometry importedGeo)
                            instance = new ImportedGeometryInstance { Model = importedGeo };
                        else if (wadObj is WadMoveable moveable)
                            instance = ItemInstance.FromItemType(new ItemType(moveable.Id, _editor?.Level?.Settings));
                        else if (wadObj is WadStatic staticMesh)
                            instance = ItemInstance.FromItemType(new ItemType(staticMesh.Id, _editor?.Level?.Settings));

                        if (instance != null)
                            instances.Add(instance);
                    }

                    if (instances.Count == 1)
                        ObjectPlacement.Place(_editor, instances[0], _editor.SelectedRoom, newSectorPicking.Pos);
                    else if (instances.Count > 1)
                        ObjectPlacement.Place(_editor, new ObjectGroup(instances), _editor.SelectedRoom, newSectorPicking.Pos);
                }
                else if (filesToProcess != -1)
                {
                    // Try to put custom geometry files, if any
                    List<string> files = ((string[])e.Data.GetData(DataFormats.FileDrop)).ToList();

                    foreach (var file in files)
                    {
                        if (!BaseGeometryImporter.FileExtensions.Matches(file))
                            continue;

                        if (!file.IsANSI())
                        {
                            UserDialogs.NonANSIFilePathError(this);
                            continue;
                        }

                        _editor.Service<ImportedGeometryFiles>().Place(this, newSectorPicking.Pos, file);
                    }
                }
            }
        }

        private void OnMouseDragEntered(DragEventArgs e)
        {
            if (e.Data.GetData(e.Data.GetFormats()[0]) as IWadObject != null)
                e.Effect = DragDropEffects.Copy;
            else if (e.Data.GetData(e.Data.GetFormats()[0]) as IWadObject[] != null)
                e.Effect = DragDropEffects.Copy;
            else if (DroppedFiles.AreSupported(e, true))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }
    }
}
