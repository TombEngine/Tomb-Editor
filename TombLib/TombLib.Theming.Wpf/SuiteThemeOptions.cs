using System;
using System.IO;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The suite theme of an application (F43, owner decision 58): Tomb Editor, Wad Tool, Sound Tool and TombIDE can share one theme, kept in one file that
/// all of them read. Each application says in the same file whether it uses the shared theme ("Use this theme in all apps" beside its picker).
/// </summary>
/// <param name="FilePath">The shared file. The applications of one program folder share <see cref="ProgramFilePath"/>.</param>
/// <param name="AppName">The name of the application in the file, such as <see cref="TombEditor"/>; compared without regard to case.</param>
public sealed record SuiteThemeOptions(string FilePath, string AppName)
{
    /// <summary>
    /// The name of the shared file.
    /// </summary>
    public const string FileName = "SuiteTheme.json";

    /// <summary>
    /// The name of Tomb Editor in the shared file.
    /// </summary>
    public const string TombEditor = "TombEditor";

    /// <summary>
    /// The name of Wad Tool in the shared file.
    /// </summary>
    public const string WadTool = "WadTool";

    /// <summary>
    /// The name of Sound Tool in the shared file.
    /// </summary>
    public const string SoundTool = "SoundTool";

    /// <summary>
    /// The name of TombIDE in the shared file, for both of its shells.
    /// </summary>
    public const string TombIDE = "TombIDE";

    /// <summary>
    /// Gets the shared file of the program folder, <c>Configs\SuiteTheme.json</c> beside the executable, next to the settings of the tools and the themes
    /// folder that they share.
    /// </summary>
    public static string ProgramFilePath { get; } = Path.Combine(AppContext.BaseDirectory, "Configs", FileName);

    /// <summary>
    /// Makes the options of an application of the program folder.
    /// </summary>
    /// <param name="appName">The name of the application in the shared file.</param>
    /// <returns>The options, with <see cref="ProgramFilePath"/>.</returns>
    public static SuiteThemeOptions ForProgram(string appName)
        => new(ProgramFilePath, appName);
}
