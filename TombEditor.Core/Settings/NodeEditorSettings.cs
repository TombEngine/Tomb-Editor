using System.Collections.Generic;
using TombLib.LevelData.VisualScripting;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the node editor of the event sets.
/// </summary>
public static class NodeEditorSettings
{
    private const string PageGroup = "NodeEditor";

    public static SettingDescriptor<int> Size { get; } = Whole(
        "nodeEditor.size", PageGroup, 256, 1, 1024,
        "Node editor size", "The size of the area of the node editor, in grid steps (1 to 1,024).");

    public static SettingDescriptor<int> DefaultNodeWidth { get; } = Whole(
        "nodeEditor.defaultNodeWidth", PageGroup, TriggerNode.DefaultSize, 128, 1024,
        "Default node width", "The width of a new node, in pixels (128 to 1,024).");

    public static SettingDescriptor<int> GridStep { get; } = Whole(
        "nodeEditor.gridStep", PageGroup, 8, 1, 64,
        "Grid step", "The step of the grid that the nodes snap to, in pixels (1 to 64).");

    public static SettingDescriptor<int> DefaultEventMode { get; } = Whole(
        "nodeEditor.defaultEventMode", PageGroup, 1, 0, 1,
        "Default event mode", "How a new event set is edited: 0 with the functions of the level script, 1 with the node editor.");

    public static SettingDescriptor<int> DefaultEventToEdit { get; } = Whole(
        "nodeEditor.defaultEventToEdit", PageGroup, 0, 0, 1000,
        "Default volume event", "The event of a volume that the event set editor shows first, by its place in the list of volume events.");

    public static SettingDescriptor<int> DefaultGlobalEventToEdit { get; } = Whole(
        "nodeEditor.defaultGlobalEventToEdit", PageGroup, 0, 0, 1000,
        "Default global event", "The global event that the event set editor shows first, by its place in the list of global events.");

    public static SettingDescriptor<bool> LinksAsRopes { get; } = Flag(
        "nodeEditor.linksAsRopes", PageGroup, true,
        "Draw links as ropes", "Draws the links between the nodes as curves.");

    public static SettingDescriptor<bool> ShowGrips { get; } = Flag(
        "nodeEditor.showGrips", PageGroup, true,
        "Show grips", "Draws the grips that a node is dragged by.");


    /// <summary>
    /// Gets every setting of the page, in its order.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } =
    [
        Size, DefaultNodeWidth, GridStep, DefaultEventMode, DefaultEventToEdit, DefaultGlobalEventToEdit, LinksAsRopes, ShowGrips
    ];
}
