using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// The tool that each mode of the editor used last, kept in the settings (<see cref="UiStateSettings.LastGeometryTool"/>,
/// <see cref="UiStateSettings.LastObjectPlacementTool"/> and <see cref="UiStateSettings.LastTexturingTool"/>), so a switch of the mode brings its tool back, also
/// after a restart.
/// </summary>
/// <param name="settings">The settings of the editor.</param>
public sealed class LastToolPerMode(ISettings settings)
{
    /// <summary>
    /// Gets the tool that a mode used last.
    /// </summary>
    /// <param name="mode">The mode; the modes that texture faces and the 2D map share one tool.</param>
    /// <returns>A new tool.</returns>
    public EditorTool For(EditorMode mode)
        => settings.Get(Setting(mode)).ToTool();

    /// <summary>
    /// Remembers the tool of a mode.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="tool">The tool.</param>
    public void Remember(EditorMode mode, EditorTool tool)
    {
        SettingDescriptor<ToolState> setting = Setting(mode);
        var state = ToolState.From(tool);

        if (state != settings.Get(setting))
            _ = settings.SetAsync(setting, state);
    }

    private static SettingDescriptor<ToolState> Setting(EditorMode mode) => mode switch
    {
        EditorMode.Geometry => UiStateSettings.LastGeometryTool,
        EditorMode.ObjectPlacement => UiStateSettings.LastObjectPlacementTool,
        _ => UiStateSettings.LastTexturingTool
    };
}
