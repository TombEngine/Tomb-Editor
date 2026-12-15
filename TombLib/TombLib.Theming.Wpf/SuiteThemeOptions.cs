namespace TombLib.Theming.Wpf;

/// <summary>
/// The suite theme of an application (F43, owner decision 58): Tomb Editor, Wad Tool, Sound Tool and TombIDE can share one theme, kept in one file that
/// all of them read. Each application says in the same file whether it uses the shared theme ("Use this theme in all apps" beside its picker).
/// </summary>
/// <param name="FilePath">The shared file. The tools of the suite share one file in the user data of the suite (<c>%AppData%\TombEditor\Shared\SuiteTheme.json</c>).</param>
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
}
