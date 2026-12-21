namespace TombEditor.Settings;

/// <summary>
/// A layout of the main window: the docked panels and what floats over the 3D view.
/// </summary>
/// <param name="Name">The name that the user gave the layout; empty for the layout that is in use.</param>
/// <param name="DockState">The docked panels as the docking library writes them (XML); empty for the built-in arrangement.</param>
/// <param name="ToolboxPosition">Where the toolbox floats over the 3D view, in pixels.</param>
/// <param name="ObjectBrushToolboxPosition">Where the toolbox of the object brush floats over the 3D view, in pixels.</param>
/// <param name="ShowToolbox">Whether the toolbox is shown.</param>
/// <param name="ShowStats">Whether the statistics bar is shown.</param>
/// <param name="ShowFlybyTimeline">Whether the flyby timeline is shown.</param>
public sealed record LayoutState(
    string Name,
    string DockState,
    PixelPoint ToolboxPosition,
    PixelPoint ObjectBrushToolboxPosition,
    bool ShowToolbox,
    bool ShowStats,
    bool ShowFlybyTimeline)
{
    /// <summary>
    /// Gets the layout that the editor starts with: the built-in arrangement, every bar shown.
    /// </summary>
    public static LayoutState Default { get; } = new(string.Empty, string.Empty, new PixelPoint(15, 15), new PixelPoint(50, 15), true, true, true);
}
