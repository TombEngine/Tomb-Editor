using DarkUI.WPF.Theming;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System.Collections.Generic;
using System.Windows.Media;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The one place that reads what the CodeKit package version of the build offers about the colours of a theme. The repository builds
/// against Toolkit preview 82.1, whose <see cref="ColorTheme"/> has <c>Colors</c> and no workbench colours; the 10.9 preview renames
/// <c>Colors</c> to <c>EditorColors</c> and adds <c>WorkbenchColors</c> (the raw <c>colors</c> after the includes). Every other file
/// of this project reads the editor colours through <see cref="ThemeContribution.EditorColors"/> or
/// <c>AppThemeService.GetEditorColors</c>, so the move to 10.9 touches this file only (R9 plan, section 3).
/// </summary>
internal static class CodeKitThemeSeam
{
    /// <summary>
    /// Gets the colours that CodeKit made for the editor, by CodeKit key (the keys that a code editor draws with).
    /// </summary>
    /// <param name="theme">The theme that CodeKit read.</param>
    /// <returns>The colours, which CodeKit completes from the kind of the theme.</returns>
    public static IReadOnlyDictionary<string, ArgbColor> EditorColors(ColorTheme theme)
        // 10.9 (CV-N4): theme.EditorColors.
        => theme.Colors;

    /// <summary>
    /// Gets the <c>colors</c> of a theme as VS Code writes them, which the chrome resolves its tokens from.
    /// </summary>
    /// <param name="theme">The theme that CodeKit read.</param>
    /// <param name="topFileText">The text of the top file of the theme.</param>
    /// <returns>
    /// The plain colours of the top file only: a theme whose <c>colors</c> sit in an included file gives the chrome the defaults of its
    /// kind until the 10.9 preview (slice X1).
    /// </returns>
    public static IReadOnlyDictionary<string, Color> WorkbenchColors(ColorTheme theme, string topFileText)
        // 10.9 (I554), the exact replacement:
        //   => theme.WorkbenchColors.ToDictionary(
        //       static pair => pair.Key,
        //       static pair => Color.FromArgb(pair.Value.A, pair.Value.R, pair.Value.G, pair.Value.B),
        //       StringComparer.Ordinal);
        // (add "using System;" and "using System.Linq;"; the includes are then resolved by CodeKit and topFileText is not needed.)
        => DarkUiSectionReader.ReadWorkbenchColors(topFileText);
}
