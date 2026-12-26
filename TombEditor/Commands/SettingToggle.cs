#nullable enable

using TombLib.Workbench.Settings;

namespace TombEditor.Commands;

/// <summary>
/// The body that the interactive commands which turn an option on and off share: flip a setting, then tell the views that the configuration changed, so the views that read the option redraw.
/// </summary>
internal static class SettingToggle
{
    /// <summary>Turns a setting on or off and tells the views that the configuration changed.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="setting">The setting.</param>
    public static void Toggle(Editor editor, SettingDescriptor<bool> setting)
    {
        _ = editor.Settings.SetAsync(setting, !editor.Settings.Get(setting));
        editor.ConfigurationChange();
    }
}
