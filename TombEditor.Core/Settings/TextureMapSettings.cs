using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the texture map.
/// </summary>
public static class TextureMapSettings
{
    private const string PageGroup = "TextureMap";

    public static SettingDescriptor<float> NavigationMinZoom { get; } = Real(
        "textureMap.minZoom", PageGroup, 0.02f, 0.01, 1000000, 0.05,
        "Minimum zoom", "The smallest zoom of the texture map.", validMinimum: float.Epsilon);

    public static SettingDescriptor<float> NavigationMaxZoom { get; } = Real(
        "textureMap.maxZoom", PageGroup, 2000.0f, 0, 5000, 1,
        "Maximum zoom", "The largest zoom of the texture map.");

    public static SettingDescriptor<float> NavigationSpeedMouseWheelZoom { get; } = Real(
        "textureMap.mouseWheelZoomSpeed", PageGroup, 0.0015f, 0, 1000000, 0.0005,
        "Mouse wheel zoom speed", "How far one notch of the mouse wheel zooms the texture map.");

    public static SettingDescriptor<float> NavigationSpeedMouseZoom { get; } = Real(
        "textureMap.mouseZoomSpeed", PageGroup, 7.5f, 0, 1000000, 0.5,
        "Mouse drag zoom speed", "How fast a drag zooms the texture map.");

    public static SettingDescriptor<float> NavigationSpeedKeyZoom { get; } = Real(
        "textureMap.keyZoomSpeed", PageGroup, 0.17f, 0, 1000000, 0.05,
        "Keyboard zoom speed", "How fast the keys zoom the texture map.");

    public static SettingDescriptor<float> NavigationSpeedKeyMove { get; } = Real(
        "textureMap.keyMoveSpeed", PageGroup, 107.0f, 0, 500, 1,
        "Keyboard move speed", "How fast the arrow keys move the texture map.");

    public static SettingDescriptor<bool> DrawSelectionDirectionIndicators { get; } = Flag(
        "textureMap.drawSelectionDirectionIndicators", PageGroup, true,
        "Draw selection direction indicators", "Marks the corners of the texture selection in the order that they map to the face.");

    public static SettingDescriptor<bool> MouseWheelMovesTheTextureInsteadOfZooming { get; } = Flag(
        "textureMap.mouseWheelMovesTexture", PageGroup, false,
        "Mouse wheel moves the texture instead of zooming", "Scrolls the texture map with the mouse wheel; Ctrl and the wheel zoom.");

    public static SettingDescriptor<bool> PickTextureWithoutAttributes { get; } = Flag(
        "textureMap.pickTextureWithoutAttributes", PageGroup, false,
        "Pick texture without attributes", "Picks only the area of a texture from a face, not its blending, double-sided and other attributes.");

    public static SettingDescriptor<bool> ResetAttributesOnNewSelection { get; } = Flag(
        "textureMap.resetAttributesOnNewSelection", PageGroup, false,
        "Reset attributes on new selection", "Clears the attributes of the texture when a new area of the texture map is selected.");

    public static SettingDescriptor<bool> WarnAboutIncorrectAttributes { get; } = Flag(
        "textureMap.warnAboutIncorrectAttributes", PageGroup, true,
        "Warn about incorrect attributes", "Warns when a texture gets attributes that its engine does not support.");


    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        NavigationMinZoom, NavigationMaxZoom, NavigationSpeedMouseWheelZoom, NavigationSpeedMouseZoom, NavigationSpeedKeyZoom, NavigationSpeedKeyMove,
        DrawSelectionDirectionIndicators, MouseWheelMovesTheTextureInsteadOfZooming, PickTextureWithoutAttributes, ResetAttributesOnNewSelection,
        WarnAboutIncorrectAttributes
    ];
}
