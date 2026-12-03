using Nickelony.CodeKit.ColorThemes;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// An editor colour theme of the catalog: the identity and the label the theme list shows, and the theme read from its file.
/// </summary>
/// <param name="Id">The stable identity that the settings store; unique in the catalog.</param>
/// <param name="Label">The name the theme list shows.</param>
/// <param name="Origin">The group of the theme in the list (the bundled folder it came from, or <see cref="UserOrigin"/>).</param>
/// <param name="Kind">The kind of the theme (the <c>uiTheme</c> of its manifest entry decides, not the file).</param>
/// <param name="Theme">The theme: its token rules, semantic token styles and editor colours.</param>
/// <param name="Path">The file the theme was read from.</param>
/// <param name="IsBundled">Whether the theme ships with the application, as opposed to a file the user dropped in the themes folder.</param>
public sealed record ScriptTheme(string Id, string Label, string Origin, ColorThemeKind Kind, ColorTheme Theme, string Path, bool IsBundled)
{
	/// <summary>
	/// The origin that the themes of the user's folder share.
	/// </summary>
	public const string UserOrigin = "Custom";
}
