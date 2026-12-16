using System;
using System.Collections.Generic;
using System.Linq;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// The built-in themes of DarkUI.WPF with their stable ids. Their files are embedded in the assembly (they are the files of the <c>Themes</c> folder of
/// the project), so a host lists and applies them without a file on disk.
/// </summary>
public static class BuiltInThemes
{
    /// <summary>The Dark theme, the default.</summary>
    public static BuiltInTheme Dark { get; } = new("darkui.dark", "Dark", VsCodeThemeKind.Dark, Theme.Dark, "darkui-dark-color-theme.json");

    /// <summary>The Light theme.</summary>
    public static BuiltInTheme Light { get; } = new("darkui.light", "Light", VsCodeThemeKind.Light, Theme.Light, "darkui-light-color-theme.json");

    /// <summary>The Black theme, a dark theme on true black.</summary>
    public static BuiltInTheme Black { get; } = new("darkui.black", "Black", VsCodeThemeKind.Dark, Theme.Black, "darkui-black-color-theme.json");

    /// <summary>The Classic theme, the look of Windows XP (the <see cref="Theme.WinRoomEdit"/> palette).</summary>
    public static BuiltInTheme Classic { get; } = new("darkui.classic", "Classic", VsCodeThemeKind.Light, Theme.WinRoomEdit, "darkui-classic-color-theme.json");

    /// <summary>The Dark theme as it was before the refinement of its borders and hover overlays. It has no palette: it is resolved from its file.</summary>
    public static BuiltInTheme DarkOriginal { get; } = new("darkui.dark-original", "Dark (Original)", VsCodeThemeKind.Dark, null, "darkui-dark-original-color-theme.json");

    /// <summary>Gets every built-in theme, in the order of the theme list: Dark, Light, Black, Classic, Dark (Original).</summary>
    public static IReadOnlyList<BuiltInTheme> All { get; } = [Dark, Light, Black, Classic, DarkOriginal];

    /// <summary>Finds a built-in theme by its id, ignoring case.</summary>
    /// <param name="id">The id of the theme.</param>
    /// <returns>The theme, or <see langword="null"/> when no built-in theme has the id.</returns>
    public static BuiltInTheme? Find(string? id)
        => id is null ? null : All.FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets the built-in theme that a built-in palette applies.</summary>
    /// <param name="palette">The palette.</param>
    /// <returns>The theme, or <see langword="null"/> when the value is not a defined <see cref="Theme"/>.</returns>
    public static BuiltInTheme? FromPalette(Theme palette)
        => All.FirstOrDefault(theme => theme.Palette == palette);

    /// <summary>
    /// Gets the built-in theme that a name of the <see cref="Theme"/> enum stands for (<c>Dark</c>, <c>Black</c>, <c>Light</c> and <c>WinRoomEdit</c>), which is how the
    /// settings of an older version of Tomb Editor stored the theme.
    /// </summary>
    /// <param name="name">The name of an enum member, ignoring case and surrounding white space. A number is not a name.</param>
    /// <returns>The theme, or <see langword="null"/> when the text is not a name of the enum.</returns>
    public static BuiltInTheme? FromLegacyName(string? name)
    {
        string? trimmed = name?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return null;

        if (!Enum.TryParse<Theme>(trimmed, true, out var palette) || !Enum.IsDefined(palette))
            return null;

        return string.Equals(Enum.GetName(palette), trimmed, StringComparison.OrdinalIgnoreCase) ? FromPalette(palette) : null;
    }
}
