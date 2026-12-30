#nullable enable

using Size = System.Drawing.Size;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombEditor.Triggers;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls.Panel3D;

internal partial class Panel3D
{
    private readonly WadSceneGeometry _wadGeometry = new();
    private readonly ViewAnimationTimer _viewAnimation;
    private readonly SelectedTriggerLinks _triggerLinks = new();
    private LevelRenderer? _levelRenderer;

    // The size of the last drawn frame, and whether the camera flew in it.
    private Size _displayedSize;
    private bool _displayedInFlight;

    private void DrawLevel(ICommandList commands)
    {
        if (_levelRenderer is null || _selection.Value.Room is null || Camera is null)
            return;

        UpdateDisplayedCamera();

        var rooms = CollectVisibleRooms();

        TimeSpan? animationTime = AnimateTexturesAndEffects ? _viewAnimation.Time : null;

        _levelRenderer.RenderFrame(commands, CreateScene(BuildSceneLabels(rooms, out var heightLine), heightLine, animationTime), rooms, _visibility.CollectedRooms);
        _viewAnimation.Schedule(_levelRenderer.NextAnimationChange);

        if (_levelRenderer.HasUnfinishedLight)
            Invalidate();
    }

    // Nobody watches the animations while another program is in front, the window is minimized, or the 2D map covers the view. Whatever brings the view back asks for a frame.
    private bool CanAnimate()
        => IsVisible && _modes.Mode != EditorMode.Map2D && Window.GetWindow(this) is not { WindowState: WindowState.Minimized } && ForegroundApplication.IsThisOne();

    /// <summary>Takes the camera of the next frame: the matrix that the frame is drawn with, and that the pointer picks with until the frame after it.</summary>
    internal void UpdateDisplayedCamera()
    {
        var size = ClientSize;
        bool showsPreview = _viewport.CameraPreview != CameraPreviewType.None && _flybyPreview is { } shown && (shown.StaticFrame.HasValue || !shown.IsFinished);

        _viewProjection = showsPreview
            ? _flybyPreview!.BuildViewProjection(size.Width, size.Height, Camera.FieldOfView)
            : Camera.GetViewProjectionMatrix(size.Width, size.Height);

        _displayedCameraPosition = Camera.GetPosition();
        _displayedSize = size;
        _displayedInFlight = !showsPreview && _viewport.FlyMode;
    }

    // A volume in a level whose game has none is always there to be selected and deleted, because the command that shows volumes is off for such a level.
    private bool DrawsVolumes => ShowVolumes || !_document.Value.Level.Settings.Engine.Objects.HasVolumes;

    // The scene of the last camera as the settings of the view show it.
    internal RenderScene CreateScene(IReadOnlyList<TextLabel> labels, (Vector3 From, Vector3 To)? heightLine, TimeSpan? animationTime)
    {
        var view = View;
        ISelectionService selection = _selection.Value;
        EditorMode mode = _modes.Mode;

        // The camera, the selection or the tool can be other ones than at the last move of the pointer.
        if (_isPointedVolumeOld)
            _pointedVolume = FindPointedVolume();

        _isPointedVolumeOld = false;

        return new RenderScene(
            level: _document.Value.Level,
            camera: Camera,
            viewportSize: _displayedSize,
            viewProjection: _viewProjection,
            selectedRoom: selection.Room!,
            selectedRooms: selection.Rooms,
            selection: selection.Sectors.Region,
            highlightArea: selection.HighlightedSectors.Bounds,
            selectionArrow: selection.Sectors.Arrow,
            coloringInfo: _coloring.Info,
            showIllegalSlopes: ShowIllegalSlopes,
            showSeamCracks: ShowSeamCracks,
            showSlideDirections: ShowSlideDirections,
            probeAttributesThroughPortals: view.ProbeAttributesThroughPortals,
            hideHiddenRooms: DisablePickingForHiddenRooms,
            showMoveables: ShowMoveables,
            showStatics: ShowStatics,
            showImportedGeometry: ShowImportedGeometry,
            showOtherObjects: ShowOtherObjects,
            cameraPreview: _viewport.CameraPreview != CameraPreviewType.None,
            showLightMeshes: ShowLightMeshes,
            useServiceSprites: view.UseSpritesForServiceObjects,
            showLightingWhiteTextureOnly: ShowLightingWhiteTextureOnly,
            showHorizon: ShowHorizon,
            mode: mode,
            gridLineWidth: view.LineWidth,
            gizmoState: _gizmo is not null && CanUseGizmo() ? _gizmo.GetPublicState() : null,
            highlighted: _highlightedObjects,
            selectionTint: view.Colors.ColorSelection,
            labels: labels,
            markLines: _marks.Lines,
            markRooms: _visibility.ShownRooms,
            objectQuality: (ObjectTextureQuality)view.ObjectQuality,
            labelFont: RenderingDpi.GetOverlayFont(this, view.FontName, view.FontSize, view.FontIsBold),
            showGhostBlocks: ShowGhostBlocks,
            showVolumes: DrawsVolumes,
            showBoundingBoxes: ShowBoundingBoxes,
            showRoomBounds: !_flyModeTimer.IsEnabled && view.AlwaysShowCurrentRoomBounds,
            objectHeightLine: heightLine,
            brush: BuildBrushOverlay(),
            dof: BuildDofOverlay(),
            highlightedSplit: _modes.HighlightedSplit,
            flybyPathSequence: TryGetSelectedFlybySequence(out int sequence) ? sequence : -1,
            volumeColor: view.Colors.ColorTrigger,
            ghostBlockColor: view.Colors.ColorFloor,
            ghostBlockUnfold: _movementTimer.Mode == AnimationMode.GhostBlockUnfold ? _movementTimer.MoveMultiplier : 1.0f,
            showExtraBlendingModes: ShowExtraBlendingModes,
            hideTransparentFaces: HideTransparentFaces,
            bilinearFilter: BilinearFilter,
            showBrushTextures: view.Brush.ShowTextures,
            showRealTintForObjects: ShowRealTintForObjects,
            showRoomLightsOnObjects: ShowRoomLightsOnObjects,
            disablePickingForImportedGeometry: DisablePickingForImportedGeometry,
            hideObjectSelection: mode == EditorMode.Lighting && _viewport.SelectionHidden,
            crosshairScale: ShowFlyModeCrosshair && _displayedInFlight ? RenderingDpi.GetScale(this) : 0.0f,
            animationTime: animationTime,
            fog: CreateFog(selection.Room!),
            triggerLinks: ShowTriggerLinks ? _triggerLinks.Get(_document.Value, selection) : null,
            selectedVolumeIconSize: SelectedVolumeIconSize * RenderingDpi.GetScale(this),
            pointedVolume: _pointedVolume,
            pointedVolumeLineWidth: PointedVolumeLineWidth * RenderingDpi.GetScale(this),
            displayScale: RenderingDpi.GetScale(this),
            showParticleEffects: ShowParticleEffects,
            enemyReach: _enemyReach.Value.Current,
            showDirectionMarks: ShowDirectionMarks);
    }

    // The fog shows the light of the game, so only the lighting mode has it. The distance needs a camera that stands where the one of the game can.
    private SceneFog? CreateFog(Room selectedRoom)
        => ShowsFog
            ? SceneFog.Create(_document.Value.Level, selectedRoom.IsAlternate, _levelFog.Value.Fog ?? LevelFog.Unknown, new FogSwitches(ShowFogBulbs, ShowDistanceFog), _displayedCameraPosition, IsGameView)
            : null;

    // What the user has to know about the fog, or nothing while the script is still being read.
    private FogNote GetFogNote()
        => ShowsFog && _levelFog.Value.Fog is { } fog
            ? SceneFog.GetNote(_document.Value.Level.Settings.Engine.Fog, fog, new FogSwitches(ShowFogBulbs, ShowDistanceFog), IsGameView)
            : FogNote.None;

    private bool ShowsFog
        => _modes.Mode == EditorMode.Lighting && (ShowFogBulbs || ShowDistanceFog);

    private bool IsGameView
        => _displayedInFlight || _viewport.CameraPreview != CameraPreviewType.None;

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
