using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the 2D map.
/// </summary>
public static class Map2DSettings
{
    private const string PageGroup = "Map2D";

    public static SettingDescriptor<float> NavigationMinZoom { get; } = Real(
        "map2D.minZoom", PageGroup, 0.04f, 0.01, 1000000, 0.05,
        "Minimum zoom", "The smallest zoom of the 2D map.", validMinimum: float.Epsilon);

    public static SettingDescriptor<float> NavigationMaxZoom { get; } = Real(
        "map2D.maxZoom", PageGroup, 500.0f, 0, 5000, 1,
        "Maximum zoom", "The largest zoom of the 2D map.");

    public static SettingDescriptor<float> NavigationSpeedMouseWheelZoom { get; } = Real(
        "map2D.mouseWheelZoomSpeed", PageGroup, 0.001f, 0.001, 1, 0.001,
        "Mouse wheel zoom speed", "How far one notch of the mouse wheel zooms the 2D map.", validMinimum: 0.0f);

    public static SettingDescriptor<float> NavigationSpeedMouseZoom { get; } = Real(
        "map2D.mouseZoomSpeed", PageGroup, 7.5f, 0, 1000000, 0.5,
        "Mouse drag zoom speed", "How fast a drag zooms the 2D map.");

    public static SettingDescriptor<float> NavigationSpeedKeyZoom { get; } = Real(
        "map2D.keyZoomSpeed", PageGroup, 0.17f, 0.01, 10, 0.05,
        "Keyboard zoom speed", "How fast the keys zoom the 2D map.", validMinimum: 0.0f);

    public static SettingDescriptor<float> NavigationSpeedKeyMove { get; } = Real(
        "map2D.keyMoveSpeed", PageGroup, 107.0f, 0, 500, 1,
        "Keyboard move speed", "How fast the arrow keys move the 2D map.");


    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        NavigationMinZoom, NavigationMaxZoom, NavigationSpeedMouseWheelZoom, NavigationSpeedMouseZoom, NavigationSpeedKeyZoom, NavigationSpeedKeyMove
    ];
}
