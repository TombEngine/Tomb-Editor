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

    /// <summary>Gets the ids of the extensions whose item in the status bar the user has hidden.</summary>
    public static SettingDescriptor<IReadOnlyList<string>> HiddenStatusItems { get; } = State<IReadOnlyList<string>>(
        "state.extensions.hiddenStatusItems", UiStateSettings.PageId + "/Extensions", [],
        "Hidden items of extensions", "The extensions whose item in the status bar the user has hidden, by their id.",
        NoNullEntry);

    /// <summary>
    /// Gets the values of the options of the extensions that differ from their defaults, by the id of the extension and the name of the option (<c>Someone.LevelFolder/selectFile</c>).
    /// The ones of an extension that does not run are kept.
    /// </summary>
    public static SettingDescriptor<IReadOnlyDictionary<string, string>> Options { get; } = State<IReadOnlyDictionary<string, string>>(
        "state.extensions.options", UiStateSettings.PageId + "/Extensions", new Dictionary<string, string>(),
        "Options of extensions", "What the user chose in the options of the extensions.",
        static value => NoNullEntry([.. value.Values]));

    /// <summary>Gets where the windows of the extensions were, and which of their panels the editor has had, as texts by the key of each. The places of the panels are in the layouts.</summary>
    public static SettingDescriptor<IReadOnlyDictionary<string, string>> Windows { get; } = State<IReadOnlyDictionary<string, string>>(
        "state.extensions.windows", UiStateSettings.PageId + "/Extensions", new Dictionary<string, string>(),
        "Windows of extensions", "Where the windows of the extensions were.",
        static value => NoNullEntry([.. value.Values]));

    /// <summary>Gets every setting of the extensions.</summary>
    public static IReadOnlyList<SettingDescriptor> All { get; } = [TurnedOn, HiddenStatusItems, Options, Windows];
}
