#nullable enable

using System;
using System.IO;

namespace SoundTool.Settings;

/// <summary>
/// Finds the folder of the user data of SoundTool: <c>%AppData%\TombEditor\SoundTool\</c>, where the environment variable
/// <c>TOMBEDITOR_USERDATA_DIR</c>, when it is set, replaces <c>%AppData%\TombEditor</c>.
/// </summary>
/// <remarks>
/// This is the rule of the shared <c>TombLib.Utils.SuiteUserData</c>. It is replaced by <c>SuiteUserData.GetToolFolder(SuiteUserData.SoundTool)</c>
/// when that class lands, and nothing else changes: every caller reads this class.
/// </remarks>
internal static class SoundToolUserData
{
    /// <summary>The name of the environment variable that replaces <c>%AppData%\TombEditor</c>.</summary>
    public const string RootVariable = "TOMBEDITOR_USERDATA_DIR";

    /// <summary>The name of the folder of SoundTool inside the root of the user data.</summary>
    public const string ToolFolderName = "SoundTool";

    /// <summary>The name of the file of the settings.</summary>
    public const string SettingsFileName = "SoundToolSettings.json";

    /// <summary>The name of the file of the keyboard shortcuts that the user changed.</summary>
    public const string KeyBindingsFileName = "SoundToolKeyBindings.json";

    /// <summary>Gets the folder of the user data of SoundTool.</summary>
    public static string ToolFolder
        => GetToolFolder(Environment.GetEnvironmentVariable(RootVariable), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    /// <summary>Gets the full path of the file of the settings.</summary>
    public static string SettingsFile
        => Path.Combine(ToolFolder, SettingsFileName);

    /// <summary>Gets the full path of the file of the keyboard shortcuts of the user.</summary>
    public static string KeyBindingsFile
        => Path.Combine(ToolFolder, KeyBindingsFileName);

    /// <summary>Applies the rule to the two inputs it reads.</summary>
    /// <param name="rootVariable">The value of <see cref="RootVariable"/>, or <see langword="null"/> when it is not set.</param>
    /// <param name="appData">The folder of the application data of the user.</param>
    /// <returns>The folder of the user data of SoundTool.</returns>
    public static string GetToolFolder(string? rootVariable, string appData)
    {
        // A relative value is relative to the current folder of the process, which can change; the folder of the user data is fixed once.
        string root = string.IsNullOrWhiteSpace(rootVariable) ? Path.Combine(appData, "TombEditor") : Path.GetFullPath(rootVariable);

        return Path.Combine(root, ToolFolderName);
    }
}
