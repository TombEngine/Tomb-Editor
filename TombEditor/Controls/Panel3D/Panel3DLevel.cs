#nullable enable

using TombEditor.Rendering;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D;

public partial class Panel3D
{
    private readonly WadSceneGeometry _wadGeometry = new();
    private LevelRenderer? _levelRenderer;

    private void DrawLevel(ICommandList commands)
    {
        if (_levelRenderer is null || _editor?.Level is null || _editor.SelectedRoom is null || Camera is null)
            return;

        var size = ClientSize;
        _viewProjection = _editor.CameraPreviewMode != CameraPreviewType.None && _flybyPreview is { } preview &&
            (preview.StaticFrame.HasValue || !preview.IsFinished)
            ? preview.BuildViewProjection(size.Width, size.Height, Camera.FieldOfView)
            : Camera.GetViewProjectionMatrix(size.Width, size.Height);

        var rooms = CollectVisibleRooms();
        var config = _editor.Configuration;
        var scene = new RenderScene(
            level: _editor.Level,
            camera: Camera,
            viewportSize: size,
            viewProjection: _viewProjection,
            selectedRoom: _editor.SelectedRoom,
            selectedRooms: _editor.SelectedRooms,
            selectionArea: _editor.SelectedSectors.Bounds,
            highlightArea: _editor.HighlightedSectors.Bounds,
            selectionArrow: _editor.SelectedSectors.Arrow,
            coloringInfo: _editor.SectorColoringManager.ColoringInfo,
            showIllegalSlopes: ShowIllegalSlopes,
            showSeamCracks: ShowSeamCracks,
            showSlideDirections: ShowSlideDirections,
            probeAttributesThroughPortals: _editor.Configuration.UI_ProbeAttributesThroughPortals,
            hideHiddenRooms: DisablePickingForHiddenRooms,
            showMoveables: ShowMoveables,
            showStatics: ShowStatics,
            showImportedGeometry: ShowImportedGeometry,
            showOtherObjects: ShowOtherObjects,
            cameraPreview: _editor.CameraPreviewMode != CameraPreviewType.None,
            showLightMeshes: ShowLightMeshes,
            useServiceSprites: _editor.Configuration.Rendering3D_UseSpritesForServiceObjects,
            showLightingWhiteTextureOnly: ShowLightingWhiteTextureOnly,
            showHorizon: ShowHorizon,
            mode: _editor.Mode,
            gridLineWidth: _editor.Configuration.Rendering3D_LineWidth,
            gizmoState: _gizmo is not null && CanUseGizmo() ? _gizmo.GetPublicState() : null,
            highlighted: _highlightedObjects,
            selectionTint: _editor.Configuration.UI_ColorScheme.ColorSelection,
            labels: BuildSceneLabels(rooms, out var heightLine),
            objectQuality: (ObjectTextureQuality)config.Rendering3D_ObjectQuality,
            labelFont: RenderingDpi.GetOverlayFont(this, config.Rendering3D_FontName, config.Rendering3D_FontSize, config.Rendering3D_FontIsBold),
            showGhostBlocks: ShowGhostBlocks,
            showVolumes: ShowVolumes,
            showBoundingBoxes: ShowBoundingBoxes,
            showRoomBounds: !_flyModeTimer.IsEnabled && _editor.Configuration.Rendering3D_AlwaysShowCurrentRoomBounds,
            objectHeightLine: heightLine,
            brush: BuildBrushOverlay(),
            dof: BuildDofOverlay(),
            highlightedSplit: _editor.HighlightedSplit,
            flybyPathSequence: TryGetSelectedFlybySequence(out int sequence) ? sequence : -1,
            volumeColor: _editor.Configuration.UI_ColorScheme.ColorTrigger,
            ghostBlockColor: _editor.Configuration.UI_ColorScheme.ColorFloor,
            ghostBlockUnfold: _movementTimer.Mode == AnimationMode.GhostBlockUnfold ? _movementTimer.MoveMultiplier : 1.0f,
            showExtraBlendingModes: ShowExtraBlendingModes,
            hideTransparentFaces: HideTransparentFaces,
            bilinearFilter: BilinearFilter,
            showBrushTextures: _editor.Configuration.ObjectBrush_ShowTextures,
            showRealTintForObjects: ShowRealTintForObjects,
            disablePickingForImportedGeometry: DisablePickingForImportedGeometry,
            hideObjectSelection: _editor.Mode == EditorMode.Lighting && _editor.HiddenSelection);
        _levelRenderer.RenderFrame(commands, scene, rooms);
    }

    private void InvalidateRoom(Room? room)
    {
        if (room is null)
            return;

        _visibility.Invalidate(room);
        _levelRenderer?.InvalidateRoom(room);
    }

    // Rebuilds the rooms whose seam check reads the faces of a room: the rooms beyond its portals and their flip rooms.
    private void InvalidateSeamNeighbours(Room room)
    {
        foreach (PortalInstance portal in room.Portals)
        {
            InvalidateRoom(portal.AdjoiningRoom);
            InvalidateRoom(portal.AdjoiningRoom.AlternateRoom);
        }
    }

    private void InvalidateLevel()
    {
        _visibility.Clear();

        if (_levelRenderer is null)
            _wadGeometry.Clear();
        else
            _levelRenderer.InvalidateAllRooms();
    }
}
