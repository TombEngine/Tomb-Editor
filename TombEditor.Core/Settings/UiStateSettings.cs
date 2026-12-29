using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// What Tomb Editor keeps for the user by itself between runs: the places of the windows, the layouts, the last tools, the last files and the choices of the
/// tool panels. Nothing here is a choice that a person makes in the Options window, so it sits in the page <see cref="PageId"/>, which the window leaves out.
/// </summary>
/// <remarks>
/// Every id starts with <see cref="IdPrefix"/>, so the values live in the state file of the editor, apart from the settings that a person edits
/// (<see cref="TombEditorSettingsFiles"/>).
/// </remarks>
public static class UiStateSettings
{
    /// <summary>
    /// Gets the page of the settings that the Options window leaves out.
    /// </summary>
    public const string PageId = "State";

    /// <summary>
    /// Gets the start of the id of every value of the UI state.
    /// </summary>
    public const string IdPrefix = "state.";

    private const string Windows = PageId + "/Windows";
    private const string Tools = PageId + "/Tools";
    private const string Files = PageId + "/Files";
    private const string ObjectBrush = PageId + "/ObjectBrush";
    private const string Panels = PageId + "/Panels";

    /// <summary>
    /// The buttons of the main toolbar that a new user sees, in order; <c>|</c> is a separator.
    /// </summary>
    private static readonly string[] s_defaultToolbarButtons =
    [
        "2D", "3D", "FaceEdit", "ObjectPlacement", "LightingMode", "DrawWhiteLighting", "|",
        "Undo", "Redo", "|",
        "CenterCamera", "ToggleFlyMode", "GizmoFollowsObject", "|",
        "DrawPortals", "DrawAllRooms", "DrawHorizon",
        "DrawRoomNames", "DrawCardinalDirections",
        "DrawIllegalSlopes", "DrawSeamCracks", "DrawSlideDirections", "DrawEnemyReach", "DisableHiddenRoomPicking", "DisableGeometryPicking", "DrawEffects", "DrawObjects", "|",
        "FlipMap", "|",
        "Copy", "Paste", "Stamp", "|",
        "OpacityNone", "OpacitySolidFaces", "OpacityTraversableFaces", "Mirror", "|",
        "AddCamera", "AddFlybyCamera", "AddSink", "AddSoundSource", "AddImportedGeometry", "AddGhostBlock", "AddMemo", "|",
        "CompileLevel", "CompileLevelAndPlay", "CompileAndPlayPreview"
    ];

    /// <summary>
    /// Gets the name of the main window in <see cref="WindowPlacements"/>.
    /// </summary>
    public const string MainWindow = "Main";

    // Where each window opens until it is moved: at the place its start chooses, at its own size (zero: the size of its content), the main window maximized.
    private static readonly Dictionary<string, WindowPlacement> s_defaultWindowPlacements = new(StringComparer.Ordinal)
    {
        [MainWindow] = new(null, null, 1212, 763, true),
        ["AnimatedTextures"] = new(null, null, 885, 694, false),
        ["BumpMaps"] = new(null, null, 440, 600, false),
        ["FootStepSounds"] = new(null, null, 440, 600, false),
        ["ImportedGeometry"] = new(null, null, 830, 488, false),
        ["LevelSettings"] = new(null, null, 800, 540, false),
        ["Search"] = new(null, null, 650, 350, false),
        ["Sprite"] = new(null, null, 350, 370, false),
        ["Moveable"] = new(null, null, 232, 254, false),
        ["FlybyCamera"] = new(null, null, 561, 461, false),
        ["Static"] = new(null, null, 237, 418, false),
        ["ReplaceObject"] = new(null, null, 600, 264, false),
        ["RoomProperties"] = new(null, null, 280, 450, false),
        ["TextureRemap"] = new(null, null, 710, 730, false),
        ["Trigger"] = new(null, null, 0, 0, false),
        ["FindTextures"] = new(null, null, 330, 450, false),
        ["Memo"] = new(null, null, 350, 200, false),
        ["EventSetEditor"] = new(null, null, 930, 460, false),
        ["Transform"] = new(null, null, 345, 171, false),
        ["MaterialEditor"] = new(null, null, 537, 724, false)
    };

    public static SettingDescriptor<IReadOnlyDictionary<string, WindowPlacement>> WindowPlacements { get; } = State<IReadOnlyDictionary<string, WindowPlacement>>(
        "state.windowPlacements", Windows, s_defaultWindowPlacements,
        "Window places", "Where each window was when it closed, by the name of the window (Main is the main window).",
        static value => NoNullEntry([.. value.Values]));

    public static SettingDescriptor<LayoutState> CurrentLayout { get; } = State(
        "state.layout.current", Windows, LayoutState.Default,
        "Current layout", "The docked panels and the floating toolboxes of the main window as they are now.");

    /// <summary>
    /// Gets the number of saved layouts that the commands of the layouts switch to.
    /// </summary>
    public const int MaxSavedLayouts = 10;

    public static SettingDescriptor<IReadOnlyList<LayoutState>> SavedLayouts { get; } = State<IReadOnlyList<LayoutState>>(
        "state.layout.saved", Windows, [],
        "Saved layouts", "The layouts that the user saved by name, in the order of the menu.",
        NoNullEntry);

    public static SettingDescriptor<string> ActiveLayoutName { get; } = State(
        "state.layout.activeName", Windows, string.Empty,
        "Active layout", "The name of the saved layout that is in use; empty for the built-in one.");

    /// <summary>Gets the buttons of the main toolbar.</summary>
    /// <remarks>
    /// Everybody starts with the new buttons of version 3.0, so the buttons of older versions are not imported, and the id is not <c>state.toolbar.buttons</c>, under which earlier builds of 3.0
    /// saved theirs.
    /// </remarks>
    public static SettingDescriptor<IReadOnlyList<string>> ToolbarButtons { get; } = State<IReadOnlyList<string>>(
        "state.toolbar.mainButtons", Windows, s_defaultToolbarButtons,
        "Toolbar buttons", "The buttons of the main toolbar, in order, by the name of their command; | is a separator.",
        NoNullEntry);

    public static SettingDescriptor<int> EventSetEditorSplitterDistance { get; } = State(
        "state.eventSetEditor.splitterDistance", Windows, 250,
        "Event set editor splitter", "Where the splitter of the event set editor was, in pixels from the left.",
        static value => value >= 0 ? null : "The distance is not negative.");

    public static SettingDescriptor<ToolState> LastGeometryTool { get; } = State(
        "state.lastTool.geometry", Tools, new ToolState(EditorToolType.Selection, true, PaintGridSize.Grid2x2),
        "Last geometry tool", "The tool that the Geometry mode had last.");

    public static SettingDescriptor<ToolState> LastTexturingTool { get; } = State(
        "state.lastTool.texturing", Tools, new ToolState(EditorToolType.Brush, true, PaintGridSize.Grid2x2),
        "Last texturing tool", "The tool that the Face Edit and Lighting modes had last.");

    public static SettingDescriptor<ToolState> LastObjectPlacementTool { get; } = State(
        "state.lastTool.objectPlacement", Tools, new ToolState(EditorToolType.Brush, true, PaintGridSize.Grid2x2),
        "Last object placement tool", "The tool that the Object Placement mode had last.");

    public static SettingDescriptor<bool> GridPaintCountsWallPieces { get; } = State(
        "state.gridPaint.countWallPieces", Tools, false,
        "Count wall pieces as rows", "Whether each piece of a wall takes one row of the texture of the grid paint tool, instead of a part by its height.");

    public static SettingDescriptor<IReadOnlyList<string>> RecentLevelFiles { get; } = State<IReadOnlyList<string>>(
        "state.recentLevelFiles", Files, [],
        "Recent levels", "The level files that were opened last, the newest first.",
        NoNullEntry);

    public static SettingDescriptor<string> GeometryImportPreset { get; } = State(
        "state.geometryIO.importPreset", Files, string.Empty,
        "Last geometry import preset", "The name of the preset that the geometry import used last; empty for none.");

    public static SettingDescriptor<string> GeometryExportPreset { get; } = State(
        "state.geometryIO.exportPreset", Files, string.Empty,
        "Last geometry export preset", "The name of the preset that the geometry export used last; empty for none.");

    public static SettingDescriptor<IReadOnlyList<string>> ColorPickerCustomColors { get; } = State<IReadOnlyList<string>>(
        "state.colorPicker.customColors", Panels, [],
        "Custom colors", "The custom colors of the color picker, one per slot, as #RRGGBB; an empty text is an empty slot.",
        static value => NoNullEntry(value) ?? (value.Count <= 16 && value.All(static color => color.Length == 0 || ColorText.TryParse(color, out _)) ? null : "The custom colors are at most 16 texts of the form #RRGGBB or empty."));

    public static SettingDescriptor<float> ContentBrowserTileWidth { get; } = State(
        "state.contentBrowser.tileWidth", Panels, 88.0f,
        "Content browser tile width", "The width of a tile of the content browser, in pixels.",
        static value => float.IsFinite(value) && value > 0.0f ? null : "The width is a positive number.");

    public static SettingDescriptor<float> TextureMapTileSelectionSize { get; } = State(
        "state.textureMap.tileSelectionSize", Panels, 64.0f,
        "Texture map tile size", "The size of the tile that a click selects in the texture map, in pixels of the texture.",
        static value => float.IsFinite(value) && value > 0.0f ? null : "The size is a positive number.");

    public static SettingDescriptor<bool> PaletteTextureSamplingMode { get; } = State(
        "state.palette.textureSamplingMode", Panels, false,
        "Palette texture sampling", "Whether the palette shows the colors sampled from the textures of the level.");

    public static SettingDescriptor<int> Map2DHintShownCount { get; } = State(
        "state.map2D.hintShownCount", Panels, 0,
        "2D map hint shown", "How many times the 2D map showed the hint about its mouse controls; it is shown three times.",
        static value => value >= 0 ? null : "The count is not negative.");

    public static SettingDescriptor<ObjectBrushShape> ObjectBrushShape { get; } = State(
        "state.objectBrush.shape", ObjectBrush, TombEditor.ObjectBrushShape.Circle,
        "Object brush shape", "The shape of the object brush.",
        static value => Enum.IsDefined(value) ? null : "The value names no shape.");

    public static SettingDescriptor<float> ObjectBrushRadius { get; } = BrushNumber("radius", 512.0f, "Object brush radius", "The radius of the object brush, in world units.");

    public static SettingDescriptor<float> ObjectBrushDensity { get; } = BrushNumber("density", 1.0f, "Object brush density", "How many objects the brush places in each area.");

    public static SettingDescriptor<float> ObjectBrushRotation { get; } = State(
        "state.objectBrush.rotation", ObjectBrush, 0.0f,
        "Object brush rotation", "The rotation of the objects that the brush places, in degrees.",
        static value => float.IsFinite(value) ? null : "The rotation is a number.");

    public static SettingDescriptor<float> ObjectBrushScaleMin { get; } = BrushNumber("scaleMin", 0.8f, "Object brush smallest scale", "The smallest scale of a placed object when the scale is random.");

    public static SettingDescriptor<float> ObjectBrushScaleMax { get; } = BrushNumber("scaleMax", 1.2f, "Object brush largest scale", "The largest scale of a placed object when the scale is random.");

    public static SettingDescriptor<bool> ObjectBrushRandomizeRotation { get; } = BrushFlag("randomizeRotation", true, "Random rotation", "Turns each placed object by a random angle.");

    public static SettingDescriptor<bool> ObjectBrushFollowMouseDirection { get; } = BrushFlag("followMouseDirection", false, "Follow mouse direction", "Turns each placed object the way the pointer moves.");

    public static SettingDescriptor<bool> ObjectBrushOrthogonal { get; } = BrushFlag("orthogonal", false, "Orthogonal rotation", "Turns the placed objects by quarter turns only.");

    public static SettingDescriptor<bool> ObjectBrushRandomizeScale { get; } = BrushFlag("randomizeScale", false, "Random scale", "Scales each placed object by a random amount between the smallest and the largest scale.");

    public static SettingDescriptor<bool> ObjectBrushPlaceInAdjacentRooms { get; } = BrushFlag("placeInAdjacentRooms", false, "Place in adjacent rooms", "Places objects in the rooms next to the current one too.");

    public static SettingDescriptor<bool> ObjectBrushFitToGround { get; } = BrushFlag("fitToGround", true, "Fit to ground", "Puts each placed object on the floor below it.");

    public static SettingDescriptor<bool> ObjectBrushAlignToGrid { get; } = BrushFlag("alignToGrid", false, "Align to grid", "Snaps each placed object to the grid of the sectors.");

    public static SettingDescriptor<bool> ObjectBrushShowTextures { get; } = BrushFlag("showTextures", true, "Show textures", "Shows the textures of the objects in the list of the object brush.");

    /// <summary>
    /// Gets every value of the UI state.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        WindowPlacements, CurrentLayout, SavedLayouts, ActiveLayoutName, ToolbarButtons, EventSetEditorSplitterDistance,
        LastGeometryTool, LastTexturingTool, LastObjectPlacementTool, GridPaintCountsWallPieces,
        RecentLevelFiles, GeometryImportPreset, GeometryExportPreset,
        ColorPickerCustomColors, ContentBrowserTileWidth, TextureMapTileSelectionSize, PaletteTextureSamplingMode, Map2DHintShownCount,
        ObjectBrushShape, ObjectBrushRadius, ObjectBrushDensity, ObjectBrushRotation, ObjectBrushScaleMin, ObjectBrushScaleMax, ObjectBrushRandomizeRotation,
        ObjectBrushFollowMouseDirection, ObjectBrushOrthogonal, ObjectBrushRandomizeScale, ObjectBrushPlaceInAdjacentRooms, ObjectBrushFitToGround, ObjectBrushAlignToGrid,
        ObjectBrushShowTextures
    ];

    private static SettingDescriptor<float> BrushNumber(string name, float defaultValue, string title, string description)
        => State("state.objectBrush." + name, ObjectBrush, defaultValue, title, description, static value => float.IsFinite(value) && value >= 0.0f ? null : "The value is a number that is not negative.");

    private static SettingDescriptor<bool> BrushFlag(string name, bool defaultValue, string title, string description)
        => State("state.objectBrush." + name, ObjectBrush, defaultValue, title, description);
}
