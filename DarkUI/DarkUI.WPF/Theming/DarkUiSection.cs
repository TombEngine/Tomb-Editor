using System.Collections.Generic;
using System.Windows.Media;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>The DarkUI part of a VS Code colour theme file: its theme type and the token overrides of the top-level <c>darkui</c> object.</summary>
/// <param name="Kind">The theme type of the file, or <see langword="null"/> when the file has no valid <c>type</c>.</param>
/// <param name="Overrides">The overridden token colours by token name. Only valid names and colours are in it.</param>
/// <param name="Issues">The problems that were found while reading.</param>
/// <param name="TextRendering">The <c>textRendering</c> member of the <c>darkui</c> object; <see cref="ThemeTextRendering.Auto"/> when it is absent or invalid.</param>
/// <param name="Base">
/// The built-in theme that the <c>base</c> member of the <c>darkui</c> object names, whose colours fill the keys and tokens that the file leaves out instead of
/// VS Code's defaults; <see langword="null"/> when the member is absent or names no built-in theme.
/// </param>
public sealed record DarkUiSection(
    VsCodeThemeKind? Kind,
    IReadOnlyDictionary<string, Color> Overrides,
    IReadOnlyList<ThemeIssue> Issues,
    ThemeTextRendering TextRendering = ThemeTextRendering.Auto,
    BuiltInTheme? Base = null);
