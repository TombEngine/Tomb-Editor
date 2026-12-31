#nullable enable

using System.IO;
using TombLib.Utils;

namespace SoundTool.Settings;

/// <summary>
/// Finds the files of the user data of SoundTool, in the folder of the tool that <see cref="SuiteUserData"/> names: <c>%AppData%\TombEditor\SoundTool\</c>,
/// where the environment variable <see cref="SuiteUserData.EnvironmentVariable"/> replaces <c>%AppData%\TombEditor</c>.
/// </summary>
internal static class SoundToolUserData
{
    /// <summary>The name of the file of the settings.</summary>
    public const string SettingsFileName = "SoundToolSettings.json";

    /// <summary>The name of the file of the keyboard shortcuts that the user changed.</summary>
    public const string KeyBindingsFileName = "SoundToolKeyBindings.json";

    /// <summary>Gets the folder of the user data of SoundTool.</summary>
    public static string ToolFolder
        => SuiteUserData.GetToolFolder(SuiteUserData.SoundTool);

    /// <summary>Gets the full path of the file of the settings.</summary>
    public static string SettingsFile
        => Path.Combine(ToolFolder, SettingsFileName);

    /// <summary>Gets the full path of the file of the keyboard shortcuts of the user.</summary>
    public static string KeyBindingsFile
        => Path.Combine(ToolFolder, KeyBindingsFileName);
}
