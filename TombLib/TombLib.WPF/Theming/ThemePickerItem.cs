namespace TombLib.WPF.Theming;

/// <summary>
/// One line of the theme picker.
/// </summary>
/// <param name="Id">The id of the theme, which is what the settings store.</param>
/// <param name="Label">The text of the line: the localized name of a built-in theme, the name of a file theme, or the "missing" text of a stored id that no theme has.</param>
/// <param name="Group">The heading of the group that the line belongs to: DarkUI, the origin of a bundled theme, or the themes of the user.</param>
/// <param name="IsMissing"><see langword="true"/> for the line of a stored id that the catalog does not have; selecting it shows the built-in Dark theme.</param>
public sealed record ThemePickerItem(string Id, string Label, string Group, bool IsMissing);
