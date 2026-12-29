#nullable enable

using Keys = TombLib.Input.EditorKey;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using TombEditor.Controls.Panel3D.Gestures;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
    {
        private void OnMouseDoubleClickedLeft(Point location)
        {
            // Two quick clicks with a tool of an extension are two strokes.
            if (_gesture is ExtensionToolGesture)
                return;

            if (IsSecondPress(clicks: 2))
            {
                _actions.EditObject(_pressedVolume!, this);
                return;
            }

            PickingResult newPicking = PickForClick(location, pickAnyRoom: true);
            if (newPicking is PickingResultObject)
            {
                if (ModifierKeys == Keys.None)
                {
                    var pickedObject = ((PickingResultObject)newPicking).ObjectInstance;
                    _actions.EditObject(pickedObject, this);
                }
            }
            else if (newPicking is PickingResultSector)
            {
                var sector = (PickingResultSector)newPicking;
                Room pickedRoom = sector.Room;
                ISelectionService selection = _selection.Value;
                if (pickedRoom != selection.Room)
                {
                    if (ModifierKeys == Keys.Shift)
                    {
                        List<Room> newlySelectedRooms = selection.Rooms.ToList();
                        if (newlySelectedRooms.Contains(pickedRoom))
                            newlySelectedRooms.Remove(pickedRoom);
                        else
                            newlySelectedRooms.Add(pickedRoom);

                        _navigation.Value.SelectRooms(newlySelectedRooms);

                    }
                    else
                    {
                        SelectRoom(pickedRoom);
                        if (_settings.Get(ViewportSettings.AnimateCameraOnDoubleClickRoomSwitch) && ModifierKeys == Keys.None)
                        {
                            Vector3 center = sector.Room.GetLocalCenter();
                            var nextPos = new Vector3(sector.Pos.X * Level.SectorSizeUnit + Level.HalfSectorSizeUnit, center.Y, sector.Pos.Y * Level.SectorSizeUnit + Level.HalfSectorSizeUnit) + sector.Room.WorldPos;
                            AnimateCamera(nextPos);
                        }
                    }

                }
            }
        }

        private void OnMouseDoubleClickedRight(Point location)
        {
            ResetCamera();
        }
    }
}
