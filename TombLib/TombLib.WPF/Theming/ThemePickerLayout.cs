namespace TombLib.WPF.Theming;

/// <summary>
/// How the <see cref="ThemePickerView"/> shows the themes.
/// </summary>
public enum ThemePickerLayout
{
    /// <summary>
    /// A combo box, for an options window whose settings are rows; the window itself is the live preview.
    /// </summary>
    Compact,

    /// <summary>
    /// A list that fills the height the host gives the picker, for a page that is about the theme alone.
    /// </summary>
    List
}
