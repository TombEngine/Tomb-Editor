namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Which family of pictures a key of a view model names.
/// </summary>
public enum ShellImageKind
{
	/// <summary>An icon of <c>TombLib.Icons</c> (<c>General/folder</c>), a vector image that follows the theme; or <c>ide.logo</c>, the logo of TombIDE.</summary>
	Icon,

	/// <summary>The level badge of an engine (<c>TEN_LVL</c>), a small picture that follows the name of a project.</summary>
	Badge,

	/// <summary>The picture of a mode of the sidebar, an icon of <c>TombLib.Icons</c> (<c>Misc/ide-levels</c>) that follows the theme.</summary>
	Mode
}
