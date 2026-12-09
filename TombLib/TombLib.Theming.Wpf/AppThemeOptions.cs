using System;
using System.IO;

namespace TombLib.Theming.Wpf;

/// <summary>
/// What an application tells the theme service: where the choice is stored and which folders hold theme files.
/// </summary>
/// <param name="Store">Where the identity of the picked theme is kept.</param>
/// <param name="UserFolder">The folder where the user drops theme files and extensions; it need not exist yet.</param>
public sealed record AppThemeOptions(IThemeSelectionStore Store, string UserFolder)
{
    /// <summary>
    /// Gets the themes folder of the program, <c>Configs\Themes</c> beside the executable, which the tools of one folder share.
    /// </summary>
    public static string ProgramUserFolder { get; } = Path.Combine(AppContext.BaseDirectory, "Configs", "Themes");

    /// <summary>
    /// Gets the folder where the application ships its bundled themes, <c>Resources\Themes</c> beside the executable.
    /// </summary>
    public static string DefaultBundledFolder { get; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Themes");

    /// <summary>
    /// Gets the folder that holds the manifest <c>themes.json</c> of the bundled themes and their files.
    /// </summary>
    public string BundledFolder { get; init; } = DefaultBundledFolder;

    /// <summary>
    /// Gets the folder where the files of a <c>.vsix</c> are unpacked, or <see langword="null"/> for <c>Cache\ThemeExtensions</c> beside
    /// <see cref="UserFolder"/>.
    /// </summary>
    public string? ExtractionFolder { get; init; }

    /// <summary>
    /// Gets how long the user's folder must be quiet before it is read again.
    /// </summary>
    public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// Gets a value that tells whether the frame around the WPF content follows the theme. It is <see langword="false"/> in the
    /// WinForms shell of TombIDE, whose frame stays dark; the picker shows a note then.
    /// </summary>
    public bool ShellFollowsTheme { get; init; } = true;

    /// <summary>
    /// Gets the suite theme that the application can share with the other tools, or <see langword="null"/> for an application that keeps its theme to
    /// itself (the default, and what the tests use).
    /// </summary>
    public SuiteThemeOptions? Suite { get; init; }

    /// <summary>
    /// Gets where the application keeps the <see cref="TextRenderingChoice"/> ("Text rendering": aliased or smooth text on a theme that draws aliased text), or <see langword="null"/>
    /// for an application that offers no such choice (the default): its themes then draw the text as they say.
    /// </summary>
    public ITextRenderingStore? TextRendering { get; init; }
}
