using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the item preview of the item browser.
/// </summary>
public static class ItemPreviewSettings
{
    private const string PageGroup = "ItemPreview";

    public static SettingDescriptor<float> NavigationSpeedMouseWheelZoom { get; } = Real(
        "itemPreview.mouseWheelZoomSpeed", PageGroup, 6.0f, 0, 100, 1,
        "Mouse wheel zoom speed", "How far one notch of the mouse wheel zooms the item preview.");

    public static SettingDescriptor<float> NavigationSpeedMouseZoom { get; } = Real(
        "itemPreview.mouseZoomSpeed", PageGroup, 300.0f, 0, 2000, 1,
        "Mouse drag zoom speed", "How fast a drag zooms the item preview.");

    public static SettingDescriptor<float> NavigationSpeedMouseTranslate { get; } = Real(
        "itemPreview.mouseMoveSpeed", PageGroup, 200.0f, 0, 2000, 1,
        "Mouse move speed", "How fast a drag moves the item preview.");

    public static SettingDescriptor<float> NavigationSpeedMouseRotate { get; } = Real(
        "itemPreview.mouseRotateSpeed", PageGroup, 4.0f, 0, 100, 1,
        "Mouse rotation speed", "How fast a drag turns the item preview.");

    public static SettingDescriptor<float> FieldOfView { get; } = Real(
        "itemPreview.fieldOfView", PageGroup, 50.0f, 10, 179, 1,
        "Field of view", "The vertical field of view of the item preview, in degrees (10 to 179).", validMinimum: 0.001f, validMaximum: 179.999f);

    public static SettingDescriptor<bool> Antialias { get; } = Flag(
        "itemPreview.antialias", PageGroup, false,
        "Use antialiasing (requires restart)", "Smooths the edges of the item preview. Applies at the next start.");

    public static SettingDescriptor<bool> HideInternalObjects { get; } = Flag(
        "itemPreview.hideInternalObjects", PageGroup, false,
        "Hide internally used objects from item list", "Leaves the objects that the engine uses for itself out of the item list.");

    public static SettingDescriptor<bool> ShowMultipleWadsPrompt { get; } = Flag(
        "itemPreview.showMultipleWadsPrompt", PageGroup, true,
        "Show hint in case current object exists in several wads", "Tells when the chosen object is in more than one wad of the level.");

    public static SettingDescriptor<bool> Animate { get; } = Flag(
        "itemPreview.animate", PageGroup, false,
        "Animate item preview", "Plays the animation of the moveable in the item preview.");


    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        NavigationSpeedMouseWheelZoom, NavigationSpeedMouseZoom, NavigationSpeedMouseTranslate, NavigationSpeedMouseRotate, FieldOfView, Antialias, HideInternalObjects,
        ShowMultipleWadsPrompt, Animate
    ];
}
