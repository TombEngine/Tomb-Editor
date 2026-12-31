using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the gizmo that moves, turns and scales the objects in the 3D view.
/// </summary>
public static class GizmoSettings
{
    private const string PageGroup = "Gizmo";

    public static SettingDescriptor<float> Size { get; } = Real(
        "gizmo.size", PageGroup, 1536.0f, 0, 10000, 1,
        "Gizmo size", "The size of the gizmo, in tenths of a pixel, or in world units while it has a fixed size in the level.");

    public static SettingDescriptor<float> TranslationConeSize { get; } = Real(
        "gizmo.translationConeSize", PageGroup, 220.0f, 0, 1000, 1,
        "Translation cone size", "The size of the arrow heads of the gizmo, counted as its size is.");

    public static SettingDescriptor<float> CenterCubeSize { get; } = Real(
        "gizmo.centerCubeSize", PageGroup, 128.0f, 0, 1000, 1,
        "Centering cube size", "The size of the cube at the center of the gizmo, counted as its size is.");

    public static SettingDescriptor<float> ScaleCubeSize { get; } = Real(
        "gizmo.scaleCubeSize", PageGroup, 128.0f, 0, 1000, 1,
        "Scaling cube size", "The size of the scaling cubes of the gizmo and of the squares on the sides of box volumes, counted as its size is.");

    public static SettingDescriptor<float> LineThickness { get; } = Real(
        "gizmo.lineThickness", PageGroup, 45.0f, 0, 1000, 1,
        "Line thickness", "The thickness of the lines of the gizmo, counted as its size is.");

    public static SettingDescriptor<bool> ArrowsFollowObject { get; } = Flag(
        "gizmo.arrowsFollowObject", PageGroup, false,
        "Gizmo arrows along the object", "Points the arrows of the gizmo along the axes of the object as it is turned, instead of along the grid.");

    public static SettingDescriptor<bool> HasFixedSize { get; } = Flag(
        "gizmo.hasFixedSize", PageGroup, false,
        "Classic gizmo with a fixed size in the level", "Draws the gizmo as it was before: smaller from further away, with thicker lines, and with all handles while one is dragged.");

    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        Size, TranslationConeSize, CenterCubeSize, ScaleCubeSize, LineThickness, ArrowsFollowObject, HasFixedSize
    ];
}
