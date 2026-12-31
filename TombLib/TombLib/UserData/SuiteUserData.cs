#nullable enable

using System;
using System.IO;
using System.Reflection;

namespace TombLib.Utils;

/// <summary>
/// The folders where the tools of the suite keep what the user changes: settings, logs, user themes and presets. They live in the roaming
/// application data of the user (<c>%AppData%\TombEditor</c>), never in the install folder, which an update replaces as a whole.
/// </summary>
/// <remarks>
/// Each tool has a folder of its own (<c>%AppData%\TombEditor\&lt;Tool&gt;</c>), and what the tools share (the suite theme, the user themes, the extensions, the
/// geometry presets, the settings of the agents) is in <c>%AppData%\TombEditor\Shared</c>. The environment variable <see cref="EnvironmentVariable"/> names another root, for tests
/// and for trial runs.
/// </remarks>
public static class SuiteUserData
{
    /// <summary>The environment variable that names the root folder in place of <c>%AppData%\TombEditor</c>; a path that is not fully qualified is ignored.</summary>
    public const string EnvironmentVariable = "TOMBEDITOR_USERDATA_DIR";

    /// <summary>The name of the root folder below the roaming application data.</summary>
    public const string RootFolderName = "TombEditor";

    /// <summary>The folder name of Tomb Editor.</summary>
    public const string TombEditor = "TombEditor";

    /// <summary>The folder name of WadTool.</summary>
    public const string WadTool = "WadTool";

    /// <summary>The folder name of SoundTool.</summary>
    public const string SoundTool = "SoundTool";

    /// <summary>The folder name of TombIDE.</summary>
    public const string TombIDE = "TombIDE";

    /// <summary>The name of the folder that the tools share.</summary>
    public const string SharedFolderName = "Shared";

    /// <summary>Gets the root folder of the user data of the suite; it is not created.</summary>
    public static string Root
        => ResolveRoot(Environment.GetEnvironmentVariable(EnvironmentVariable), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    /// <summary>Gets the folder that the tools share; it is not created.</summary>
    public static string SharedFolder => Path.Combine(Root, SharedFolderName);

    /// <summary>Gets the suite theme file that all tools read and write.</summary>
    public static string SuiteThemeFile => Path.Combine(SharedFolder, "SuiteTheme.json");

    /// <summary>
    /// Gets the settings file of the agents that every tool reads and writes: the master switch, the mode and the choices about Auto of each tool. It belongs to the account,
    /// never to an installation, so a copied suite cannot arrive with an agent turned on.
    /// </summary>
    public static string AgentSettingsFile => Path.Combine(SharedFolder, "AgentSettings.json");

    /// <summary>Gets the folder where the user drops theme files; the tools share it.</summary>
    public static string ThemesFolder => Path.Combine(SharedFolder, "Themes");

    /// <summary>Gets the folder of the user presets of the geometry import and export window, which Tomb Editor and WadTool share.</summary>
    public static string GeometryIOFolder => Path.Combine(SharedFolder, "GeometryIO");

    /// <summary>Gets the folder that has one folder for each extension. The tools share it, because one extension can serve several of them.</summary>
    public static string ExtensionsFolder => Path.Combine(SharedFolder, "Extensions");

    /// <summary>Gets the folder with the extensions that come with the tools, beside the programs. Nothing is written there.</summary>
    public static string SuppliedExtensionsFolder => Path.Combine(AppContext.BaseDirectory, "Extensions");

    /// <summary>Gets the folder that has one folder for the files of each extension, which stay when the extension is replaced.</summary>
    public static string ExtensionDataFolder => Path.Combine(SharedFolder, "ExtensionData");

    /// <summary>
    /// Gets the folder of one tool; it is not created.
    /// </summary>
    /// <param name="tool">The folder name of the tool, such as <see cref="TombEditor"/>.</param>
    /// <returns>The folder.</returns>
    public static string GetToolFolder(string tool)
        => Path.Combine(Root, tool);

    /// <summary>
    /// Gets the folder name of the tool that runs in this process, from the name of its entry assembly: <c>TombIDE</c> (in any
    /// letter case) is <see cref="TombIDE"/>, and any other assembly keeps its name.
    /// </summary>
    /// <returns>The folder name.</returns>
    public static string GetToolOfEntryAssembly()
        => GetToolOfAssembly(Assembly.GetEntryAssembly()?.GetName().Name);

    /// <summary>
    /// Chooses the root folder.
    /// </summary>
    /// <param name="overrideFolder">The folder that <see cref="EnvironmentVariable"/> names, or <see langword="null"/>.</param>
    /// <param name="applicationData">The roaming application data folder of the user.</param>
    /// <returns>The full path of the root folder.</returns>
    internal static string ResolveRoot(string? overrideFolder, string applicationData)
    {
        string named = overrideFolder?.Trim().Trim('"') ?? string.Empty;

        if (Path.IsPathFullyQualified(named))
            return Path.GetFullPath(named);

        // A user without a roaming profile folder (a service account) still gets a fixed folder, never one relative to the current directory.
        string baseFolder = Path.IsPathFullyQualified(applicationData) ? applicationData : Path.GetTempPath();

        return Path.Combine(baseFolder, RootFolderName);
    }

    internal static string GetToolOfAssembly(string? assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName))
            return "TombLib";

        if (assemblyName.Equals("TombIDE", StringComparison.OrdinalIgnoreCase))
            return TombIDE;

        return assemblyName;
    }
}
