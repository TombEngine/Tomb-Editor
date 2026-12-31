using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Every setting of Tomb Editor, in three kinds: the user settings that a person chooses in the Options window, the theme colours, and the UI state that the
/// editor keeps by itself.
/// </summary>
public static class TombEditorSettingsCatalog
{
    /// <summary>
    /// Gets the settings that a person chooses, page by page.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> UserSettings { get; } =
    [
        .. GeneralSettings.All,
        .. InterfaceSettings.All,
        .. ViewportSettings.All,
        .. GizmoSettings.All,
        .. ItemPreviewSettings.All,
        .. Map2DSettings.All,
        .. TextureMapSettings.All,
        .. NodeEditorSettings.All
    ];

    /// <summary>
    /// Gets the color theme of the window and the colors of the view.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> ThemeColors => ThemeSettings.All;

    /// <summary>
    /// Gets what the editor keeps by itself.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> UiState { get; } = [.. UiStateSettings.All, .. ExtensionSettings.All];

    /// <summary>
    /// Gets every setting: the user settings, the theme colours, then the UI state.
    /// </summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } = [.. UserSettings, .. ThemeColors, .. UiState];
}
