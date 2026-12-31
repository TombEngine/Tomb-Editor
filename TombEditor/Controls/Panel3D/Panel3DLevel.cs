#nullable enable

using Size = System.Drawing.Size;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using TombEditor.Extensions;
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
    // A width that leaves no line of the grid at any distance.
    private const float NoGridLines = -1000000.0f;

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

        // The frame looked for the object under the pointer before it knew which emitters show without their model.
        if (_pointer is not null && _levelRenderer.HiddenModels.HasChanged && FindPointedObject() != _pointedObject)
            Invalidate();

        if (_levelRenderer.HasUnfinishedLight)
            Invalidate();
    }

    // Only the time went on, so the object under the pointer is still the same one. A held key or an action that was chosen meanwhile asks for no frame of its own.
    private void RedrawAnimations()
    {
        if (_modes.Mode == EditorMode.Map2D)
            return;

        if (TakenAtPointer != _takenAtPointer)
            Invalidate();
        else
            base.Invalidate();
    }

    // Nobody watches the animations while another program is in front, the window is minimized, or the 2D map covers the view. Whatever brings the view back asks for a frame.
    private bool CanAnimate()
        => IsVisible && _modes.Mode != EditorMode.Map2D && Window.GetWindow(this) is not { WindowState: WindowState.Minimized } && ForegroundApplication.IsThisOne();

    /// <summary>Takes the camera of the next frame: the matrix that the frame is drawn with, and that the pointer picks with until the frame after it.</summary>
    internal void UpdateDisplayedCamera()
    {
        var size = ClientSize;

        _viewProjection = GetViewProjection(size);
        _displayedCameraPosition = Camera.GetPosition();
        _displayedSize = size;
        _displayedInFlight = !ShowsFlight && _viewport.FlyMode;
    }

    private bool ShowsFlight => _viewport.CameraPreview != CameraPreviewType.None && _flybyPreview is { } shown && (shown.StaticFrame.HasValue || !shown.IsFinished);

    private Matrix4x4 GetViewProjection(Size size)
        => ShowsFlight ? _flybyPreview!.BuildViewProjection(size.Width, size.Height, Camera.FieldOfView) : Camera.GetViewProjectionMatrix(size.Width, size.Height);

    private float ShownFieldOfView => ShowsFlight ? _flybyPreview!.GetFieldOfView(Camera.FieldOfView) : Camera.FieldOfView;

    // A volume in a level whose game has none is always there to be selected and deleted, because the command that shows volumes is off for such a level.
    private bool DrawsVolumes => ShowVolumes || !_document.Value.Level.Settings.Engine.Objects.HasVolumes;

    // The scene of the last camera as the settings of the view show it.
    internal RenderScene CreateScene(IReadOnlyList<TextLabel> labels, (Vector3 From, Vector3 To)? heightLine, TimeSpan? animationTime)
    {
        // The camera, the selection or the tool can be other ones than at the last move of the pointer.
        if (_isPointedObjectOld)
            _pointedObject = FindPointedObject();

        _isPointedObjectOld = false;

        var frame = new SceneFrame(Camera, _displayedSize, _viewProjection, _modes.Mode) { IsFlipped = _selection.Value.Room is { IsAlternate: true }, IsGameView = IsGameView };

        return BuildScene(frame, labels, heightLine, animationTime);
    }

    // What the settings of the view show.
    private ViewContents ShownContents
        => (ShowMoveables ? ViewContents.Moveables : 0)
            | (ShowStatics ? ViewContents.Statics : 0)
            | (ShowImportedGeometry ? ViewContents.ImportedGeometry : 0)
            | (ShowGhostBlocks ? ViewContents.GhostBlocks : 0)
            | (DrawsVolumes ? ViewContents.Volumes : 0)
            | (ShowOtherObjects ? ViewContents.OtherObjects : 0)
            | (ShowHorizon ? ViewContents.Sky : 0)
            | (ShowRoomNames ? ViewContents.RoomNames : 0);

    // The scene of a camera as the settings of the view show it. A picture has no labels but the names of rooms, and nothing that follows the pointer.
    private RenderScene BuildScene(in SceneFrame frame, IReadOnlyList<TextLabel>? labels, (Vector3 From, Vector3 To)? heightLine, TimeSpan? animationTime)
    {
        var view = View;
        ISelectionService selection = _selection.Value;
        EditorMode mode = frame.Mode;
        bool isLive = !frame.IsPicture;
        bool hasHelpers = frame.HasHelpers;
        ViewContents contents = frame.Contents ?? ShownContents;
        SectorSelection sectors = hasHelpers ? selection.Sectors : SectorSelection.None;
        SectorSelection highlighted = isLive ? selection.HighlightedSectors : SectorSelection.None;

        return new RenderScene(
            level: _document.Value.Level,
            camera: frame.Camera,
            viewportSize: frame.Size,
            viewProjection: frame.ViewProjection,
            selectedRoom: hasHelpers ? selection.Room : null,
            selectedRooms: hasHelpers ? selection.Rooms : null,
            selection: sectors.Region,
            highlightArea: highlighted.Bounds,
            selectionArrow: sectors.Arrow,
            coloringInfo: _coloring.Info,
            showIllegalSlopes: hasHelpers && ShowIllegalSlopes,
            showSeamCracks: hasHelpers && ShowSeamCracks,
            showSlideDirections: hasHelpers && ShowSlideDirections,
            probeAttributesThroughPortals: view.ProbeAttributesThroughPortals,
            hideHiddenRooms: DisablePickingForHiddenRooms,
            showMoveables: contents.HasFlag(ViewContents.Moveables),
            showStatics: contents.HasFlag(ViewContents.Statics),
            showImportedGeometry: contents.HasFlag(ViewContents.ImportedGeometry),
            showOtherObjects: contents.HasFlag(ViewContents.OtherObjects),
            cameraPreview: !hasHelpers || (isLive && _viewport.CameraPreview != CameraPreviewType.None),
            showLightMeshes: hasHelpers && ShowLightMeshes,
            useServiceSprites: view.UseSpritesForServiceObjects,
            showLightingWhiteTextureOnly: ShowLightingWhiteTextureOnly,
            showHorizon: contents.HasFlag(ViewContents.Sky),
            mode: mode,
            gridLineWidth: hasHelpers ? view.LineWidth : NoGridLines,
            gizmoState: isLive && _gizmo is not null && CanUseGizmo() ? _gizmo.GetPublicState() : null,
            highlighted: hasHelpers ? _highlightedObjects : null,
            selectionTint: view.Colors.ColorSelection,
            labels: labels,
            markLines: hasHelpers ? _marks.Lines : null,
            markRooms: frame.ShownRooms ?? _visibility.ShownRooms,
            objectQuality: (ObjectTextureQuality)view.ObjectQuality,
            labelFont: RenderingDpi.GetOverlayFont(this, view.FontName, view.FontSize, view.FontIsBold),
            showGhostBlocks: contents.HasFlag(ViewContents.GhostBlocks),
            showVolumes: contents.HasFlag(ViewContents.Volumes),
            showBoundingBoxes: hasHelpers && ShowBoundingBoxes,
            showRoomBounds: hasHelpers && !_flyModeTimer.IsEnabled && view.AlwaysShowCurrentRoomBounds,
            objectHeightLine: heightLine,
            brush: isLive ? BuildBrushOverlay() : null,
            dof: isLive ? BuildDofOverlay() : null,
            highlightedSplit: hasHelpers ? _modes.HighlightedSplit : 0,
            flybyPathSequence: hasHelpers && TryGetSelectedFlybySequence(out int sequence) ? sequence : -1,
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
            crosshairScale: isLive && ShowFlyModeCrosshair && _displayedInFlight ? RenderingDpi.GetScale(this) : 0.0f,
            animationTime: animationTime,
            fog: CreateFog(frame),
            triggerLinks: hasHelpers && ShowTriggerLinks ? _triggerLinks.Get(_document.Value, selection) : null,
            selectedVolumeIconSize: isLive ? SelectedVolumeIconSize * RenderingDpi.GetScale(this) : 0.0f,
            pointedObject: isLive ? _pointedObject : null,
            pointedVolumeLineWidth: PointedVolumeLineWidth * RenderingDpi.GetScale(this),
            displayScale: isLive ? RenderingDpi.GetScale(this) : 1.0f,
            showParticleEffects: ShowParticleEffects,
            enemyReach: hasHelpers ? _enemyReach.Value.Current : null,
            showDirectionMarks: hasHelpers && ShowDirectionMarks);
    }

    // What a frame of the view, or a picture, is seen through.
    private readonly record struct SceneFrame(Camera Camera, Size Size, Matrix4x4 ViewProjection, EditorMode Mode)
    {
        public bool IsPicture { get; init; }

        public bool HasHelpers { get; init; } = true;

        public IReadOnlyList<Room>? ShownRooms { get; init; }

        /// <summary>Gets the contents, or <see langword="null"/> for those that the settings of the view show.</summary>
        public ViewContents? Contents { get; init; }

        /// <summary>Gets whether the rooms of the flipped state are seen, whose fog bulbs count then.</summary>
        public bool IsFlipped { get; init; }

        /// <summary>Gets whether the camera stands where the one of the game can.</summary>
        public bool IsGameView { get; init; }
    }

    // The fog shows the light of the game, so only the lighting mode has it. The distance needs a camera that stands where the one of the game can.
    private SceneFog? CreateFog(in SceneFrame frame)
        => ShowsFogIn(frame.Mode)
            ? SceneFog.Create(_document.Value.Level, frame.IsFlipped, _levelFog.Value.Fog ?? LevelFog.Unknown, new FogSwitches(ShowFogBulbs, ShowDistanceFog), frame.Camera.GetPosition(), frame.IsGameView)
            : null;

    // What the user has to know about the fog, or nothing while the script is still being read.
    private FogNote GetFogNote()
        => ShowsFogIn(_modes.Mode) && _levelFog.Value.Fog is { } fog
            ? SceneFog.GetNote(_document.Value.Level.Settings.Engine.Fog, fog, new FogSwitches(ShowFogBulbs, ShowDistanceFog), IsGameView)
            : FogNote.None;

    private bool ShowsFogIn(EditorMode mode)
        => mode == EditorMode.Lighting && (ShowFogBulbs || ShowDistanceFog);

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
