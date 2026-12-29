#nullable enable

using Keys = TombLib.Input.EditorKey;
using System.Drawing;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Documents;
using TombEditor.Selection;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        private void OnMouseButtonUpLeft(Point location)
        {
            ISelectionService selection = _selection.Value;
            EditorToolType tool = _modes.Tool.Tool;

            if (_modes.Mode == EditorMode.Geometry && _modes.Tool.ExtensionTool is null && !_gizmoEnabled && !_objectPlaced && _pressedVolume is null)
            {
                var newSectorPicking = DoPicking(GetRay(location.X, location.Y)) as PickingResultSector;
                if (newSectorPicking != null && _gesture is not SteppedDragGesture { HasMoved: true })
                {
                    var pos = newSectorPicking.Pos;
                    Room room = selection.Room!;
                    SectorSelection sectors = selection.Sectors;
                    SectorRegion zone = sectors.Empty ? new RectangleInt2(pos, pos) : sectors.Region;
                    bool belongsToFloor = newSectorPicking.BelongsToFloor;

                    // Exactly Alt or Shift: Ctrl+Shift adds sectors to the selection or takes them out.
                    if (ModifierKeys == Keys.Alt && zone.Contains(pos))
                    {
                        // Split the faces
                        _edits.Sectors.FlipSplitDirection(room, zone, !belongsToFloor);
                        return;
                    }
                    else if (ModifierKeys == Keys.Shift && zone.Contains(pos))
                    {
                        // Rotate sector
                        _edits.Gestures.Turn(room, zone, belongsToFloor);
                        return;
                    }
                    else if (tool == EditorToolType.Selection ||
                            (tool >= EditorToolType.Drag && tool < EditorToolType.PortalDigger))
                    {
                        if (_gesture is not SectorSelectionGesture && sectors.Valid && sectors.Region.Contains(pos))
                        {
                            // Step through the arrows of the clicked part: a selected diagonal half has arrows of its own.
                            SectorPart clicked = sectors.Region.Resolve(room).PartAt(pos);
                            ArrowType arrow = SelectionArrowCycle.Next(sectors.Arrow, clicked, ModifierKeys.HasFlag(Keys.Control));
                            selection.SelectSectors(sectors.ChangeArrows(arrow));
                        }
                    }
                }
            }

            AnnounceDraggedGhostBlock();
        }

        // Handle gizmo manipulation with ghostblock (to update room properties in 2D grid). Its room need not be the selected one.
        private void AnnounceDraggedGhostBlock()
        {
            if (_gizmoEnabled && _selection.Value.Object is GhostBlockInstance { Room: { } ghostRoom })
                _document.Value.AnnounceRoomSectorPropertiesChange(ghostRoom);
        }

        private void OnMouseButtonUpRight(Point location)
        {
            var distance = new Vector2(_startMousePosition.X, _startMousePosition.Y) - new Vector2(location.X, location.Y);
            if (distance.LengthSquared() >= RightClickThresholdSquared)
                return;

            if (_currentWpfContextMenu != null)
            {
                _currentWpfContextMenu.IsOpen = false;
                _currentWpfContextMenu = null;
            }

            PickingResult? newPicking = PickForClick(location, pickAnyRoom: true);

            // A menu opened while the mouse-up message is still being processed is dismissed
            // right away by the host window, so it is shown once the message has been handled.
            System.Windows.Application.Current.Dispatcher.BeginInvoke(
                new System.Action(() => ShowContextMenu(newPicking)),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void ShowContextMenu(PickingResult? picking)
        {
            if (picking is PickingResultObject pickedObject)
            {
                if (pickedObject.ObjectInstance is ISpatial)
                    _currentWpfContextMenu = _menus.OfObject.Show(this, pickedObject.ObjectInstance, this);
            }
            else if (picking is PickingResultSector pickedSector)
            {
                SectorSelection sectors = _selection.Value.Sectors;

                if (sectors.Valid && sectors.Region.Contains(pickedSector.Pos))
                    _currentWpfContextMenu = _menus.OfSelection.Show(this, pickedSector.Room, sectors.Bounds, pickedSector.Pos, this);
                else
                    _currentWpfContextMenu = _menus.OfSector.Show(this, pickedSector.Room, pickedSector.Pos, this);
            }
            else if (picking is null)
            {
                _currentWpfContextMenu = _menus.ShowOfSpace(this);
            }
        }
    }
}
