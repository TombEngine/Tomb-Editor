#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using TombLib.Utils;

namespace WadTool.Settings;

/// <summary>
/// What WadTool keeps between runs, in <c>WadToolSettings.json</c> of its user data folder. The record is immutable: a change makes a copy
/// with <see cref="IWadToolSettingsStore.Update"/>.
/// </summary>
/// <remarks>
/// <para>
/// The defaults are those of the earlier XML configuration (<see cref="Configuration"/>), which stays as the live object of a session and is filled from
/// this record by <see cref="WadToolSettingsMapper"/>. The file carries a version, which the store writes and reads (<see cref="WadToolSettingsStore.Upgrades"/>),
/// so a later change of the shape adds an upgrade step.
/// </para>
/// <para>
/// The property names follow the names of the old configuration without the group underscore (<c>AnimationEditor_ShowGrid</c> is
/// <see cref="AnimationEditorShowGrid"/>). The place and size of every window is one entry of <see cref="Windows"/>.
/// </para>
/// </remarks>
public sealed record WadToolSettings
{
    /// <summary>The most recent files that the list keeps.</summary>
    public const int MaxRecentFiles = RecentFileList.DefaultMaxCount;

    /// <summary>The name that <see cref="AnimationEditorSoundPreviewType"/> has by default (a name of <see cref="SoundPreviewType"/>).</summary>
    public const string DefaultSoundPreviewType = nameof(SoundPreviewType.Land);

    // Log.

    /// <summary>Gets the name of the lowest level that the log writes (<c>Trace</c>, <c>Debug</c>, <c>Info</c>, <c>Warn</c>, <c>Error</c>, <c>Fatal</c> or <c>Off</c>).</summary>
    public string LogMinLevel { get; init; } = "Debug";

    /// <summary>Gets a value indicating whether the log is written to a file.</summary>
    public bool LogWriteToFile { get; init; } = true;

    /// <summary>Gets the number of old log files that are kept; zero keeps none.</summary>
    /// <remarks>The name in the file is new: under the old one, every file holds the 0 that was the default, which nobody chose.</remarks>
    [JsonPropertyName("oldLogCount")]
    public int LogArchiveCount { get; init; } = Logging.DefaultArchiveCount;

    // Tool.

    /// <summary>Gets a value indicating whether an encrypted wad is decrypted when it is imported. Only the file can change it.</summary>
    public bool AllowWadDecryption { get; init; }

    /// <summary>Gets a value indicating whether the program starts with an empty destination wad.</summary>
    public bool MakeEmptyWadAtStartup { get; init; }

    /// <summary>Gets a value indicating whether the textures of copied objects are consolidated at once.</summary>
    public bool AutoConsolidateTexturesOnCopy { get; init; }

    /// <summary>Gets the path of the level project (<c>.prj2</c>) that gives the reference objects, or an empty string for none.</summary>
    public string ReferenceProject { get; init; } = string.Empty;

    // User interface.

    /// <summary>Gets the id of the color theme (<c>darkui.dark</c>, a bundled theme or a file of the user themes), or <see langword="null"/> until a theme is chosen, which means Dark.</summary>
    public string? ColorThemeId { get; init; }

    // Animation editor.

    /// <summary>Gets the number of steps that the undo of the animation editor keeps.</summary>
    public int AnimationEditorUndoDepth { get; init; } = 30;

    /// <summary>Gets a value indicating whether a played chain of animations rewinds when it ends.</summary>
    public bool AnimationEditorRewindAfterChainPlayback { get; init; } = true;

    /// <summary>Gets a value indicating whether the grid scrolls with the animation.</summary>
    public bool AnimationEditorScrollGrid { get; init; } = true;

    /// <summary>Gets a value indicating whether the grid is put back after a change of the position.</summary>
    public bool AnimationEditorRecoverGridAfterPositionChange { get; init; }

    /// <summary>Gets a value indicating whether the grid is drawn.</summary>
    public bool AnimationEditorShowGrid { get; init; } = true;

    /// <summary>Gets a value indicating whether the collision box is drawn.</summary>
    public bool AnimationEditorShowCollisionBox { get; init; } = true;

    /// <summary>Gets a value indicating whether the gizmo is drawn.</summary>
    public bool AnimationEditorShowGizmo { get; init; } = true;

    /// <summary>Gets a value indicating whether a playing animation is smoothed between its frames.</summary>
    public bool AnimationEditorSmoothAnimation { get; init; } = true;

    /// <summary>Gets a value indicating whether the animations of a chain play one after the other.</summary>
    public bool AnimationEditorChainPlayback { get; init; }

    /// <summary>Gets a value indicating whether the sounds of an animation play with it.</summary>
    public bool AnimationEditorSoundPreview { get; init; }

    /// <summary>Gets a value indicating whether the values of a state change are kept inside the range of the animation.</summary>
    public bool AnimationEditorClampStateChangeValues { get; init; } = true;

    /// <summary>Gets a value indicating whether the skin is drawn.</summary>
    public bool AnimationEditorShowSkin { get; init; } = true;

    /// <summary>Gets the layout of the docked views of the animation editor, as a document of the docking library, or an empty string for the built-in layout.</summary>
    public string AnimationEditorDockLayout { get; init; } = string.Empty;

    /// <summary>Gets the version of the layout that <see cref="AnimationEditorDockLayout"/> was written for.</summary>
    public int AnimationEditorDockLayoutVersion { get; init; }

    /// <summary>Gets the name of the surface whose sounds the preview plays (a name of <see cref="SoundPreviewType"/>).</summary>
    public string AnimationEditorSoundPreviewType { get; init; } = DefaultSoundPreviewType;

    // Mesh editor.

    /// <summary>Gets a value indicating whether the mouse wheel moves the texture instead of zooming it.</summary>
    public bool MeshEditorMouseWheelMovesTheTextureInsteadOfZooming { get; init; }

    /// <summary>Gets a value indicating whether the grid is drawn.</summary>
    public bool MeshEditorDrawGrid { get; init; }

    /// <summary>Gets a value indicating whether the textures are filtered.</summary>
    public bool MeshEditorBilinear { get; init; }

    /// <summary>Gets a value indicating whether the mesh is drawn as wires.</summary>
    public bool MeshEditorWireframe { get; init; }

    /// <summary>Gets a value indicating whether the transparent parts of the textures are cut out.</summary>
    public bool MeshEditorAlphaTest { get; init; } = true;

    /// <summary>Gets the preferred graphics API for all viewports.</summary>
    public string Rendering3DBackend { get; init; } = "Vulkan";

    // Rendering of the text in the 3D views.

    /// <summary>Gets the name of the font of the text in the 3D views.</summary>
    public string Rendering3DFontName { get; init; } = "Segoe UI";

    /// <summary>Gets the size of the font of the text in the 3D views.</summary>
    public int Rendering3DFontSize { get; init; } = 16;

    /// <summary>Gets a value indicating whether the font of the text in the 3D views is bold.</summary>
    public bool Rendering3DFontIsBold { get; init; } = true;

    /// <summary>Gets a value indicating whether the text overlays are drawn in the 3D views.</summary>
    public bool Rendering3DDrawFontOverlays { get; init; } = true;

    // Navigation and rendering of an item in the 3D views.

    /// <summary>Gets the speed of the zoom with the mouse wheel.</summary>
    public float RenderingItemNavigationSpeedMouseWheelZoom { get; init; } = 6.0f;

    /// <summary>Gets the speed of the zoom with the mouse.</summary>
    public float RenderingItemNavigationSpeedMouseZoom { get; init; } = 800.0f;

    /// <summary>Gets the speed of the translation with the mouse.</summary>
    public float RenderingItemNavigationSpeedMouseTranslate { get; init; } = 1500.0f;

    /// <summary>Gets the speed of the rotation with the mouse.</summary>
    public float RenderingItemNavigationSpeedMouseRotate { get; init; } = 4.0f;

    /// <summary>Gets the field of view of the camera in degrees.</summary>
    public float RenderingItemFieldOfView { get; init; } = 50.0f;

    /// <summary>Gets a value indicating whether the debug information is drawn.</summary>
    public bool RenderingItemShowDebugInfo { get; init; }

    /// <summary>Gets a value indicating whether the edges are smoothed.</summary>
    public bool RenderingItemAntialias { get; init; } = true;

    /// <summary>Gets a value indicating whether the preview animates.</summary>
    public bool RenderingItemAnimate { get; init; } = true;

    /// <summary>Gets the color that clears the 3D views.</summary>
    public WadToolColor RenderingItemBackgroundColor { get; init; } = new(0.65f, 0.65f, 0.65f, 1.0f);

    // Gizmos.

    /// <summary>Gets the size of the gizmo of the static editor.</summary>
    public float GizmoStaticSize { get; init; } = 1536.0f;

    /// <summary>Gets the size of the cone of the translation handle of the gizmo of the static editor.</summary>
    public float GizmoStaticTranslationConeSize { get; init; } = 220.0f;

    /// <summary>Gets the size of the center cube of the gizmo of the static editor.</summary>
    public float GizmoStaticCenterCubeSize { get; init; } = 128.0f;

    /// <summary>Gets the size of the cube of the scale handle of the gizmo of the static editor.</summary>
    public float GizmoStaticScaleCubeSize { get; init; } = 128.0f;

    /// <summary>Gets the thickness of the lines of the gizmo of the static editor.</summary>
    public float GizmoStaticLineThickness { get; init; } = 45.0f;

    /// <summary>Gets the size of the gizmo of the skeleton editor.</summary>
    public float GizmoSkeletonSize { get; init; } = 512.0f;

    /// <summary>Gets the size of the cone of the translation handle of the gizmo of the skeleton editor.</summary>
    public float GizmoSkeletonTranslationConeSize { get; init; } = 110.0f;

    /// <summary>Gets the size of the center cube of the gizmo of the skeleton editor.</summary>
    public float GizmoSkeletonCenterCubeSize { get; init; } = 64.0f;

    /// <summary>Gets the size of the cube of the scale handle of the gizmo of the skeleton editor.</summary>
    public float GizmoSkeletonScaleCubeSize { get; init; } = 64.0f;

    /// <summary>Gets the thickness of the lines of the gizmo of the skeleton editor.</summary>
    public float GizmoSkeletonLineThickness { get; init; } = 16.0f;

    /// <summary>Gets the size of the gizmo of the animation editor.</summary>
    public float GizmoAnimationEditorSize { get; init; } = 128.0f;

    /// <summary>Gets the size of the cone of the translation handle of the gizmo of the animation editor.</summary>
    public float GizmoAnimationEditorTranslationConeSize { get; init; } = 48.0f;

    /// <summary>Gets the size of the center cube of the gizmo of the animation editor.</summary>
    public float GizmoAnimationEditorCenterCubeSize { get; init; } = 24.0f;

    /// <summary>Gets the size of the cube of the scale handle of the gizmo of the animation editor.</summary>
    public float GizmoAnimationEditorScaleCubeSize { get; init; } = 24.0f;

    /// <summary>Gets the thickness of the lines of the gizmo of the animation editor.</summary>
    public float GizmoAnimationEditorLineThickness { get; init; } = 6.0f;

    /// <summary>Gets a value indicating whether the arrows of a gizmo point along the axes of the object that it moves instead of those of the world.</summary>
    public bool GizmoArrowsFollowObject { get; init; }

    // Geometry import and export.

    /// <summary>Gets the name of the preset that the last import of geometry used, or <see langword="null"/> for none.</summary>
    public string? GeometryIOLastUsedGeometryImportPresetName { get; init; }

    /// <summary>Gets the name of the preset that the last export of geometry used, or <see langword="null"/> for none.</summary>
    public string? GeometryIOLastUsedGeometryExportPresetName { get; init; }

    /// <summary>Gets the name of the preset that the last import or export of an animation used, or <see langword="null"/> for none.</summary>
    public string? GeometryIOLastUsedAnimationPresetName { get; init; }

    // Windows and lists.

    /// <summary>
    /// Gets the place and size of the windows as they were when each closed, by the key of the window (<c>FormMain</c>, <c>FormMeshEditor</c> and so on). The
    /// store keeps an entry for every key in <see cref="WadToolWindowPlacement.DefaultKeys"/>.
    /// </summary>
    public IReadOnlyDictionary<string, WadToolWindowPlacement> Windows { get; init; } = WadToolWindowPlacement.Defaults;

    /// <summary>
    /// Gets the wads that were saved or opened last, each with the time of that opening, at most <see cref="MaxRecentFiles"/>. It has no counterpart in <see cref="Configuration"/>.
    /// </summary>
    /// <remarks>
    /// The list is a set for the merge of two instances (<see cref="WadToolSettingsStore"/>), which keeps no order. The time in each entry carries the order: opening a wad again
    /// replaces its entry with a newer one. <see cref="WadToolSettingsSession.RecentFiles"/> gives the paths, the newest first.
    /// </remarks>
    public IReadOnlyList<RecentFileEntry> RecentFiles { get; init; } = [];

    // Extensions.

    /// <summary>Gets the ids of the extensions that the user turned on. It has no counterpart in <see cref="Configuration"/>.</summary>
    public IReadOnlyList<string> ExtensionsTurnedOn { get; init; } = [];

    /// <summary>Gets the ids of the extensions whose item in the status bar the user has hidden. It has no counterpart in <see cref="Configuration"/>.</summary>
    public IReadOnlyList<string> ExtensionsHiddenInStatusBar { get; init; } = [];

    /// <summary>Gets the options of the extensions that differ from their defaults, as texts under the id of the extension and the name of the option. It has no counterpart in <see cref="Configuration"/>.</summary>
    public IReadOnlyDictionary<string, string> ExtensionOptions { get; init; } = FrozenDictionary<string, string>.Empty;

    /// <summary>Gets where the panels and windows of the extensions were and which panels were open, as texts by the key of each. It has no counterpart in <see cref="Configuration"/>.</summary>
    public IReadOnlyDictionary<string, string> ExtensionWindows { get; init; } = FrozenDictionary<string, string>.Empty;
}

/// <summary>
/// A color with four components, each from zero to one. It stands in the file for the vector of the configuration, which the JSON serializer does not
/// write as members.
/// </summary>
/// <param name="R">The red component.</param>
/// <param name="G">The green component.</param>
/// <param name="B">The blue component.</param>
/// <param name="A">The opacity.</param>
public sealed record WadToolColor(float R, float G, float B, float A);

/// <summary>
/// The place and size of a window, in device pixels, as it was when the window closed.
/// </summary>
/// <param name="Left">The left edge, or <see langword="null"/> when the window never closed, so the system chooses the place.</param>
/// <param name="Top">The top edge, or <see langword="null"/> when the window never closed.</param>
/// <param name="Width">The width of the window in its normal state.</param>
/// <param name="Height">The height of the window in its normal state.</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
public sealed record WadToolWindowPlacement(int? Left = null, int? Top = null, int Width = 0, int Height = 0, bool IsMaximized = false)
{
    /// <summary>Gets the placement of every window of the program before the user moved or resized it.</summary>
    public static IReadOnlyDictionary<string, WadToolWindowPlacement> Defaults { get; } = new Dictionary<string, WadToolWindowPlacement>
    {
        ["FormMain"] = new(Width: 1200, Height: 700),
        ["FormAnimatedTextures"] = new(Width: 885, Height: 694),
        ["FormAnimationEditor"] = new(Width: 1055, Height: 707),
        ["FormAnimationFixer"] = new(Width: 260, Height: 279),
        ["FormStateChangesEditor"] = new(Width: 596, Height: 299),
        ["FormAnimCommandsEditor"] = new(Width: 397, Height: 420),
        ["FormReplaceAnimCommands"] = new(Width: 811, Height: 460),
        ["FormMeshEditor"] = new(Width: 1055, Height: 707),
        ["FormMaterialEditor"] = new(Width: 537, Height: 560)
    }.ToFrozenDictionary();

    /// <summary>Gets the keys of the windows that every settings document has an entry for.</summary>
    public static IEnumerable<string> DefaultKeys
        => Defaults.Keys;
}
