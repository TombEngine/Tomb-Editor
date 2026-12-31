#nullable enable

using System.IO;
using TombLib.Utils;

namespace WadTool.Settings;

/// <summary>
/// Finds the files of the user data of WadTool, in the folder of the tool that <see cref="SuiteUserData"/> names: <c>%AppData%\TombEditor\WadTool\</c>,
/// where the environment variable <see cref="SuiteUserData.EnvironmentVariable"/> replaces <c>%AppData%\TombEditor</c>. The folder is the one that holds the
/// XML configuration of the earlier versions.
/// </summary>
internal static class WadToolUserData
{
    /// <summary>The name of the file of the settings.</summary>
    public const string SettingsFileName = "WadToolSettings.json";

    /// <summary>The name of the file of the keyboard shortcuts that the user changed.</summary>
    public const string KeyBindingsFileName = "WadToolKeyBindings.json";

    /// <summary>Gets the folder of the user data of WadTool.</summary>
    public static string ToolFolder
        => SuiteUserData.GetToolFolder(SuiteUserData.WadTool);

    /// <summary>Gets the full path of the file of the settings.</summary>
    public static string SettingsFile
        => Path.Combine(ToolFolder, SettingsFileName);

    /// <summary>Gets the full path of the file of the keyboard shortcuts of the user.</summary>
    public static string KeyBindingsFile
        => Path.Combine(ToolFolder, KeyBindingsFileName);
}
