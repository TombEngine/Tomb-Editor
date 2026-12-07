using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The one place that reads what CodeKit offers about the colours of a theme: <see cref="ColorTheme.EditorColors"/> (the colours that
/// CodeKit made for the editor) and <see cref="ColorTheme.WorkbenchColors"/> (the raw <c>colors</c> of the file after its includes).
/// Every other file of this project reads the editor colours through <see cref="ThemeContribution.EditorColors"/> or
/// <c>AppThemeService.GetEditorColors</c>, so a change of the CodeKit shape touches this file only (R9 plan, section 3).
/// </summary>
internal static class CodeKitThemeSeam
{
    /// <summary>
    /// Gets the colours that CodeKit made for the editor, by CodeKit key (the keys that a code editor draws with).
    /// </summary>
    /// <param name="theme">The theme that CodeKit read.</param>
    /// <returns>The colours, which CodeKit completes from the kind of the theme.</returns>
    public static IReadOnlyDictionary<string, ArgbColor> EditorColors(ColorTheme theme)
        => theme.EditorColors;

    /// <summary>
    /// Gets the <c>colors</c> of a theme as VS Code writes them, which the chrome resolves its tokens from.
    /// </summary>
    /// <param name="theme">The theme that CodeKit read.</param>
    /// <returns>The plain colours of the file merged with the files that it includes; the including file wins a key.</returns>
    public static IReadOnlyDictionary<string, Color> WorkbenchColors(ColorTheme theme)
        => theme.WorkbenchColors.ToDictionary(
            static pair => pair.Key,
            static pair => Color.FromArgb(pair.Value.A, pair.Value.R, pair.Value.G, pair.Value.B),
            StringComparer.Ordinal);
}
