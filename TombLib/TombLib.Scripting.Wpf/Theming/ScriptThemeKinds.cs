using Nickelony.CodeKit.ColorThemes;
using System.Diagnostics.CodeAnalysis;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// Maps the <c>uiTheme</c> of a Visual Studio Code extension to the kind of a colour theme.
/// </summary>
internal static class ScriptThemeKinds
{
	/// <summary>
	/// Maps a <c>uiTheme</c> value.
	/// </summary>
	/// <param name="uiTheme">One of <c>vs</c>, <c>vs-dark</c>, <c>hc-black</c> and <c>hc-light</c>.</param>
	/// <param name="kind">The kind.</param>
	/// <returns><see langword="true"/> when the value is one of the four.</returns>
	public static bool TryParse(string? uiTheme, [NotNullWhen(true)] out ColorThemeKind? kind)
	{
		kind = uiTheme switch
		{
			"vs" => ColorThemeKind.Light,
			"vs-dark" => ColorThemeKind.Dark,
			"hc-black" => ColorThemeKind.HighContrast,
			"hc-light" => ColorThemeKind.HighContrastLight,
			_ => null
		};

		return kind is not null;
	}

	/// <summary>
	/// Tells whether a kind has a dark background.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns><see langword="true"/> for the dark and the high-contrast kinds.</returns>
	public static bool IsDark(ColorThemeKind kind)
		=> kind is ColorThemeKind.Dark or ColorThemeKind.HighContrast;
}
