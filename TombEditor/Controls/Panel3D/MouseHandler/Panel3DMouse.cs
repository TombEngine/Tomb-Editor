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
using TombEditor.LevelFiles;
using TombEditor.Selection;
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
                ISelectionService selection = _selection.Value;

                selection.SelectSectors(SectorSelection.None);
                selection.SelectObject(null);

                // It gets already set on MouseMove, but it's better
                // to prevent obscure errors and unwanted behavior later on.

                _noSelectionConfirm = false;
            }

            EndGesture();
            EndTools();
        }

        protected override void OnPointerCanceled()
        {
            _rightClickPending = false;
            _noSelectionConfirm = false;
            _objectPlaced = false;
            _pressedVolume = null;
            CancelGesture();
            AnnounceDraggedGhostBlock(); // The ghost block stays where the drag left it.
            EndTools();
        }

        private void EndTools()
        {
            _gizmoEnabled = false;
            _brushDirection.Angle = null;
            _gizmo?.MouseUp();
            Invalidate();
        }
        private void OnMouseButtonDown(MouseButtons button, Point location, int clicks)
        {
            if (MovePointer(null))
                Invalidate();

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

            _objectPlaced = false;
            CancelGesture();

            switch (button)
            {
                case MouseButtons.Left:
                    OnMouseButtonDownLeft(location, clicks);
                    break;

                case MouseButtons.Right:
                    OnMouseButtonDownRight(location);
                    break;
            }
        }

        private void OnMouseMoved(MouseButtons button, Point location)
        {
            _isPointerOver = true;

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

            // While a frame with another camera is still to come, the search below sees the old one, and that frame has to search again.
            bool isPointedVolumeOld = _isPointedVolumeOld;

            if (MovePointer(button == MouseButtons.None ? location : null))
                redrawWindow = true;

            if (redrawWindow)
            {
                Invalidate();
                _isPointedVolumeOld = isPointedVolumeOld; // The redraw for the move itself needs no other search.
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

            Camera.Zoom(-delta * _settings.Get(ViewportSettings.NavigationSpeedMouseWheelZoom));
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
            var filesToProcess = _droppedFiles.Open(e, this);

            if (filesToProcess == 0)
                return;

            Point loc = PointToClient(new Point(e.X, e.Y));

            if (filesToProcess > 0 && DropForExtensions(DroppedFiles.GetFiles(e)!, loc) == filesToProcess)
                return;

            // Now try to put data on pointed sector
            PickingResult newPicking = DoPicking(GetRay(loc.X, loc.Y), _settings.Get(ViewportSettings.AutoswitchCurrentRoom));

            if (newPicking is PickingResultSector)
            {
                var newSectorPicking = (PickingResultSector)newPicking;

                // Switch room if needed
                SelectRoom(newSectorPicking.Room);

                Room room = _selection.Value.Room!;
                LevelSettings settings = _document.Value.Level.Settings;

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
                        instance = ItemInstance.FromItemType(new ItemType(((WadMoveable)obj).Id, settings));
                    else if (obj is WadStatic)
                        instance = ItemInstance.FromItemType(new ItemType(((WadStatic)obj).Id, settings));

                    // Put item from object browser
                    if (instance != null)
                        _edits.Placement.Place(instance, room, newSectorPicking.Pos);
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
                            instance = ItemInstance.FromItemType(new ItemType(moveable.Id, settings));
                        else if (wadObj is WadStatic staticMesh)
                            instance = ItemInstance.FromItemType(new ItemType(staticMesh.Id, settings));

                        if (instance != null)
                            instances.Add(instance);
                    }

                    if (instances.Count == 1)
                        _edits.Placement.Place(instances[0], room, newSectorPicking.Pos);
                    else if (instances.Count > 1)
                        _edits.Placement.Place(new ObjectGroup(instances), room, newSectorPicking.Pos);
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

                        _edits.GeometryFiles.Place(this, newSectorPicking.Pos, file);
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
            else if (DroppedFiles.AreSupported(e, true) || (DroppedFiles.GetFiles(e) is { } files && _extensionDrops.TakesAny(files)))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }
    }
}
