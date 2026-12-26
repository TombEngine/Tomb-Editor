using System.Collections.Generic;
using System.IO;
using TombLib.Utils;

namespace TombEditor.Settings;

/// <summary>
/// The files of the settings of Tomb Editor in the folder of the tool in the user data: the settings that the user chooses, the UI state that the editor keeps by
/// itself, the old XML configuration that the first start imports, and the record that the import was done.
/// </summary>
/// <param name="SettingsFile">The user settings and the theme colours (<see cref="SettingsFileName"/>), which a person can read and edit.</param>
/// <param name="StateFile">The UI state (<see cref="StateFileName"/>): every id that starts with <see cref="UiStateSettings.IdPrefix"/>.</param>
/// <param name="LegacyConfigurationFile">The configuration of earlier versions (<see cref="LegacyConfigurationFileName"/>), which is read once and never written.</param>
/// <param name="ImportMarkerFile">The record that the import of the old configuration was done (<see cref="ImportMarkerFileName"/>).</param>
public sealed record TombEditorSettingsFiles(string SettingsFile, string StateFile, string LegacyConfigurationFile, string ImportMarkerFile)
{
    /// <summary>The name of the file of the user settings.</summary>
    public const string SettingsFileName = "TombEditorSettings.json";

    /// <summary>The name of the file of the UI state.</summary>
    public const string StateFileName = "TombEditorState.json";

    /// <summary>The name of the configuration file of earlier versions, which the program keeps as it is.</summary>
    public const string LegacyConfigurationFileName = "TombEditorConfiguration.xml";

    /// <summary>The name of the file that records that the old configuration was imported.</summary>
    public const string ImportMarkerFileName = "LegacyImport.txt";

    /// <summary>
    /// Gets the files that the settings are read from, which a change on disk makes the program read again.
    /// </summary>
    public IReadOnlyList<string> SettingsFiles => [SettingsFile, StateFile];

    /// <summary>
    /// Gets the files with their standard names in a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The files.</returns>
    public static TombEditorSettingsFiles InFolder(string folder)
        => new(Path.Combine(folder, SettingsFileName), Path.Combine(folder, StateFileName), Path.Combine(folder, LegacyConfigurationFileName), Path.Combine(folder, ImportMarkerFileName));

    /// <summary>
    /// Gets the files of the user: the folder of Tomb Editor in the user data of the suite.
    /// </summary>
    /// <returns>The files.</returns>
    public static TombEditorSettingsFiles ForUser()
        => InFolder(SuiteUserData.GetToolFolder(SuiteUserData.TombEditor));
}
