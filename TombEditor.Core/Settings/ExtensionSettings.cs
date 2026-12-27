using System.Collections.Generic;
using TombLib.Workbench.Settings;
using static TombEditor.Settings.SettingFactory;

namespace TombEditor.Settings;

/// <summary>
/// The settings of the extensions.
/// </summary>
public static class ExtensionSettings
{
    /// <summary>Gets the ids of the extensions that the user turned on. The page of the extensions writes it, so it is no option of its own.</summary>
    public static SettingDescriptor<IReadOnlyList<string>> TurnedOn { get; } = State<IReadOnlyList<string>>(
        "state.extensions.turnedOn", UiStateSettings.PageId + "/Extensions", [],
        "Extensions that are on", "The extensions that the user turned on, by their id.",
        NoNullEntry);

    /// <summary>Gets every setting of the extensions.</summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } = [TurnedOn];
}
