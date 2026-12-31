using System;
using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the 3D view: how it draws, what a click selects, how the camera moves and what the toolbar shows.
/// </summary>
public static class ViewportSettings
{
    private const string RenderingGroup = "Viewport/Rendering";
    private const string SelectionGroup = "Viewport/Selection";
    private const string CameraGroup = "Viewport/Camera";
    private const string TextGroup = "Viewport/Text";
    private const string DisplayGroup = "Viewport/Display";
    private const string KeyboardGroup = "Viewport/Keyboard";
    private const string MouseGroup = "Viewport/Mouse";

    // The names of the graphics APIs, which ViewportDevice knows them by.
    private static readonly string[] s_backends = ["Vulkan", "OpenGL", "DX11"];

    public static SettingDescriptor<string> Backend { get; } = Text(
        "viewport.backend", RenderingGroup, "Vulkan",
        "Graphics API (requires restart)", "The graphics API that draws the 3D views. Applies at the next start. When it is missing or cannot start, the editor uses the next one that works.",
        new SettingEditorHint.Choice(s_backends),
        static value => Array.IndexOf(s_backends, value) >= 0 ? null : "The value names no graphics API.");

    public static SettingDescriptor<bool> Antialias { get; } = Flag(
        "viewport.antialias", RenderingGroup, true,
        "Use antialiasing (requires restart)", "Smooths the edges of the 3D view. Applies at the next start.");

    public static SettingDescriptor<bool> HighQualityLightPreview { get; } = Flag(
        "viewport.highQualityLightPreview", RenderingGroup, false,
        "Use real Light Quality for preview", "Lights the rooms in the 3D view with the light quality of each light, as the compiled level is lit, instead of the fast preview.");

    public static SettingDescriptor<bool> AllowTexturingInLightingMode { get; } = Flag(
        "viewport.allowTexturingInLightingMode", RenderingGroup, true,
        "Allow texturing in Lighting mode", "Lets a click apply the texture in the Lighting mode, as in the Face Edit mode.");

    public static SettingDescriptor<bool> AlwaysShowCurrentRoomBounds { get; } = Flag(
        "viewport.alwaysShowCurrentRoomBounds", RenderingGroup, false,
        "Show room bounds rectangle", "Draws the bounds of the current room in every mode.");

    public static SettingDescriptor<bool> UseRoomEditorDirections { get; } = Flag(
        "viewport.useRoomEditorDirections", RenderingGroup, false,
        "Use winroomedit cardinal direction hints", "Names the directions as the old room editor did.");

    public static SettingDescriptor<bool> UseSpritesForServiceObjects { get; } = Flag(
        "viewport.useSpritesForServiceObjects", RenderingGroup, true,
        "Use flat icons for service objects", "Draws cameras, sinks, sound sources and the other service objects as flat icons instead of models.");

    public static SettingDescriptor<bool> ShowFps { get; } = Flag(
        "viewport.showFps", RenderingGroup, false,
        "Show FPS", "Shows how many frames the 3D view draws each second.");

    public static SettingDescriptor<bool> AnimateGhostBlockUnfolding { get; } = Flag(
        "viewport.animateGhostBlockUnfolding", RenderingGroup, true,
        "Animate ghost block unfolding", "Unfolds a selected ghost block with an animation.");

    public static SettingDescriptor<float> FieldOfView { get; } = Real(
        "viewport.fieldOfView", RenderingGroup, 50.0f, 10, 179, 1,
        "Field of view", "The vertical field of view of the 3D view, in degrees (10 to 179).", validMinimum: 0.001f, validMaximum: 179.999f);

    public static SettingDescriptor<int> DrawRoomsMaxDepth { get; } = Whole(
        "viewport.drawRoomsMaxDepth", RenderingGroup, 6, 0, 100,
        "Maximum portal room depth in 'Draw portals' mode", "How many portals deep the 3D view draws the neighbours of the current room while it draws through portals.");

    public static SettingDescriptor<float> LineWidth { get; } = Real(
        "viewport.lineWidth", RenderingGroup, 10.0f, 0, 100, 1,
        "Sector outline width", "The width of the outlines of the sectors in the 3D view, in pixels.");

    public static SettingDescriptor<int> ObjectQuality { get; } = Whole(
        "viewport.objectQuality", RenderingGroup, 0, 0, 2,
        "Object rendering quality (requires restart)", "The detail of the models of the 3D view: 0 is high, 1 medium, 2 low. Applies at the next start.");

    public static SettingDescriptor<bool> SafeMode { get; } = Flag(
        "viewport.safeMode", RenderingGroup, false,
        "Safe rendering mode", "Draws the 3D view with smaller textures, which need less graphics memory. The editor turns it on by itself when drawing ran out of memory. Applies at the next start.");

    public static SettingDescriptor<bool> BilinearFilter { get; } = Flag(
        "viewport.bilinearFilter", RenderingGroup, true,
        "Bilinear filtering", "Smooths the textures of the 3D view.");

    public static SettingDescriptor<bool> HideTransparentFaces { get; } = Flag(
        "viewport.hideTransparentFaces", RenderingGroup, true,
        "Hide transparent faces", "Leaves the faces with a transparent texture out of the 3D view.");

    public static SettingDescriptor<bool> ShowExtraBlendingModes { get; } = Flag(
        "viewport.showExtraBlendingModes", RenderingGroup, true,
        "Show extra blending modes", "Draws the additional blending modes of the faces as the engine draws them.");

    public static SettingDescriptor<bool> ShowLightingWhiteTextureOnly { get; } = Flag(
        "viewport.showLightingWhiteTextureOnly", RenderingGroup, false,
        "Show lighting on white texture", "Draws the lighting of the rooms on a white texture, without the textures.");

    public static SettingDescriptor<bool> ShowRealTintForObjects { get; } = Flag(
        "viewport.showRealTintForObjects", RenderingGroup, true,
        "Show real tint of objects", "Tints the objects with their color, as the engine does.");

    public static SettingDescriptor<bool> ShowRoomLightsOnObjects { get; } = Flag(
        "viewport.showRoomLightsOnObjects", RenderingGroup, false,
        "Show room lights on objects", "Lights moveables, merged static meshes, and imported geometry that is calculated from the room lights, as the game shows them. It needs the real tint of objects.");

    public static SettingDescriptor<bool> ShowFogBulbs { get; } = Flag(
        "viewport.showFogBulbs", RenderingGroup, false,
        "Show fog bulbs", "Draws the fog bulbs in the lighting mode, as the game shows them. In TR4 and TRNG they have the fog color of the script, and are not shown when the script turns Volumetric FX off.");

    public static SettingDescriptor<bool> ShowDistanceFog { get; } = Flag(
        "viewport.showDistanceFog", RenderingGroup, false,
        "Show distance fog", "Draws the fog in the distance in the lighting mode, while the camera flies or is previewed. In TR4 and TRNG it is black while the fog bulbs are shown and has the fog color of the script without them, unless the script turns Volumetric FX on or off itself.");

    public static SettingDescriptor<bool> ShowParticleEffects { get; } = Flag(
        "viewport.showParticleEffects", RenderingGroup, true,
        "Show particle effects", "Draws the flames, the smoke, the waterfalls and the fireflies of the emitters, as the engine of the level does. They stand still unless the textures and effects are animated. An emitter shows its model only where its effect is not shown. A box marks it while it is selected or under the pointer.");

    public static SettingDescriptor<bool> ShowLightRadius { get; } = Flag(
        "viewport.showLightRadius", RenderingGroup, true,
        "Show light radius", "Draws the radius of the selected light.");

    public static SettingDescriptor<bool> SelectObjectsInAnyRoom { get; } = Flag(
        "viewport.selectObjectsInAnyRoom", SelectionGroup, true,
        "Allow selection in any room", "Lets a click select an object of a room other than the current one.");

    public static SettingDescriptor<bool> AutoswitchCurrentRoom { get; } = Flag(
        "viewport.autoswitchCurrentRoom", SelectionGroup, false,
        "Automatically switch current room on mouse action", "Makes the room that a click lands in the current room.");

    public static SettingDescriptor<bool> SelectSplitSectorHalves { get; } = Flag(
        "viewport.selectSplitSectorHalves", SelectionGroup, true,
        "Clicking a split sector selects the half under the cursor", "Selects only the diagonal half of a split sector that the pointer is over.");

    public static SettingDescriptor<bool> RaiseConnectedDiagonalHalves { get; } = Flag(
        "viewport.raiseConnectedDiagonalHalves", SelectionGroup, true,
        "Raise connected diagonal halves with the selection", "Raises and lowers the diagonal halves next to the selection with it, so the floor stays joined.");

    public static SettingDescriptor<bool> AutoBookmarkSelectedObject { get; } = Flag(
        "viewport.autoBookmarkSelectedObject", SelectionGroup, false,
        "Automatically bookmark selected object", "Bookmarks every object that is selected.");

    public static SettingDescriptor<bool> DisablePickingForImportedGeometry { get; } = Flag(
        "viewport.disablePickingForImportedGeometry", SelectionGroup, false,
        "Disable geometry picking", "Lets a click pass through imported geometry.");

    public static SettingDescriptor<bool> DisablePickingForHiddenRooms { get; } = Flag(
        "viewport.disablePickingForHiddenRooms", SelectionGroup, false,
        "Disable hidden room picking", "Lets a click pass through the rooms that are hidden.");

    public static SettingDescriptor<bool> ResetCameraOnRoomSwitch { get; } = Flag(
        "viewport.resetCameraOnRoomSwitch", CameraGroup, true,
        "Reset camera on room switch", "Points the camera at a room when it becomes the current room.");

    public static SettingDescriptor<bool> AnimateCameraOnDoubleClickRoomSwitch { get; } = Flag(
        "viewport.animateCameraOnRoomSwitch", CameraGroup, true,
        "Animate camera on room switch", "Moves the camera smoothly to a room that a double click makes the current room.");

    public static SettingDescriptor<bool> AnimateCameraOnRelocation { get; } = Flag(
        "viewport.animateCameraOnRelocation", CameraGroup, true,
        "Animate camera on relocation", "Moves the camera smoothly when it is sent to an object or a sector.");

    public static SettingDescriptor<bool> AnimateCameraOnReset { get; } = Flag(
        "viewport.animateCameraOnReset", CameraGroup, true,
        "Animate camera on reset", "Moves the camera smoothly when it is reset.");

    public static SettingDescriptor<int> FlyModeMoveSpeed { get; } = Whole(
        "viewport.flyModeMoveSpeed", CameraGroup, 15, 0, 100,
        "Fly Mode move speed", "How fast the camera moves in fly mode.");

    public static SettingDescriptor<bool> ShowFlyModeCrosshair { get; } = Flag(
        "viewport.showFlyModeCrosshair", CameraGroup, true,
        "Draw crosshair in Fly Mode", "Marks the middle of the 3D view with a small cross while the camera flies and the pointer is hidden.");

    public static SettingDescriptor<string> FontName { get; } = Text(
        "viewport.fontName", TextGroup, "Segoe UI",
        "Font (requires restart)", "The font of the texts of the 3D view. Applies at the next start.", new SettingEditorHint.Font(), static value => string.IsNullOrWhiteSpace(value) ? "The font name cannot be empty." : null);

    public static SettingDescriptor<int> FontSize { get; } = Whole(
        "viewport.fontSize", TextGroup, 16, 0, 1000,
        "Font size (requires restart)", "The size of the texts of the 3D view, in points. Applies at the next start.");

    public static SettingDescriptor<bool> FontIsBold { get; } = Flag(
        "viewport.fontIsBold", TextGroup, true,
        "Bold font", "Draws the texts of the 3D view in bold.");

    public static SettingDescriptor<bool> DrawFontOverlays { get; } = Flag(
        "viewport.drawFontOverlays", TextGroup, true,
        "Draw dark rectangular text overlay", "Puts a dark box behind each text of the 3D view.");

    public static SettingDescriptor<bool> ShowRoomNames { get; } = Flag(
        "viewport.showRoomNames", TextGroup, false,
        "Show room names", "Writes the name of each room in the 3D view.");

    public static SettingDescriptor<bool> ShowPortals { get; } = Flag(
        "viewport.showPortals", DisplayGroup, false,
        "Draw portals", "Draws the rooms behind the portals of the current room.");

    public static SettingDescriptor<bool> ShowHorizon { get; } = Flag(
        "viewport.showHorizon", DisplayGroup, false,
        "Draw horizon", "Draws the horizon of the level behind the rooms.");

    public static SettingDescriptor<bool> ShowAllRooms { get; } = Flag(
        "viewport.showAllRooms", DisplayGroup, false,
        "Draw all rooms", "Draws every room of the level, not only the current one and its neighbours.");

    public static SettingDescriptor<bool> ShowIllegalSlopes { get; } = Flag(
        "viewport.showIllegalSlopes", DisplayGroup, false,
        "Draw illegal slopes", "Marks the slopes that Lara cannot stand on.");

    public static SettingDescriptor<bool> ShowSeamCracks { get; } = Flag(
        "viewport.showSeamCracks", DisplayGroup, false,
        "Draw seam cracks", "Marks the cracks between faces that do not meet.");

    public static SettingDescriptor<bool> ShowSlideDirections { get; } = Flag(
        "viewport.showSlideDirections", DisplayGroup, false,
        "Draw slide directions", "Draws the direction that each slope slides Lara to.");

    public static SettingDescriptor<bool> ShowEnemyReach { get; } = Flag(
        "viewport.showEnemyReach", DisplayGroup, false,
        "Draw enemy reach", "Tints the floor that the selected enemy can get to, by the pathfinding boxes of the level.");

    public static SettingDescriptor<bool> AnimateTexturesAndEffects { get; } = Flag(
        "viewport.animateTexturesAndEffects", DisplayGroup, false,
        "Animate textures and effects", "Plays the animated textures of the rooms, and lets the particle effects of the emitters move while they are shown.");

    public static SettingDescriptor<bool> ShowTriggerLinks { get; } = Flag(
        "viewport.showTriggerLinks", DisplayGroup, true,
        "Draw trigger links", "Draws lines from the selected trigger, or the triggers on the selected sectors, to what they act on, or to the selected object from its triggers.");

    public static SettingDescriptor<bool> ShowDirectionMarks { get; } = Flag(
        "viewport.showDirectionMarks", DisplayGroup, true,
        "Draw direction marks", "Marks in the geometry mode the hinge of doors and trapdoors, the way that a door slides, and where a ball rolls to. A ball that stays where it is has no mark, such as a boulder that is turned to a wall or up a slope.");

    public static SettingDescriptor<bool> ShowCardinalDirections { get; } = Flag(
        "viewport.showCardinalDirections", DisplayGroup, false,
        "Draw cardinal directions", "Writes the cardinal directions around the current room.");

    public static SettingDescriptor<bool> ShowMoveables { get; } = Flag(
        "viewport.showMoveables", DisplayGroup, true,
        "Draw moveables", "Draws the moveables.");

    public static SettingDescriptor<bool> ShowStatics { get; } = Flag(
        "viewport.showStatics", DisplayGroup, true,
        "Draw statics", "Draws the statics.");

    public static SettingDescriptor<bool> ShowImportedGeometry { get; } = Flag(
        "viewport.showImportedGeometry", DisplayGroup, true,
        "Draw imported geometry", "Draws the imported geometry.");

    public static SettingDescriptor<bool> ShowGhostBlocks { get; } = Flag(
        "viewport.showGhostBlocks", DisplayGroup, true,
        "Draw ghost blocks", "Draws the ghost blocks.");

    public static SettingDescriptor<bool> ShowVolumes { get; } = Flag(
        "viewport.showVolumes", DisplayGroup, true,
        "Draw volumes", "Draws the volumes.");

    public static SettingDescriptor<bool> ShowBoundingBoxes { get; } = Flag(
        "viewport.showBoundingBoxes", DisplayGroup, false,
        "Draw bounding boxes", "Draws the bounding boxes of the objects.");

    public static SettingDescriptor<bool> ShowOtherObjects { get; } = Flag(
        "viewport.showOtherObjects", DisplayGroup, true,
        "Draw other objects", "Draws the objects that are no moveable, static, imported geometry, ghost block or volume, such as lights and cameras.");

    public static SettingDescriptor<float> NavigationSpeedKeyRotate { get; } = Real(
        "viewport.keyRotateSpeed", KeyboardGroup, 0.30f, 0, 10, 0.1,
        "Keyboard rotation speed", "How fast the arrow keys turn the camera.");

    public static SettingDescriptor<float> NavigationSpeedKeyZoom { get; } = Real(
        "viewport.keyZoomSpeed", KeyboardGroup, 3000.0f, 0, 10000, 1,
        "Keyboard zoom speed", "How fast the keys zoom the camera.");

    public static SettingDescriptor<float> NavigationSpeedMouseWheelZoom { get; } = Real(
        "viewport.mouseWheelZoomSpeed", MouseGroup, 30.0f, 0, 100, 1,
        "Mouse wheel zoom speed", "How far one notch of the mouse wheel zooms.");

    public static SettingDescriptor<float> NavigationSpeedMouseZoom { get; } = Real(
        "viewport.mouseZoomSpeed", MouseGroup, 72000.0f, 0, 500000, 1,
        "Mouse drag zoom speed", "How fast a drag zooms the camera.");

    public static SettingDescriptor<float> NavigationSpeedMouseTranslate { get; } = Real(
        "viewport.mouseMoveSpeed", MouseGroup, 22000.0f, 0, 500000, 1,
        "Mouse move speed", "How fast a drag moves the camera.");

    public static SettingDescriptor<float> NavigationSpeedMouseRotate { get; } = Real(
        "viewport.mouseRotateSpeed", MouseGroup, 3.0f, 0, 100, 1,
        "Mouse rotation speed", "How fast a drag turns the camera.");

    public static SettingDescriptor<float> DragMouseSensitivity { get; } = Real(
        "viewport.dragMouseSensitivity", MouseGroup, 0.05f, 0, 1, 0.01,
        "Mouse drag tools sensitivity", "How far a drag of a geometry tool moves the sectors.");

    public static SettingDescriptor<bool> InvertMouseZoom { get; } = Flag(
        "viewport.invertMouseZoom", MouseGroup, false,
        "Invert mouse zoom", "Zooms in where a drag would zoom out.");

    public static SettingDescriptor<bool> CursorWarping { get; } = Flag(
        "viewport.cursorWarping", MouseGroup, true,
        "Warp cursor on edges", "Moves the pointer to the other side of the 3D view when a drag reaches its edge.");


    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        Backend, Antialias, HighQualityLightPreview, AllowTexturingInLightingMode, AlwaysShowCurrentRoomBounds, UseRoomEditorDirections, UseSpritesForServiceObjects, ShowFps,
        AnimateGhostBlockUnfolding, FieldOfView, DrawRoomsMaxDepth, LineWidth, ObjectQuality, SafeMode, BilinearFilter, HideTransparentFaces, ShowExtraBlendingModes,
        ShowLightingWhiteTextureOnly, ShowRealTintForObjects, ShowRoomLightsOnObjects, ShowFogBulbs, ShowDistanceFog, ShowParticleEffects, ShowLightRadius, SelectObjectsInAnyRoom, AutoswitchCurrentRoom,
        SelectSplitSectorHalves, RaiseConnectedDiagonalHalves, AutoBookmarkSelectedObject, DisablePickingForImportedGeometry, DisablePickingForHiddenRooms, ResetCameraOnRoomSwitch,
        AnimateCameraOnDoubleClickRoomSwitch, AnimateCameraOnRelocation, AnimateCameraOnReset, FlyModeMoveSpeed, ShowFlyModeCrosshair, FontName, FontSize, FontIsBold,
        DrawFontOverlays, ShowRoomNames, ShowPortals, ShowHorizon, ShowAllRooms, ShowIllegalSlopes, ShowSeamCracks, ShowSlideDirections, ShowEnemyReach, AnimateTexturesAndEffects, ShowTriggerLinks,
        ShowDirectionMarks, ShowCardinalDirections, ShowMoveables, ShowStatics, ShowImportedGeometry, ShowGhostBlocks, ShowVolumes, ShowBoundingBoxes, ShowOtherObjects, NavigationSpeedKeyRotate, NavigationSpeedKeyZoom,
        NavigationSpeedMouseWheelZoom, NavigationSpeedMouseZoom, NavigationSpeedMouseTranslate, NavigationSpeedMouseRotate, DragMouseSensitivity, InvertMouseZoom,
        CursorWarping
    ];
}
