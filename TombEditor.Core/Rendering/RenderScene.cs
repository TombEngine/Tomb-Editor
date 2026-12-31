using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using TombLib.Wad;
using TombEditor;
using TombEditor.Pathfinding;

namespace TombEditor.Rendering;

/// <summary>Texture resolution limits for WAD geometry in the level viewport.</summary>
public enum ObjectTextureQuality
{
    High,
    Medium,
    Low
}

/// <summary>
/// Immutable per-frame description of what the renderer should draw.
/// Built by Panel3D right before <see cref="LevelRenderer.RenderFrame"/>;
/// renderer passes read it without touching editor state directly.
///
/// <para>Carries enough selection / coloring info for <see cref="SectorTextureDefault"/>
/// to classify every sector face exactly like the legacy renderer does.</para>
/// </summary>
public readonly struct RenderScene
{
    public readonly Level     Level;
    public readonly Camera    Camera;
    public readonly Size      ViewportSize;
    public readonly Matrix4x4 ViewProjection;

    public readonly Room?              SelectedRoom;
    // The selected sectors of the selected room: a rectangle, or any shape.
    public readonly SectorRegion       Selection;
    public readonly RectangleInt2      HighlightArea;
    public readonly ArrowType          SelectionArrow;
    public readonly SectorColoringInfo ColoringInfo;
    public readonly bool               ShowIllegalSlopes;
    public readonly bool               ShowSeamCracks;
    public readonly bool               ShowSlideDirections;
    // The floor that the selected enemy can get to; null draws none.
    public readonly EnemyReachPicture? EnemyReach;

    /// <summary>Whether the marks of doors, trapdoors and balls are drawn, which only the geometry mode has.</summary>
    public readonly bool               ShowDirectionMarks;
    public readonly bool               ProbeAttributesThroughPortals;
    public readonly bool               HideHiddenRooms;
    public readonly bool               ShowMoveables;
    public readonly bool               ShowStatics;
    public readonly bool               ShowImportedGeometry;
    public readonly bool               ShowOtherObjects;
    public readonly bool               ShowServiceObjects;
    public readonly bool               ShowLightMeshes;
    public readonly bool               UseServiceSprites;
    public readonly bool               ShowLightingWhiteTextureOnly;
    public readonly bool               ShowHorizon;
    public readonly EditorMode         Mode;
    public readonly float              GridLineWidth;
    public readonly BaseGizmo.PublicState? GizmoState;
    // Highlighted objects (currently selected single object, or all members
    // of a selected ObjectGroup). Drives the red selection tint on
    // moveables / statics / imported geometry. May be null when nothing is
    // selected.
    public readonly HighlightedObjects? Highlighted;
    public readonly Vector4 SelectionTint;
    // Text overlay for this frame - room names, coordinates, object info,
    // cardinal directions, FPS. Built by Panel3D; the renderer only projects
    // and draws them. May be null when there is nothing to label.
    public readonly IReadOnlyList<TextLabel>? Labels;
    public readonly OverlayFont LabelFont;
    public readonly ObjectTextureQuality ObjectQuality;
    // Editor overlay geometry toggles (drawn by EditorGeometryRenderer).
    public readonly bool ShowRealTintForObjects;
    public readonly bool ShowRoomLightsOnObjects;
    public readonly bool DisablePickingForImportedGeometry;
    public readonly bool HideObjectSelection;
    public readonly bool ShowExtraBlendingModes;
    public readonly bool HideTransparentFaces;
    public readonly bool BilinearFilter;
    public readonly bool ShowBrushTextures;
    public readonly bool ShowGhostBlocks;
    public readonly bool ShowGhostMarkers;
    public readonly bool ShowVolumeMarkers;
    public readonly bool ShowVolumeGeometry;
    public readonly bool ShowBoundingBoxes;
    public readonly bool ShowRoomBounds;
    public readonly IReadOnlyList<Room>? SelectedRooms;
    // Selected object's vertical line down to the floor under it (world space).
    public readonly (Vector3 From, Vector3 To)? ObjectHeightLine;
    // Brush center stores the world position and radius. Negative rotation hides the direction line.
    public readonly (int Shape, Vector4 Center, Vector4 Color, float Rotation)? Brush;
    // Flyby depth-of-field overlay (TombEngine) - sampled preview frame or selected camera.
    public readonly (Vector4 CenterRange, Vector4 DirectionDistance, Vector4 ColorStrength)? Dof;
    // Sector split highlighted in the editor (0 = none) - drives the split-highlight ribbons.
    public readonly int HighlightedSplit;
    // Flyby sequence whose solid path tube should be drawn (-1 = none selected).
    public readonly int FlybyPathSequence;
    // Editor's configured ColorTrigger - base colour for volume rendering
    // (the actual normal / selected / disabled shades are derived from it).
    public readonly Vector4 VolumeColor;
    // Editor's configured ColorFloor - base colour for the ghost-block solid
    // body fill (derived shades match the legacy DrawGhostBlockBodies formula).
    public readonly Vector4 GhostBlockColor;
    public readonly float GhostBlockUnfold;
    // A moveable that is not part of the level, such as the Lara that a look stands in its picture to show the scale.
    public readonly (WadMoveable Moveable, Matrix4x4 Transform)? ScaleFigure;
    // The scale of the cross over the middle of the view; 0 draws none.
    public readonly float CrosshairScale;
    // The size in pixels of the icon of a selected volume, which is drawn below the gizmo; 0 leaves it as large as the others and above the gizmo.
    public readonly float SelectedVolumeIconSize;
    // What a click would select and the pointer shows before it: a volume, whose outline lights up, or an emitter whose model is left out, which gets a box.
    public readonly PositionBasedObjectInstance? PointedObject;
    // How many pixels the lines of the outline of a volume are thick.
    public readonly float PointedVolumeLineWidth;

    /// <summary>The number of pixels of the screen for one pixel at 100% scaling.</summary>
    public readonly float DisplayScale;
    // The time that the animations have been running; null shows every face as it is painted, and the flames stand still.
    public readonly TimeSpan? AnimationTime;
    // Whether the emitters among the moveables show their flames, smoke, water and flies.
    public readonly bool ShowParticleEffects;
    // The fog of the game over the textures; null shows none.
    public readonly SceneFog? Fog;
    // The lines of extensions by their room; null while there are none.
    public readonly IReadOnlyDictionary<Room, MarkLine[]>? MarkLines;
    // The rooms whose lines are drawn: all that the view shows, because a line can reach out of a room that the camera does not see.
    public readonly IReadOnlyList<Room> MarkRooms;

    public RenderScene(
        Level             level,
        Camera            camera,
        Size              viewportSize,
        Matrix4x4         viewProjection,
        Room?             selectedRoom,
        SectorRegion      selection,
        RectangleInt2     highlightArea,
        ArrowType         selectionArrow,
        SectorColoringInfo coloringInfo,
        bool              showIllegalSlopes,
        bool              showSlideDirections,
        bool              probeAttributesThroughPortals,
        bool              hideHiddenRooms,
        bool              showMoveables,
        bool              showStatics,
        bool              showImportedGeometry,
        bool              showOtherObjects,
        bool              showLightMeshes,
        bool              showLightingWhiteTextureOnly,
        bool              showHorizon,
        EditorMode        mode,
        float             gridLineWidth,
        BaseGizmo.PublicState? gizmoState = null,
        HighlightedObjects? highlighted = null,
        Vector4? selectionTint = null,
        IReadOnlyList<TextLabel>? labels = null,
        bool showGhostBlocks = false,
        bool showVolumes = false,
        bool showBoundingBoxes = false,
        bool showRoomBounds = false,
        (Vector3 From, Vector3 To)? objectHeightLine = null,
        (int Shape, Vector4 Center, Vector4 Color, float Rotation)? brush = null,
        (Vector4 CenterRange, Vector4 DirectionDistance, Vector4 ColorStrength)? dof = null,
        int highlightedSplit = 0,
        int flybyPathSequence = -1,
        Vector4 volumeColor = default,
        Vector4 ghostBlockColor = default,
        bool showExtraBlendingModes = true,
        bool hideTransparentFaces = true,
        bool bilinearFilter = true,
        bool showBrushTextures = true,
        bool showRealTintForObjects = false,
        bool disablePickingForImportedGeometry = false,
        bool hideObjectSelection = false,
        bool useServiceSprites = true,
        OverlayFont labelFont = default,
        ObjectTextureQuality objectQuality = ObjectTextureQuality.High,
        bool cameraPreview = false,
        float ghostBlockUnfold = 1.0f,
        IReadOnlyList<Room>? selectedRooms = null,
        bool showSeamCracks = false,
        (WadMoveable Moveable, Matrix4x4 Transform)? scaleFigure = null,
        float crosshairScale = 0.0f,
        TimeSpan? animationTime = null,
        bool showRoomLightsOnObjects = false,
        SceneFog? fog = null,
        float selectedVolumeIconSize = 0.0f,
        PositionBasedObjectInstance? pointedObject = null,
        float pointedVolumeLineWidth = 2.0f,
        float displayScale = 1.0f,
        IReadOnlyDictionary<Room, MarkLine[]>? markLines = null,
        IReadOnlyList<Room>? markRooms = null,
        bool showParticleEffects = false,
        EnemyReachPicture? enemyReach = null,
        bool showDirectionMarks = false)
    {
        Level                         = level;
        Camera                        = camera;
        ViewportSize                  = viewportSize;
        ViewProjection                = viewProjection;
        SelectedRoom                  = selectedRoom;
        SelectedRooms                 = selectedRooms;
        Selection                     = selection;
        HighlightArea                 = highlightArea;
        SelectionArrow                = selectionArrow;
        ColoringInfo                  = coloringInfo;
        ShowIllegalSlopes             = showIllegalSlopes;
        ShowSeamCracks                = showSeamCracks;
        MarkLines                     = cameraPreview ? null : markLines;
        MarkRooms                     = markRooms ?? [];
        ShowSlideDirections           = showSlideDirections;
        EnemyReach                    = cameraPreview ? null : enemyReach;
        ShowDirectionMarks            = showDirectionMarks && showMoveables && mode == EditorMode.Geometry && !cameraPreview;
        ProbeAttributesThroughPortals = probeAttributesThroughPortals;
        HideHiddenRooms               = hideHiddenRooms;
        ShowMoveables                 = showMoveables;
        ShowStatics                   = showStatics;
        ShowImportedGeometry          = showImportedGeometry;
        ShowOtherObjects              = showOtherObjects;
        ShowServiceObjects            = showOtherObjects && !cameraPreview;
        ShowLightMeshes               = showLightMeshes;
        UseServiceSprites             = useServiceSprites;
        ShowLightingWhiteTextureOnly  = showLightingWhiteTextureOnly;
        ShowHorizon                   = showHorizon;
        Mode                          = mode;
        GridLineWidth                 = gridLineWidth;
        GizmoState                    = gizmoState;
        Highlighted                   = highlighted;
        SelectionTint                 = selectionTint ?? new Vector4(1f, 0f, 0f, 1f);
        Labels                        = labels;
        LabelFont                     = labelFont;
        ObjectQuality                 = objectQuality;
        ShowGhostBlocks               = showGhostBlocks;
        ShowGhostMarkers              = showGhostBlocks && !cameraPreview;
        ShowVolumeMarkers             = showVolumes && !cameraPreview;
        ShowVolumeGeometry            = showVolumes && level.Settings.Engine.Objects.HasVolumes;
        ShowBoundingBoxes             = showBoundingBoxes;
        ShowRoomBounds                = showRoomBounds;
        ObjectHeightLine              = objectHeightLine;
        Brush                         = brush;
        Dof                           = dof;
        HighlightedSplit              = highlightedSplit;
        FlybyPathSequence             = flybyPathSequence;
        VolumeColor                   = volumeColor;
        GhostBlockColor               = ghostBlockColor;
        GhostBlockUnfold              = ghostBlockUnfold;
        ScaleFigure                   = scaleFigure;
        CrosshairScale                = crosshairScale;
        AnimationTime                 = animationTime;
        ShowParticleEffects           = showParticleEffects && showMoveables;
        Fog                           = fog;
        SelectedVolumeIconSize        = selectedVolumeIconSize;
        PointedObject                 = pointedObject;
        PointedVolumeLineWidth        = pointedVolumeLineWidth;
        DisplayScale                  = displayScale;
        ShowRealTintForObjects = showRealTintForObjects;
        ShowRoomLightsOnObjects = showRoomLightsOnObjects;
        DisablePickingForImportedGeometry = disablePickingForImportedGeometry;
        HideObjectSelection = hideObjectSelection;
        ShowExtraBlendingModes = showExtraBlendingModes;
        HideTransparentFaces = hideTransparentFaces;
        BilinearFilter = bilinearFilter;
        ShowBrushTextures = showBrushTextures;
    }

    /// <summary>Tells whether a line of an extension is drawn. One at an object is not while the selection is hidden, so that nothing covers the object whose color the user picks.</summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> when it is drawn.</returns>
    public bool Shows(in MarkLine line)
        => !HideObjectSelection || !line.IsAtObject;

    /// <summary>Texturing mode renders real textures full-bright, grid off.</summary>
    public bool TexturingMode => Mode == EditorMode.FaceEdit;
    /// <summary>Lighting mode renders real textures modulated by vertex lighting, grid off.</summary>
    public bool LightingMode => Mode == EditorMode.Lighting;

    /// <summary>
    /// One of three rendering strategies for a room's vertex buffer. Used as
    /// the mesh-cache invalidation key - flipping modes drops every cached
    /// room so it gets rebuilt with the new strategy.
    /// </summary>
    public enum RoomDrawKind : byte
    {
        /// <summary>Sector classification colours + sector overlay sprites + grid.</summary>
        Geometry,
        /// <summary>Real textures full-bright (FaceEdit / ObjectPlacement); faces without a texture as in <see cref="Geometry"/>, invisible faces as their grid outline.</summary>
        Texturing,
        /// <summary>Real textures x per-vertex lighting (Lighting); faces without a texture as in <see cref="Texturing"/>.</summary>
        Lighting,
    }

    public RoomDrawKind DrawKind => GetDrawKind(Mode, ShowBrushTextures);

    /// <summary>Tells how the faces of the rooms are drawn in a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <param name="showBrushTextures">Whether the object mode shows textures.</param>
    /// <returns>How they are drawn.</returns>
    public static RoomDrawKind GetDrawKind(EditorMode mode, bool showBrushTextures) => mode switch
    {
        // FaceEdit + ObjectPlacement render textures full-bright with no
        // grid; they only differ in cursor / brush behaviour, not in the
        // room mesh build.
        EditorMode.FaceEdit        => RoomDrawKind.Texturing,
        EditorMode.ObjectPlacement => showBrushTextures ? RoomDrawKind.Texturing : RoomDrawKind.Geometry,
        EditorMode.Lighting        => RoomDrawKind.Lighting,
        _                          => RoomDrawKind.Geometry,
    };
}
