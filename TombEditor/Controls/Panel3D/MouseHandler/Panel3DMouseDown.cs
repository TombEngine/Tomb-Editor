#nullable enable

using Keys = TombLib.Input.EditorKey;
using System.Drawing;
using System.Numerics;
using TombEditor.Commands;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Notifications;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Settings;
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
    internal partial class Panel3D
    {
        private void OnMouseButtonDownLeft(Point location)
        {
            // Do picking on the scene
            bool skipObjectPicking = _modes.Mode == EditorMode.ObjectPlacement && _modes.Tool.Tool != EditorToolType.Selection && !ModifierKeys.HasFlag(Keys.Alt);
            var newPicking = DoPicking(GetRay(location.X, location.Y), _settings.Get(ViewportSettings.SelectObjectsInAnyRoom), skipObjectPicking);

            ISelectionService selection = _selection.Value;

            if (newPicking is PickingResultSector)
            {
                var newSectorPicking = (PickingResultSector)newPicking;

                // Move camera to selected sector
                if (_modes.Action is EditorActionRelocateCamera)
                {
                    SelectRoom(newSectorPicking.Room);
                    MoveCameraToSector(newSectorPicking.Pos);
                    return;
                }

                // Ignore sector picking if it's not from current room.
                // Alternately, if room autoswitch is active, switch and select it.

                if (newSectorPicking.Room != selection.Room)
                {
                    if (_settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                        SelectRoom(newSectorPicking.Room);
                    else
                        return;
                }

                Room room = selection.Room!;

                // Place objects
                if (_modes.Action is IEditorActionPlace action)
                {
                    _edits.Placement.Place(action, room, newSectorPicking.Pos);
                    _objectPlaced = true;
                    if (!action.ShouldBeActive)
                        _modes.SetAction(null);
                    return;
                }

                VectorInt2 pos = newSectorPicking.Pos;
                SectorPart picked = PickedPart(newSectorPicking);
                bool insideSelection = selection.Sectors.Valid && SectorSelectionGestures.IsSelected(selection.Sectors.Region, pos, picked);

                // Add the sector (or the picked half) to the selection or take it out; a drag goes on with the rectangle.
                if (SectorSelectionGestures.StartsMultiSelect(_modes.Mode, _modes.Tool.Tool, ModifierKeys, insideSelection))
                {
                    var drag = SectorRegionDrag.BeginAddOrRemove(selection.Sectors, pos, picked);
                    _sectorRegionDrag = drag;
                    _sectorClick = SectorClick.Begin(new Vector2(location.X, location.Y), pos, picked);
                    selection.SelectSectors(drag.SelectionAt(pos));
                    _doSectorSelection = true;
                    return;
                }

                // Handle face selection
                if (SectorSelectionGestures.ToolSelectsSectors(_modes.Mode, _modes.Tool.Tool) &&
                    (ModifierKeys == Keys.None || ModifierKeys == Keys.Control))
                {
                    if (!insideSelection)
                    {
                        // Select rectangle
                        if (_modes.Tool.Tool == EditorToolType.Selection && ModifierKeys.HasFlag(Keys.Control))
                        {
                            // Multiple object selection
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking);
                            selection.HighlightSectors(new SectorSelection { Start = pos, End = pos });
                        }
                        else
                        {
                            // Normal face selection: the picked half of a split sector until the press turns into a drag.
                            var click = SectorClick.Begin(new Vector2(location.X, location.Y), pos, picked);
                            _sectorClick = click;
                            selection.SelectSectors(click.Selection());
                        }
                        _doSectorSelection = true;
                        return;
                    }
                }

                // Act based on editor mode
                bool belongsToFloor = newSectorPicking.BelongsToFloor;

                switch (_modes.Mode)
                {
                    case EditorMode.Geometry:
                        if (_modes.Tool.Tool != EditorToolType.Selection && _modes.Tool.Tool != EditorToolType.PortalDigger)
                        {
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking);

                            if (_modes.Tool.Tool == EditorToolType.Brush || _modes.Tool.Tool == EditorToolType.Shovel)
                                _undo.Value.PushGeometryChanged(room.AndAdjoiningRooms);
                            else if (_modes.Tool.Tool < EditorToolType.Drag)
                                _undo.Value.PushGeometryChanged(room);

                            // HACK: Clear bulldozer's initial sector heights
                            if (_modes.Tool.Tool == EditorToolType.Flatten)
                                OnMouseMovedLeft(location);

                            if (!ModifierKeys.HasFlag(Keys.Alt) && !ModifierKeys.HasFlag(Keys.Shift) && _toolHandler.Process(pos.X, pos.Y))
                            {
                                if (_modes.Tool.Tool == EditorToolType.Smooth)
                                    _edits.Gestures.Smooth(room, pos.X, pos.Y, belongsToFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS, _document.Value.IncrementReference, record: true);
                                else if (_modes.Tool.Tool < EditorToolType.Flatten)
                                {
                                    int increment =
                                        (_modes.Tool.Tool == EditorToolType.Shovel || (_modes.Tool.Tool == EditorToolType.Pencil && ModifierKeys.HasFlag(Keys.Control))) ^ belongsToFloor
                                        ? _document.Value.IncrementReference : -_document.Value.IncrementReference;

                                    _edits.Sectors.EditGeometry(room,
                                        new RectangleInt2(pos, pos),
                                        ArrowType.EntireFace,
                                        belongsToFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS,
                                        increment,
                                        _modes.Tool.Tool is EditorToolType.Brush or EditorToolType.Shovel,
                                        false, false, true, true);
                                }
                            }
                        }
                        else if (_modes.Tool.Tool == EditorToolType.PortalDigger && selection.Sectors.Valid && selection.Sectors.Region.Contains(pos))
                        {
                            PortalDirection direction = newSectorPicking.IsVerticalPlane
                                ? PortalInstance.GetOppositeDirection(PortalInstance.GetDirection(newSectorPicking.Face.GetDirection()))
                                : newSectorPicking.BelongsToFloor ? PortalDirection.Floor : PortalDirection.Ceiling;

                            int depth = newSectorPicking.IsVerticalPlane ? 1 : ModifierKeys.HasFlag(Keys.Shift) ? _document.Value.IncrementReference : _document.Value.IncrementReference * 4;
                            Room? newRoom = null;

                            CommandRefusedException.ReportOn(_notifications, () => newRoom = _edits.AdjoiningRooms.Make(room, selection.Sectors, direction, false, depth,
                                !ModifierKeys.HasFlag(Keys.Control), !newSectorPicking.IsVerticalPlane && ModifierKeys.HasFlag(Keys.Alt)));

                            if (newRoom != null)
                            {
                                if (!ModifierKeys.HasFlag(Keys.Control))
                                    selection.HighlightSectors(new SectorSelection() { Region = newRoom.LocalArea });
                                _toolHandler.Engage(location.X, location.Y, newSectorPicking, false, newRoom);

                                if (!ShowPortals && !ShowAllRooms)
                                    _notifications.NotifyOrClear("Parent is invisible. Turn on Draw Portals mode.", TombLib.Utils.PopupType.Info);
                            }
                            return;
                        }
                        break;

                    case EditorMode.Lighting:
                    case EditorMode.FaceEdit:

                        // Disable texturing in lighting mode, if option is set
                        if (_modes.Mode == EditorMode.Lighting &&
                            !View.AllowTexturingInLightingMode)
                            break;

                        // Do texturing
                        if (_modes.Tool.Tool != EditorToolType.Group && _modes.Tool.Tool != EditorToolType.GridPaint)
                        {
                            if (ModifierKeys == Keys.Shift)
                            {
                                _edits.TextureClicks.Rotate(room, pos, newSectorPicking.Face);
                                break;
                            }
                            else if (ModifierKeys == Keys.Control)
                            {
                                _edits.TextureClicks.Mirror(room, pos, newSectorPicking.Face);
                                break;
                            }
                        }

                        if (ModifierKeys.HasFlag(Keys.Alt))
                        {
                            _edits.TextureClicks.Pick(room, pos, newSectorPicking.Face);
                        }
                        else if (_modes.Tool.Tool == EditorToolType.GridPaint && !selection.HighlightedSectors.Empty)
                        {
                            _edits.Texturing.TexturizeGroup(room,
                                selection.HighlightedSectors,
                                selection.Sectors,
                                _picks.Value.Texture,
                                newSectorPicking.Face,
                                ModifierKeys.HasFlag(Keys.Control),
                                !ModifierKeys.HasFlag(Keys.Shift),
                                rows: GetGridPaintRows(newSectorPicking));
                            _toolHandler.Engage(location.X, location.Y, newSectorPicking, false);
                        }
                        else if (selection.Sectors.Valid && selection.Sectors.Region.Contains(pos) || selection.Sectors.Empty)
                        {
                            switch (_modes.Tool.Tool)
                            {
                                case EditorToolType.Fill:
                                    if (newSectorPicking.IsFloorHorizontalPlane)
                                        _edits.Texturing.TexturizeAll(room, selection.Sectors, _picks.Value.Texture, SectorFaceType.Floor);
                                    else if (newSectorPicking.IsCeilingHorizontalPlane)
                                        _edits.Texturing.TexturizeAll(room, selection.Sectors, _picks.Value.Texture, SectorFaceType.Ceiling);
                                    else if (newSectorPicking.IsVerticalPlane)
                                        _edits.Texturing.TexturizeAll(room, selection.Sectors, _picks.Value.Texture, SectorFaceType.Wall);
                                    break;

                                case EditorToolType.Group:
                                    if (selection.Sectors.Valid)
                                        _edits.Texturing.TexturizeGroup(room,
                                            selection.Sectors,
                                            selection.Sectors,
                                            _picks.Value.Texture,
                                            newSectorPicking.Face,
                                            ModifierKeys.HasFlag(Keys.Control),
                                            !ModifierKeys.HasFlag(Keys.Shift));
                                    break;

                                case EditorToolType.Brush:
                                case EditorToolType.Pencil:
                                    _edits.Texturing.ApplyTexture(room, pos, newSectorPicking.Face, _picks.Value.Texture);
                                    _toolHandler.Engage(location.X, location.Y, newSectorPicking, false);
                                    break;

                                default:
                                    break;
                            }

                        }
                        break;

                    case EditorMode.ObjectPlacement:
                        if (_modes.Tool.Tool != EditorToolType.Selection)
                            HandleObjectPlacementMouseDown(location);
                        break;
                }
            }
            else if (newPicking is PickingResultGizmo gizmoPicking)
            {
                // Set gizmo axis
                // A gizmo picking comes only from the gizmo, so the gizmo exists here.
                _gizmo?.BeginDrag(gizmoPicking);
                _gizmoEnabled = true;
            }
            else if (newPicking is PickingResultObject)
            {
                var obj = ((PickingResultObject)newPicking).ObjectInstance;

                if (obj.Room != selection.Room && _settings.Get(ViewportSettings.AutoswitchCurrentRoom))
                    SelectRoom(obj.Room);

                // Auto-bookmark any object
                if (_settings.Get(ViewportSettings.AutoBookmarkSelectedObject) && !(obj is ImportedGeometryInstance) && !ModifierKeys.HasFlag(Keys.Alt))
                    _edits.Objects.Bookmark(obj);

                if (ModifierKeys.HasFlag(Keys.Alt)) // Pick item or imported geo without selection
                {
                    if (obj is ItemInstance itemInstance)
                    {
                        var wadObj = itemInstance.ItemType.ToIWadObject(_document.Value.Level.Settings);
                        if (wadObj != null)
                            _picks.Value.ChooseItems(new[] { wadObj });
                    }
                    else if (obj is ImportedGeometryInstance geoInstance)
                    {
                        _picks.Value.ChooseItems(new IWadObject[] { geoInstance.Model });
                    }
                }
                else if (!ModifierKeys.HasFlag(Keys.Control)) // User is not attempting to multi-select
                {
                    // Animate objects about to be selected
                    if (selection.Object != obj && obj is GhostBlockInstance && _settings.Get(ViewportSettings.AnimateGhostBlockUnfolding))
                        _movementTimer.Animate(AnimationMode.GhostBlockUnfold, 0.4f);

                    // Also for the object that is selected already: the objects that are selected beside it are deselected.
                    selection.SelectObject(obj);
                }
                else if (selection.Object != obj) // User is attempting to multi-select
                {
                    _edits.Objects.ToggleSelection(obj);
                }

                if (obj is ItemInstance || obj is CameraInstance || obj is SinkInstance)
                    BeginGesture(new ObjectDragGesture(_selection, GetPointedSector, DragObjectOut));

                if (obj is ISpatial)
                    selection.NoteObjectSelected();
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
            if (!_settings.Get(ViewportSettings.SelectSplitSectorHalves))
                return SectorPart.Whole;

            return SectorHalf.FromFace(picking.Room.Sectors[picking.Pos.X, picking.Pos.Y], picking.Face);
        }
    }
}
