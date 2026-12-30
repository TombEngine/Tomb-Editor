#nullable enable

using Cursors = System.Windows.Input.Cursors;
using System;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Features.ContextMenus;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Pathfinding;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D;

// What the view does when the rest of the editor changes something: it drops the drawn copies that are old, ends what cannot go on, and asks for a frame.
internal partial class Panel3D
{
    private void Listen()
        => _messages.For(this)
            // The level.
            .On<LevelOpenedMessage>(static (view, _) => view.OnLevelOpened())
            .On<RoomGeometryChangedMessage>(static (view, message) => view.OnRoomGeometryChanged(message.Room))
            .On<RoomTextureChangedMessage>(static (view, message) => view.OnRoomTextureChanged(message.Room))
            .On<RoomPositionChangedMessage>(static (view, message) => view.OnRoomPositionChanged(message.Room))
            .On<RoomPropertiesChangedMessage>(static (view, message) => view.OnRoomPropertiesChanged(message.Room))
            .On<RoomSectorPropertiesChangedMessage>(static (view, message) => view.OnRoomSectorPropertiesChanged(message.Room))
            .On<RoomsRelitMessage>(static (view, message) => view.OnRoomsRelit(message))
            .On<RoomListChangedMessage>(static (view, _) => view.OnRoomListChanged())
            .On<ObjectChangedMessage>(static (view, message) => view.OnObjectChanged(message))
            .On<LoadedWadsChangedMessage>(static (view, _) => view.OnResourcesChanged())
            .On<LoadedTexturesChangedMessage>(static (view, _) => view.OnResourcesChanged())
            .On<LoadedImportedGeometriesChangedMessage>(static (view, _) => view.OnResourcesChanged())
            .On<GameVersionChangedMessage>(static (view, _) => view.OnResourcesChanged())
            .On<AnimatedTexturesChangedMessage>(static (view, _) => view.OnAnimatedTexturesChanged())
            .On<MergedStaticsChangedMessage>(static (view, _) => view.RedrawLevel())
            .On<EventSetsChangedMessage>(static (view, _) => view.RedrawLevel())

            // The selection.
            .On<RoomSelectionChangedMessage>(static (view, message) => view.OnRoomSelectionChanged(message.IsOtherRoom))
            .On<ObjectSelectionChangedMessage>(static (view, message) => view.OnObjectSelectionChanged(message.Previous))
            .On<SectorSelectionChangedMessage>(static (view, _) => view.OnTriggerLinksChanged())
            .On<LastSelectionKindChangedMessage>(static (view, _) => view.OnTriggerLinksChanged())
            .On<SectorHighlightChangedMessage>(static (view, _) => view.RedrawLevel())

            // The mode, the settings and the view.
            .On<LevelFogReadMessage>(static (view, _) => view.RedrawLevel())
            .On<ModeChangedMessage>(static (view, _) => view.OnModeChanged())
            .On<ToolChangedMessage>(static (view, _) => view.OnToolChanged())
            .On<ActionChangedMessage>(static (view, message) => view.OnActionChanged(message.Current))
            .On<HighlightedSplitChangedMessage>(static (view, _) => view.Invalidate(false))
            .On<SettingsAppliedMessage>(static (view, _) => view.OnSettingsApplied())
            .On<ObjectBrushSettingsChangedMessage>(static (view, _) => view.Invalidate())
            .On<FlyModeToggledMessage>(static (view, _) => view._brushWheelRemainder = 0)
            .On<SelectionHiddenChangedMessage>(static (view, _) => view.RedrawLevel())
            .On<SectorColoringChangedMessage>(static (view, _) => view.OnSectorColoringChanged())
            .On<EnemyReachChangedMessage>(static (view, _) => view.RedrawLevel())
            .On<LevelLabelsChangedMessage>(static (view, _) => view.RedrawLevel())
            .On<ShellActivatedMessage>(static (view, _) => view.RedrawLevel());

    // The 2D map covers the view, so a change of the level needs no frame there; the change of the mode asks for one.
    private void RedrawLevel()
    {
        if (_modes.Mode != EditorMode.Map2D)
            Invalidate(false);
    }

    private void OnAnimatedTexturesChanged()
    {
        if (AnimateTexturesAndEffects)
            RedrawLevel();
    }

    private void OnLevelOpened()
    {
        InvalidateLevel();
        ForgetClosedLevel();

        // Stop camera animation if level is changing
        ExitFlyMode(centerCursor: false);
        _movementTimer.Stop(true);

        if (_viewport.CameraPreview != CameraPreviewType.None)
            ToggleCameraPreview(false);
    }

    // The view stays while levels come and go. A room, or the menu of an object, would keep the closed level with all of its wads and textures in memory.
    private void ForgetClosedLevel()
    {
        _gesture = null;
        _brushCursorPosition = null;
        _brushCursorRoom = null;
        _pointedVolume = null;
        _pressedVolume = null;
        _triggerLinks.Forget();

        if (_currentWpfContextMenu is not null)
            WpfContextMenuHelper.Close(_currentWpfContextMenu);

        _currentWpfContextMenu = null;
    }

    private void OnRoomGeometryChanged(Room room)
    {
        InvalidateRoomAndNeighbours(room);
        InvalidateSeams(room);
        RedrawLevel();
    }

    private void OnRoomPositionChanged(Room room)
    {
        // Move camera position with room movements
        if (_modes.Mode == EditorMode.Map2D && _currentRoomLastPos is { } lastPosition)
        {
            VectorInt3 position = _selection.Value.Room!.WorldPos;

            Camera.MoveCameraLinear(position - lastPosition);
            _currentRoomLastPos = position;
        }

        InvalidateRoomAndNeighbours(room);
        InvalidateSeams(room);
        RedrawLevel();
    }

    private void OnRoomPropertiesChanged(Room room)
    {
        InvalidateRoom(room);
        InvalidateSeams(room);
        RedrawLevel();
    }

    private void OnRoomTextureChanged(Room room)
    {
        // The seam tint of the geometry view reads the textures of the faces, so a repaint rebuilds that view too while it is shown.
        if (_drawSeamCracks)
            InvalidateRoom(room);
        else
            _levelRenderer?.InvalidateRoomTextures(room);

        InvalidateSeams(room);
        RedrawLevel();
    }

    private void OnRoomSectorPropertiesChanged(Room room)
    {
        _visibility.InvalidatePortals();

        // The floor above a portal shows the triggers and flags of the room below, and ghost blocks open and close portals, so the rooms beyond change too.
        InvalidateRoomAndNeighbours(room);
        RedrawLevel();
    }

    private void OnRoomsRelit(RoomsRelitMessage message)
    {
        foreach (Room room in message.Rooms)
        {
            _levelRenderer?.InvalidateRoomLighting(room);
            RedrawLevel();
        }
    }

    private void OnRoomListChanged()
    {
        InvalidateLevel();
    }

    private void OnObjectChanged(ObjectChangedMessage message)
    {
        switch (message.Object)
        {
            case PortalInstance:
                _visibility.InvalidatePortals();
                _levelRenderer?.InvalidatePortals(message.Room);
                break;

            case MemoInstance when message.ChangeType is ObjectChangeType.Add or ObjectChangeType.Remove:
                _visibility.InvalidateMemos(message.Room);
                break;

            case GhostBlockInstance:
                _levelRenderer?.InvalidateGhostBlocks(message.Room);
                break;

            case MoveableInstance moveable:
                _levelRenderer?.InvalidateMoveable(moveable);
                break;

            case LightInstance light:
                _levelRenderer?.InvalidateRoomLighting(message.ChangeType == ObjectChangeType.Remove ? message.Room : light.Room);
                break;
        }

        RedrawLevel();
    }

    // The wads, the textures, the imported geometry or the engine: everything that is drawn can look different.
    private void OnResourcesChanged()
    {
        InvalidateLevel();
        RedrawLevel();
    }

    private void OnRoomSelectionChanged(bool isOtherRoom)
    {
        if (isOtherRoom)
        {
            _currentRoomLastPos = _selection.Value.Room!.WorldPos;

            // Reset tool handler state
            if (_modes.Tool.Tool != EditorToolType.PortalDigger)
                ChangeToolOfGesture();
        }

        RedrawLevel();
    }

    private void OnTriggerLinksChanged()
    {
        _triggerLinks.Forget();
        RedrawLevel();
    }

    private void OnObjectSelectionChanged(ObjectInstance? previous)
    {
        RedrawLevel();

        _highlightedObjects = HighlightedObjects.CreateCombined(_selection.Value.Objects);
        _triggerLinks.Forget();
        _gizmo?.ResetInteraction();

        if (!_gizmoEnabled)
            return;

        CancelPointer();

        if (previous is GhostBlockInstance { Room: { } room })
            _document.Value.AnnounceRoomSectorPropertiesChange(room);
    }

    private void OnModeChanged()
    {
        _currentRoomLastPos = _selection.Value.Room!.WorldPos;
        _brushWheelRemainder = 0;

        // Reset tool handler state
        ChangeToolOfGesture();
        RedrawLevel();
    }

    private void OnToolChanged()
    {
        ChangeToolOfGesture();
        RedrawLevel();
    }

    private void OnActionChanged(IEditorAction? action)
        => Cursor = action is EditorActionPlace or EditorActionRelocateCamera ? Cursors.Cross : Cursors.Arrow;

    private void OnSettingsApplied()
    {
        // Update FOV
        Camera.FieldOfView = _settings.Get(ViewportSettings.FieldOfView) * (float)(Math.PI / 180);

        _levelRenderer?.InvalidateSectorColors();
        RedrawLevel();
    }

    private void OnSectorColoringChanged()
    {
        _levelRenderer?.InvalidateSectorColors();
        RedrawLevel();
    }

    private void InvalidateRoomAndNeighbours(Room room)
    {
        InvalidateRoom(room);

        foreach (PortalInstance portal in room.Portals)
            InvalidateRoom(portal.AdjoiningRoom);
    }

    // The seam tint of a room depends on the faces beyond its portals, flip rooms included: hiding a room or retexturing a face changes it too.
    private void InvalidateSeams(Room room)
    {
        if (_drawSeamCracks)
            InvalidateSeamNeighbours(room);
    }
}
