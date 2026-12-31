using System.Collections.Generic;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Remembers in the settings of a program whether a panel of an extension was shown.
/// </summary>
public static class PanelMemory
{
    /// <summary>
    /// Reads whether a panel was shown.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="panel">The panel.</param>
    /// <returns>Whether it was shown, or <see langword="null"/> when the program never had it.</returns>
    public static bool? Read(IExtensionWindowSettings settings, ExtensionPanelEntry panel)
        => settings.Windows.GetValueOrDefault(GetKey(panel)) is { } text ? text == "1" : null;

    /// <summary>
    /// Stores whether a panel is shown.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="panel">The panel.</param>
    /// <param name="isShown">Whether it is shown.</param>
    public static void Write(IExtensionWindowSettings settings, ExtensionPanelEntry panel, bool isShown)
    {
        if (Read(settings, panel) != isShown)
            settings.SetWindow(GetKey(panel), isShown ? "1" : "0");
    }

    // No name has a slash, so this is no key of another panel.
    private static string GetKey(ExtensionPanelEntry panel)
        => panel.Id + "/shown";
}
