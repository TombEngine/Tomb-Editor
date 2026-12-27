#nullable enable

using System.IO;
using TombLib.Utils;

namespace TombEditor.Settings;

/// <summary>
/// Finds the files of the user data of Tomb Editor in the folder of the tool that <see cref="SuiteUserData"/> names: <c>%AppData%\TombEditor\TombEditor\</c>,
/// where the environment variable <see cref="SuiteUserData.EnvironmentVariable"/> replaces <c>%AppData%\TombEditor</c>. The configuration file of the editor
/// lives in the same folder.
/// </summary>
internal static class TombEditorUserData
{
    /// <summary>The name of the file of the keyboard shortcuts that the user changed.</summary>
    public const string KeyBindingsFileName = "TombEditorKeyBindings.json";

    /// <summary>The name of the file that keeps the commands that the command palette ran last.</summary>
    public const string PaletteRecentsFileName = "TombEditorCommandPaletteRecents.json";

    /// <summary>Gets the folder of the user data of Tomb Editor.</summary>
    public static string ToolFolder
        => SuiteUserData.GetToolFolder(SuiteUserData.TombEditor);

    /// <summary>Gets the folder that has one folder for each extension.</summary>
    public static string ExtensionsFolder
        => Path.Combine(ToolFolder, "Extensions");

    /// <summary>Gets the folder that has one folder for the files of each extension, which stay when the extension is replaced.</summary>
    public static string ExtensionDataFolder
        => Path.Combine(ToolFolder, "ExtensionData");

    /// <summary>Gets the full path of the file of the keyboard shortcuts of the user.</summary>
    public static string KeyBindingsFile
        => Path.Combine(ToolFolder, KeyBindingsFileName);

    /// <summary>Gets the full path of the file that keeps the commands that the command palette ran last.</summary>
    public static string PaletteRecentsFile
        => Path.Combine(ToolFolder, PaletteRecentsFileName);
}
