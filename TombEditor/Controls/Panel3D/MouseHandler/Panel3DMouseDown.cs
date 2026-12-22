#nullable enable

using Keys = TombLib.Input.EditorKey;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Drawing;
using System.Numerics;
using TombEditor.Commands;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D
    {
        private void OnMouseButtonDownLeft(Point location)
        {
            // Do picking on the scene
            bool skipObjectPicking = _editor.Mode == EditorMode.ObjectPlacement && _editor.Tool.Tool != EditorToolType.Selection && !ModifierKeys.HasFlag(Keys.Alt);
            var newPicking = DoPicking(GetRay(location.X, location.Y), _editor.Settings.Get(ViewportSettings.SelectObjectsInAnyRoom), skipObjectPicking);

            if (newPicking is PickingResultSector)
            {
                var newSectorPicking = (PickingResultSector)newPicking;

                // Move camera to selected sector
                if (_editor.Action is EditorActionRelocateCamera)
                {
                    if (newSectorPicking.Room != _editor.SelectedRoom)
                        _editor.SelectedRoom = newSectorPicking.Room;
                    MoveCameraToSector(newSectorPicking.Pos);
                    return;
                }

                // Ignore sector picking if it's not from current room.
                // Alternately, if room autoswitch is active, switch and select it.

                if (newSectorPicking.Room != _editor.SelectedRoom)
                {
                    if (_editor.Settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                        _editor.SelectedRoom = newSectorPicking.Room;
                    else
                        return;
                }

                // Place objects
                if (_editor.Action is IEditorActionPlace)
                {
                    var action = (IEditorActionPlace)_editor.Action;
                    EditorActions.PlaceObject(_editor.SelectedRoom, newSectorPicking.Pos, action.CreateInstance(_editor.Level, _editor.SelectedRoom));
                    _objectPlaced = true;
                    if (!action.ShouldBeActive)
                        _editor.Action = null;
                    return;
                }

                VectorInt2 pos = newSectorPicking.Pos;
                SectorPart picked = PickedPart(newSectorPicking);
                bool insideSelection = _editor.SelectedSectors.Valid && SectorSelectionGestures.IsSelected(_editor.SelectedSectors.Region, pos, picked);

                // Add the sector (or the picked half) to the selection or take it out; a drag goes on with the rectangle.
                if (SectorSelectionGestures.StartsMultiSelect(_editor.Mode, _editor.Tool.Tool, ModifierKeys, insideSelection))
                {
                    var drag = SectorRegionDrag.BeginAddOrRemove(_editor.SelectedSectors, pos, picked);
                    _sectorRegionDrag = drag;
                    _sectorClick = SectorClick.Begin(new Vector2(location.X, location.Y), pos, picked);
                    _editor.SelectedSectors = drag.SelectionAt(pos);
                    _doSectorSelection = true;
                    return;
                }

                // Handle face selection
                if (SectorSelectionGestures.ToolSelectsSectors(_editor.Mode, _editor.Tool.Tool) &&
                    (ModifierKeys == Keys.None || ModifierKeys == Keys.Control))
                {
                    if (!insideSelection)
                    {
                        // Select rectangle
                        if (_editor.Tool.Tool == EditorToolType.Selection && ModifierKeys.HasFlag(Keys.Control))
                        {
                            // Multiple object selection
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking);
                            _editor.HighlightedSectors = new SectorSelection { Start = pos, End = pos };
                        }
                        else
                        {
                            // Normal face selection: the picked half of a split sector until the press turns into a drag.
                            var click = SectorClick.Begin(new Vector2(location.X, location.Y), pos, picked);
                            _sectorClick = click;
                            _editor.SelectedSectors = click.Selection();
                        }
                        _doSectorSelection = true;
                        return;
                    }
                }

                // Act based on editor mode
                bool belongsToFloor = newSectorPicking.BelongsToFloor;

                switch (_editor.Mode)
                {
                    case EditorMode.Geometry:
                        if (_editor.Tool.Tool != EditorToolType.Selection && _editor.Tool.Tool != EditorToolType.PortalDigger)
                        {
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking);

                            if (_editor.Tool.Tool == EditorToolType.Brush || _editor.Tool.Tool == EditorToolType.Shovel)
                                _editor.UndoManager.PushGeometryChanged(_editor.SelectedRoom.AndAdjoiningRooms);
                            else if (_editor.Tool.Tool < EditorToolType.Drag)
                                _editor.UndoManager.PushGeometryChanged(_editor.SelectedRoom);

                            // HACK: Clear bulldozer's initial sector heights
                            if (_editor.Tool.Tool == EditorToolType.Flatten)
                                OnMouseMovedLeft(location);

                            if (!ModifierKeys.HasFlag(Keys.Alt) && !ModifierKeys.HasFlag(Keys.Shift) && _toolHandler.Process(pos.X, pos.Y))
                            {
                                if (_editor.Tool.Tool == EditorToolType.Smooth)
                                    EditorActions.SmoothSector(_editor.SelectedRoom, pos.X, pos.Y, belongsToFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS, _editor.IncrementReference);
                                else if (_editor.Tool.Tool < EditorToolType.Flatten)
                                {
                                    int increment =
                                        (_editor.Tool.Tool == EditorToolType.Shovel || (_editor.Tool.Tool == EditorToolType.Pencil && ModifierKeys.HasFlag(Keys.Control))) ^ belongsToFloor
                                        ? _editor.IncrementReference : -_editor.IncrementReference;

                                    SectorServices.For(_editor).EditGeometry(_editor.SelectedRoom,
                                        new RectangleInt2(pos, pos),
                                        ArrowType.EntireFace,
                                        belongsToFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS,
                                        increment,
                                        _editor.Tool.Tool is EditorToolType.Brush or EditorToolType.Shovel,
                                        false, false, true, true);
                                }
                            }
                        }
                        else if (_editor.Tool.Tool == EditorToolType.PortalDigger && _editor.SelectedSectors.Valid && _editor.SelectedSectors.Region.Contains(pos))
                        {
                            Room? newRoom = null;

                            if (newSectorPicking.IsVerticalPlane)
                            {
                                newRoom = EditorActions.CreateAdjoiningRoom(_editor.SelectedRoom,
                                    _editor.SelectedSectors,
                                    PortalInstance.GetOppositeDirection(PortalInstance.GetDirection(newSectorPicking.Face.GetDirection())), false,
                                    1, !ModifierKeys.HasFlag(Keys.Control));
                            }
                            else
                            {
                                newRoom = EditorActions.CreateAdjoiningRoom(_editor.SelectedRoom,
                                    _editor.SelectedSectors,
                                    newSectorPicking.BelongsToFloor ? PortalDirection.Floor : PortalDirection.Ceiling, false,
                                    ModifierKeys.HasFlag(Keys.Shift) ? _editor.IncrementReference : _editor.IncrementReference * 4, !ModifierKeys.HasFlag(Keys.Control),
                                    ModifierKeys.HasFlag(Keys.Alt));
                            }

                            if (newRoom != null)
                            {
                                if (!ModifierKeys.HasFlag(Keys.Control))
                                    _editor.HighlightedSectors = new SectorSelection() { Region = newRoom.LocalArea };
                                _toolHandler.Engage(location.X, location.Y, newSectorPicking, false, newRoom);

                                if (!ShowPortals && !ShowAllRooms)
                                    _editor.SendMessage("Parent is invisible. Turn on Draw Portals mode.", TombLib.Utils.PopupType.Info);
                            }
                            return;
                        }
                        break;

                    case EditorMode.Lighting:
                    case EditorMode.FaceEdit:

                        // Disable texturing in lighting mode, if option is set
                        if (_editor.Mode == EditorMode.Lighting &&
                            !View.AllowTexturingInLightingMode)
                            break;

                        // Do texturing
                        if (_editor.Tool.Tool != EditorToolType.Group && _editor.Tool.Tool != EditorToolType.GridPaint)
                        {
                            if (ModifierKeys == Keys.Shift)
                            {
                                EditorActions.RotateTexture(_editor.SelectedRoom, pos, newSectorPicking.Face);
                                break;
                            }
                            else if (ModifierKeys == Keys.Control)
                            {
                                EditorActions.MirrorTexture(_editor.SelectedRoom, pos, newSectorPicking.Face);
                                break;
                            }
                        }

                        if (ModifierKeys.HasFlag(Keys.Alt))
                        {
                            EditorActions.PickTexture(_editor.SelectedRoom, pos, newSectorPicking.Face);
                        }
                        else if (_editor.Tool.Tool == EditorToolType.GridPaint && !_editor.HighlightedSectors.Empty)
                        {
                            new FaceTexturing(_editor).TexturizeGroup(_editor.SelectedRoom,
                                _editor.HighlightedSectors,
                                _editor.SelectedSectors,
                                _editor.SelectedTexture,
                                newSectorPicking.Face,
                                ModifierKeys.HasFlag(Keys.Control),
                                !ModifierKeys.HasFlag(Keys.Shift));
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking, false);
                        }
                        else if (_editor.SelectedSectors.Valid && _editor.SelectedSectors.Region.Contains(pos) || _editor.SelectedSectors.Empty)
                        {
                            switch (_editor.Tool.Tool)
                            {
                                case EditorToolType.Fill:
                                    if (newSectorPicking.IsFloorHorizontalPlane)
                                        new FaceTexturing(_editor).TexturizeAll(_editor.SelectedRoom, _editor.SelectedSectors, _editor.SelectedTexture, SectorFaceType.Floor);
                                    else if (newSectorPicking.IsCeilingHorizontalPlane)
                                        new FaceTexturing(_editor).TexturizeAll(_editor.SelectedRoom, _editor.SelectedSectors, _editor.SelectedTexture, SectorFaceType.Ceiling);
                                    else if (newSectorPicking.IsVerticalPlane)
                                        new FaceTexturing(_editor).TexturizeAll(_editor.SelectedRoom, _editor.SelectedSectors, _editor.SelectedTexture, SectorFaceType.Wall);
                                    break;

                                case EditorToolType.Group:
                                    if (_editor.SelectedSectors.Valid)
                                        new FaceTexturing(_editor).TexturizeGroup(_editor.SelectedRoom,
                                            _editor.SelectedSectors,
                                            _editor.SelectedSectors,
                                            _editor.SelectedTexture,
                                            newSectorPicking.Face,
                                            ModifierKeys.HasFlag(Keys.Control),
                                            !ModifierKeys.HasFlag(Keys.Shift));
                                    break;

                                case EditorToolType.Brush:
                                case EditorToolType.Pencil:
                                    new FaceTexturing(_editor).ApplyTexture(_editor.SelectedRoom, pos, newSectorPicking.Face, _editor.SelectedTexture);
                                    _toolHandler.Engage(location.X, location.Y, newSectorPicking, false);
                                    break;

                                default:
                                    break;
                            }

                        }
                        break;

                    case EditorMode.ObjectPlacement:
                        if (_editor.Tool.Tool != EditorToolType.Selection)
                            HandleObjectPlacementMouseDown(location);
                        break;
                }
            }
            else if (newPicking is PickingResultGizmo gizmoPicking)
            {
                if (_editor.SelectedObject is PositionBasedObjectInstance)
                    _editor.UndoManager.PushObjectTransformed((PositionBasedObjectInstance)_editor.SelectedObject);
                else if (_editor.SelectedObject is GhostBlockInstance)
                    _editor.UndoManager.PushGhostBlockTransformed((GhostBlockInstance)_editor.SelectedObject);

                // Set gizmo axis
                // A gizmo picking comes only from the gizmo, so the gizmo exists here.
                _gizmo?.ActivateGizmo(gizmoPicking);
                _gizmoEnabled = true;
            }
            else if (newPicking is PickingResultObject)
            {
                var obj = ((PickingResultObject)newPicking).ObjectInstance;

                if (obj.Room != _editor.SelectedRoom && _editor.Settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                    _editor.SelectedRoom = obj.Room;

                // Auto-bookmark any object
                if (_editor.Settings.Get(ViewportSettings.AutoBookmarkSelectedObject) && !(obj is ImportedGeometryInstance) && !ModifierKeys.HasFlag(Keys.Alt))
                    EditorActions.BookmarkObject(obj);

                if (ModifierKeys.HasFlag(Keys.Alt)) // Pick item or imported geo without selection
                {
                    if (obj is ItemInstance itemInstance)
                    {
                        var wadObj = itemInstance.ItemType.ToIWadObject(_editor.Level.Settings);
                        if (wadObj != null)
                            _editor.ChosenItems = new[] { wadObj };
                    }
                    else if (obj is ImportedGeometryInstance geoInstance)
                    {
                        _editor.ChosenItems = new IWadObject[] { geoInstance.Model };
                    }
                }
                else if (!ModifierKeys.HasFlag(Keys.Control)) // User is not attempting to multi-select
                {
                    // Animate objects about to be selected
                    if (_editor.SelectedObject != obj && obj is GhostBlockInstance && _editor.Settings.Get(ViewportSettings.AnimateGhostBlockUnfolding))
                        _movementTimer.Animate(AnimationMode.GhostBlockUnfold, 0.4f);

                    // Also for the object that is selected already: the objects that are selected beside it are deselected.
                    _editor.SelectedObject = obj;
                }
                else if (_editor.SelectedObject != obj) // User is attempting to multi-select
                {
                    EditorActions.MultiSelect(obj);
                }

                if (obj is ItemInstance || obj is CameraInstance || obj is SinkInstance)
                    _dragObjectPicked = true; // Prepare for drag-n-drop

                if (obj is ISpatial)
                {
                    // An object was picked, so the editor has a level, and the editor and this view share one session host.
                    LevelSession session = _sessions.Current
                        ?? throw new InvalidOperationException("The 3D view has no level session: the editor and the view must share one level session host.");

                    session.Services.GetRequiredService<ISelectionService>().NoteObjectSelected();
                }
            }
            else if (newPicking == null)
            {
                // Click outside room; if mouse is released without action, unselect all
                _noSelectionConfirm = true;
                _startMousePosition = location;
            }
        }

        private void OnMouseButtonDownRight(Point location)
        {
            _startMousePosition = location;
        }

        // The part of a sector that a click picks: the half of a split sector under the pointer when the option asks for halves, else the whole sector.
        private SectorPart PickedPart(PickingResultSector picking)
        {
            if (!_editor.Settings.Get(ViewportSettings.SelectSplitSectorHalves))
                return SectorPart.Whole;

            return SectorHalf.FromFace(picking.Room.Sectors[picking.Pos.X, picking.Pos.Y], picking.Face);
        }
    }
}
