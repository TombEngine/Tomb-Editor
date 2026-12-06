using DarkUI.WPF.Theming;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.ColorThemes;
using System;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Turns one theme file into a <see cref="ThemeDefinition"/>: the kind that CodeKit decided, the workbench colours and the <c>darkui</c>
/// section of the top file, through <see cref="ThemeResolver"/>.
/// </summary>
internal static class ThemeLoad
{
    /// <summary>
    /// Resolves the chrome theme of a file that was read.
    /// </summary>
    /// <param name="name">The name of the theme, the label that the catalog shows.</param>
    /// <param name="loaded">The file as it was read.</param>
    /// <returns>
    /// The theme. Its kind is the kind of CodeKit (the <c>uiTheme</c> of the manifest, else the <c>type</c> of the file, else the luminance
    /// of its background), mapped by <see cref="ThemeKinds.ToVsCode(ColorThemeKind)"/>: a high-contrast file resolves with the
    /// high-contrast defaults of VS Code and is dark. The <c>type</c> member of the <c>darkui</c> section is not used. The problems of the
    /// section (an unknown token, a bad colour, a bad <c>textRendering</c>) are in <see cref="ThemeDefinition.Issues"/>.
    /// </returns>
    public static ThemeDefinition Resolve(string name, LoadedTheme loaded)
        => ThemeResolver.Resolve(name, ThemeKinds.ToVsCode(loaded.Theme.Kind), loaded.WorkbenchColors, loaded.Section);

    /// <summary>
    /// Reads the embedded file of a built-in theme with CodeKit, for a contributor that wants its code colours.
    /// </summary>
    /// <param name="theme">The built-in theme.</param>
    /// <param name="logger">Receives the warnings of CodeKit.</param>
    /// <returns>The file as it was read, or <see langword="null"/> when CodeKit cannot read it (a build fault, logged).</returns>
    public static LoadedTheme? ReadBuiltIn(BuiltInTheme theme, ILogger logger)
    {
        string text = theme.ReadText();

        // The built-in files have no include, so the base directory is never used; it is absolute for the reader's sake. Each file names its
        // own type, so CodeKit decides the kind.
        ColorThemeReadResult result = new ColorThemeReader(logger).Read(text, AppContext.BaseDirectory, null);

        if (result.Theme is not { } codeTheme)
        {
            logger.LogError("The built-in theme '{Theme}' cannot be read: {Issue}", theme.Id, result.Issue?.Message);

            return null;
        }

        return new LoadedTheme(codeTheme, text, DateTime.MinValue, text.Length);
    }
}
