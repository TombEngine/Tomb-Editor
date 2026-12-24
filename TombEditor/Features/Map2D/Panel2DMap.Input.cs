using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Features.ContextMenus;
using TombEditor.LevelFiles;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Input;

#nullable disable


namespace TombEditor.Features.Map2D
{
    // Mouse, keyboard and drag-drop interaction.
    public partial class Panel2DMap
    {
        private static bool IsAltDown => Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        private static bool IsControlDown => Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        /// <summary>Gets or sets what drags a copy of rooms, or <see langword="null"/> for the drag and drop of Windows.</summary>
        internal Action<RoomClipboardData> DragCopy { get; set; }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();

            var position = e.GetPosition(this);
            var clickPos = FromVisualCoord(position);

            if (e.ClickCount == 2)
            {
                HandleDoubleClick(e.ChangedButton, clickPos);
                e.Handled = true;
                return;
            }

            CaptureMouse();

            if (!_depthBar.MouseDown(position, e.ChangedButton, ControlSize, clickPos))
            {
                e.Handled = true;
                return;
            }

            _lastMousePosition = position;

            switch (e.ChangedButton)
            {
                case MouseButton.Left:
                    // Check for depth probe
                    int? currentProbeIndex = FindClosestProbe(clickPos);

                    if (IsAltDown)
                    {
                        if (currentProbeIndex.HasValue)
                        {
                            // Remove depth probe closest to mouse pointer
                            _depthBar.DepthProbes.RemoveAt(currentProbeIndex.Value);
                        }
                        else
                        {
                            // Add depth probe under mouse pointer
                            _currentlyEditedDepthProbeIndex = _depthBar.DepthProbes.Count;
                            _depthBar.DepthProbes.Add(new DepthBar.DepthProbe(_depthBar) { Position = clickPos });
                        }
                        InvalidateVisual();
                    }
                    else if (currentProbeIndex.HasValue)
                    {
                        // Depth probe normally selected
                        _currentlyEditedDepthProbeIndex = FindClosestProbe(clickPos);
                    }
                    else
                    {
                        _roomMouseClicked = DoPicking(clickPos);
                        if (_roomMouseClicked == null)
                        {
                            _editor.SelectedRooms = new[] { _editor.SelectedRoom };
                            _selectionArea = new SelectionArea { _area = new Rectangle2(clickPos, clickPos) };
                        }
                        else
                        {
                            if (Keyboard.Modifiers != ModifierKeys.None || !_editor.SelectedRooms.Contains(_roomMouseClicked))
                            {
                                _editor.SelectRoomsAndResetCamera(BoolCombine(_editor.SelectedRooms,
                                    new[] { _roomMouseClicked }));
                            }
                            BeginRoomMove(_roomMouseClicked, clickPos);
                        }
                    }
                    break;

                case MouseButton.Right:
                    _startMousePosition = position;

                    // Move view with mouse cursor
                    // Mouse cursor is a fixed point
                    _viewMoveMouseWorldCoord = clickPos;
                    break;

                case MouseButton.Middle:
                    _selectionArea = new SelectionArea { _area = new Rectangle2(clickPos, clickPos) };
                    break;

                case MouseButton.XButton1:
                    // Remove depth probe closest to mouse pointer
                    currentProbeIndex = FindClosestProbe(clickPos);
                    if (currentProbeIndex.HasValue)
                    {
                        _depthBar.DepthProbes.RemoveAt(currentProbeIndex.Value);
                        InvalidateVisual();
                    }
                    break;

                case MouseButton.XButton2:
                    // Add depth probe under mouse pointer
                    _currentlyEditedDepthProbeIndex = _depthBar.DepthProbes.Count;
                    _depthBar.DepthProbes.Add(new DepthBar.DepthProbe(_depthBar) { Position = clickPos });
                    InvalidateVisual();
                    break;
            }

            e.Handled = true;
        }

        private void HandleDoubleClick(MouseButton button, Vector2 clickPos)
        {
            switch (button)
            {
                case MouseButton.Left:
                    if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    {
                        int? currentProbeIndex = FindClosestProbe(clickPos);
                        if (currentProbeIndex.HasValue)
                            _depthBar.DepthProbes.RemoveAt(currentProbeIndex.Value);
                        else
                            _depthBar.DepthProbes.Add(new DepthBar.DepthProbe(_depthBar) { Position = clickPos });
                        InvalidateVisual();
                    }
                    break;

                case MouseButton.Middle:
                    Room clickedRoom = DoPicking(clickPos);
                    if (clickedRoom != null)
                    {
                        IEnumerable<Room> connectedRooms = BoolCombine(_editor.SelectedRooms, _editor.Level.GetConnectedRooms(clickedRoom));
                        connectedRooms = // Don't use the currently clicked room because it was already processed with the previous single click.
                            _editor.SelectedRooms.Where(room => room == clickedRoom || room == clickedRoom.AlternateOpposite)
                            .Concat(
                                connectedRooms.Where(room => room != clickedRoom && room != clickedRoom.AlternateOpposite));
                        _editor.SelectRoomsAndResetCamera(connectedRooms);
                    }
                    _selectionArea = null;
                    break;
            }
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            if (!IsFocused && HoverFocus.MayTake(this))
                Focus(); // Enable keyboard interaction
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            var position = e.GetPosition(this);

            // Update depth bar... (redraws the cursor depth column that follows the pointer)
            _depthBar.MouseMove(position, ControlSize);
            InvalidateVisual();

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                if (_currentlyEditedDepthProbeIndex.HasValue)
                {
                    // Move depth probe around
                    _depthBar.DepthProbes[_currentlyEditedDepthProbeIndex.Value].Position = FromVisualCoord(position);
                    InvalidateVisual();
                }
                else if (_roomMouseClicked != null)
                {
                    MoveRooms(position, IsControlDown);
                }
                else if (_selectionArea != null)
                    UpdateSelectionArea(position);
            }
            else if (e.MiddleButton == MouseButtonState.Pressed)
            {
                UpdateSelectionArea(position);
            }
            else if (e.RightButton == MouseButtonState.Pressed)
            {
                if (_viewMoveMouseWorldCoord != null)
                    if (IsControlDown)
                    { // Zoom
                        double relativeDeltaY = (position.Y - _lastMousePosition.Y) / ActualHeight;
                        ViewScale *= (float)Math.Exp(_editor.Settings.Get(Map2DSettings.NavigationSpeedMouseZoom) * relativeDeltaY);
                        InvalidateVisual();
                    }
                    else
                    { // Panning
                        MoveToFixedPoint(position, _viewMoveMouseWorldCoord.Value, true);
                    }
            }

            _lastMousePosition = position;
        }

        /// <summary>Starts a drag of a room and the rooms that move with it.</summary>
        /// <param name="room">The room under the pointer.</param>
        /// <param name="clickPos">The place of the pointer on the map.</param>
        internal void BeginRoomMove(Room room, Vector2 clickPos)
        {
            _roomMouseClicked = room;
            _roomMouseOffset = clickPos - room.SectorPos;
            _overallDelta = VectorInt3.Zero;
            _movedDelta = VectorInt3.Zero;
        }

        /// <summary>Moves the dragged rooms with the pointer, or starts to drag a copy of them.</summary>
        /// <param name="position">The place of the pointer in the control.</param>
        /// <param name="copyMode">Whether the drag copies the rooms, which stay where they are.</param>
        internal void MoveRooms(Point position, bool copyMode)
        {
            if (copyMode && ((Vector3)_overallDelta).Length() >= 1 * ViewScale)
            {
                RecordRoomMove();

                // The copy is held where the button was pressed on the room. The pointer has gone on since then, and the copy must not stay behind it by that way.
                var copy = new RoomClipboardData(_editor, _roomMouseClicked.SectorPos + _roomMouseOffset);

                if (DragCopy is { } dragCopy)
                    dragCopy(copy);
                else
                    DragDrop.DoDragDrop(this, ClipboardHelper.CreateDataObject(copy), DragDropEffects.Copy);

                _lastMousePosition = position;
                return;
            }

            if (_roomsToMove == null)
                _roomsToMove = _editor.Level.GetConnectedRooms(_editor.SelectedRooms.Concat(new[] { _roomMouseClicked }));

            bool wasLocked = _roomsToMove?.Any(static room => room.Properties.Locked) == true;

            if (_roomsToMove != null && UpdateRoomPosition(FromVisualCoord(position) - _roomMouseOffset, _roomMouseClicked, !copyMode))
            {
                // Move rooms around
                foreach (Room room in _roomsToMove)
                    _editor.RoomPositionChange(room);
                _editor.ResetCamera();
                InvalidateVisual();

                // The button was let go to answer the question to unlock the rooms, so the drag ends with this move.
                if (wasLocked)
                    EndRoomMove();
            }
        }

        /// <summary>Ends the drag of rooms and makes it one undo step.</summary>
        internal void EndRoomMove()
        {
            RecordRoomMove();

            _roomMouseClicked = null;
            InvalidateVisual();
        }

        private void RecordRoomMove()
        {
            if (_roomsToMove != null)
                _editor.UndoManager.PushRoomsMoved(_roomsToMove.ToList(), _movedDelta);

            _roomsToMove = null;
            _movedDelta = VectorInt3.Zero;
        }

        private void UpdateSelectionArea(Point position)
        {
            if (_selectionArea == null)
                return;

            _selectionArea._area.End = FromVisualCoord(position);
            _selectionArea._roomSelectionCache = null;
            InvalidateVisual();
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            if (IsMouseCaptured)
                ReleaseMouseCapture();
            _depthBar.MouseUp();

            switch (e.ChangedButton)
            {
                case MouseButton.Left:
                    if (_roomMouseClicked != null)
                    {
                        EndRoomMove();
                    }
                    break;
                case MouseButton.Right:
                    var distance = new Vector2((float)_startMousePosition.X, (float)_startMousePosition.Y) - new Vector2((float)e.GetPosition(this).X, (float)e.GetPosition(this).Y);
                    if (distance.Length() < 4.0f)
                    {
                        if (_currentContextMenu != null)
                            _currentContextMenu.IsOpen = false;
                        Vector2 clickPos = FromVisualCoord(e.GetPosition(this));
                        var screenPoint = PointToScreen(e.GetPosition(this));
                        var screen = new System.Drawing.Point((int)screenPoint.X, (int)screenPoint.Y);
                        var owner = WPFUtils.GetWindowOwner();
                        if (_editor.SelectedRooms.Contains(DoPicking(clickPos)))
                            _currentContextMenu = SelectedRoomWpfContextMenu.Show(_editor, owner, clickPos, screen);
                        else
                            _currentContextMenu = Space2DMapWpfContextMenu.Show(_editor, owner, clickPos, screen);
                    }

                    _viewMoveMouseWorldCoord = null;
                    break;
            }
            _currentlyEditedDepthProbeIndex = null;
            _roomMouseClicked = null;
            _roomsToMove = null;

            if (_selectionArea != null)
            { // Change room selection
                _editor.SelectRoomsAndResetCamera(_selectionArea.GetRoomSelection(this));
                _selectionArea = null;
                InvalidateVisual();
            }
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);

            Vector2 fixedPointInWorld = FromVisualCoord(e.GetPosition(this));
            ViewScale *= (float)Math.Exp(e.Delta * _editor.Settings.Get(Map2DSettings.NavigationSpeedMouseWheelZoom));
            MoveToFixedPoint(e.GetPosition(this), fixedPointInWorld);
            e.Handled = true;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift)) == ModifierKeys.None)
            {
                EngageMovement(e.Key);

                // The movement keys must not also drive WPF directional focus navigation.
                if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown)
                    e.Handled = true;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            KeyUpdateSelectionAreaPreview(e.Key);
            if (e.Key == Key.Escape)
            {
                _selectionArea = null;
                InvalidateVisual();
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            StopMovement();
            KeyUpdateSelectionAreaPreview(e.Key);
        }

        private void KeyUpdateSelectionAreaPreview(Key key)
        {
            if (key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl)
            {
                if (_selectionArea != null)
                {
                    _selectionArea._roomSelectionCache = null;
                    InvalidateVisual();
                }
            }
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            StopMovement();
            _insertionContourLineData = null;
        }

        private bool UpdateRoomPosition(Vector2 newRoomPos, Room roomReference, bool moveRooms)
        {
            VectorInt2 newRoomPosInt = VectorInt2.FromRounded(newRoomPos);
            VectorInt2 roomMovement = newRoomPosInt - roomReference.SectorPos;

            if (roomMovement != new VectorInt2())
            {
                if (new LockedRooms(_editor).StopMove(_roomsToMove, static question => RoomInteractiveCommands.AskToUnlock(WPFUtils.GetWindowOwner(), question)))
                    _roomMouseClicked = null;
                else
                {
                    var delta = new VectorInt3(roomMovement.X, 0, roomMovement.Y);

                    if (roomMovement.X != 0 || roomMovement.Y != 0)
                    {
                        _overallDelta += delta;
                        if (moveRooms)
                        {
                            _movedDelta += delta;
                            _roomMoves.Move(_roomsToMove, delta);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private Room DoPicking(Vector2 pos)
        {
            IEnumerable<Room> roomList = _editor.Level.GetVerticallyAscendingRoomList(room =>
            {
                int roomLocalX = (int)pos.X - room.SectorPos.X;
                int roomLocalZ = (int)pos.Y - room.SectorPos.Y;
                if (roomLocalX < 1 || roomLocalZ < 1 || roomLocalX >= room.NumXSectors - 1 || roomLocalZ >= room.NumZSectors - 1)
                    return false;

                if (room.Sectors[roomLocalX, roomLocalZ].IsAnyWall)
                    return false;

                // Check if the room fits the depth bar criterion
                return _depthBar.CheckRoom(room);
            });

            return roomList.LastOrDefault();
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);

            RoomClipboardData clipboardData = ClipboardHelper.Get<RoomClipboardData>(e.Data);
            if (clipboardData != null)
            {
                e.Effects = DragDropEffects.Copy;
                _insertionContourLineData = clipboardData.ContourLines;
                _insertionDropPosition = clipboardData.DropPosition;
                _insertionCurrentOffset = GetDragDropOffset(e);
                InvalidateVisual();
            }
            else
                e.Effects = DragDropEffects.None;

            e.Handled = true;
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);

            if (_insertionContourLineData != null)
            {
                e.Effects = DragDropEffects.Copy;
                VectorInt2 newCurrentOffset = GetDragDropOffset(e);
                if (newCurrentOffset != _insertionCurrentOffset)
                {
                    _insertionCurrentOffset = newCurrentOffset;
                    InvalidateVisual();
                }
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop) && DroppedFiles.AreSupported(e.ToPointerDragEventArgs(), true))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;

            e.Handled = true;
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            base.OnDragLeave(e);

            if (_insertionContourLineData != null)
            {
                _insertionContourLineData = null;
                InvalidateVisual();
            }
        }

        protected override void OnDrop(DragEventArgs e)
        {
            base.OnDrop(e);

            _insertionContourLineData = null;
            RoomClipboardData clipboardData = ClipboardHelper.Get<RoomClipboardData>(e.Data);
            if (clipboardData != null)
                clipboardData.Paste(WPFUtils.GetWindowOwner(), _editor, GetDragDropOffset(e));
            else if (e.Data.GetDataPresent(DataFormats.FileDrop))
                DroppedFiles.Open(_editor, e.ToPointerDragEventArgs(), WPFUtils.GetWindowOwner());
            InvalidateVisual();
        }

        private VectorInt2 GetDragDropOffset(DragEventArgs e)
        {
            var newPos = FromVisualCoord(e.GetPosition(this));
            var result = newPos - _insertionDropPosition;
            return VectorInt2.FromRounded(result);
        }
    }
}
