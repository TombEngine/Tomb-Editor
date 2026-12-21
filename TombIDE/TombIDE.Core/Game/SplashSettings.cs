using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TombIDE.Core.Game;

/// <summary>
/// The window accent of the splash screen. The XML file names the values as the launcher spells them (<c>DISABLED</c>, <c>ENABLE_ACRYLICBLURBEHIND</c>); the page offers <see cref="None"/> and
/// <see cref="AcrylicBlur"/>, the two that the launcher was built and tested with, and keeps any other value that a file has.
/// </summary>
public enum SplashAccent
{
	/// <summary>No accent: the bars are drawn over black (<c>DISABLED</c>).</summary>
	None,

	/// <summary>A gradient accent (<c>ENABLE_GRADIENT</c>).</summary>
	Gradient,

	/// <summary>A transparent gradient accent (<c>ENABLE_TRANSPARENTGRADIENT</c>).</summary>
	TransparentGradient,

	/// <summary>Blur behind the window (<c>ENABLE_BLURBEHIND</c>).</summary>
	BlurBehind,

	/// <summary>Acrylic blur behind the window (<c>ENABLE_ACRYLICBLURBEHIND</c>).</summary>
	AcrylicBlur,

	/// <summary>An invalid state (<c>INVALID_STATE</c>).</summary>
	Invalid
}

/// <summary>
/// The direction in which the color of a bar changes.
/// </summary>
public enum SplashGradientFlow
{
	/// <summary>From the left to the right.</summary>
	LeftToRight,

	/// <summary>From the top to the bottom.</summary>
	TopToBottom,

	/// <summary>From the right to the left.</summary>
	RightToLeft,

	/// <summary>From the bottom to the top.</summary>
	BottomToTop
}

/// <summary>
/// A color of the splash screen: red, green and blue. The file writes it as <c>#RRGGBB</c> and reads that and the other forms of an HTML color (<c>#RGB</c>, a name such as <c>White</c>).
/// </summary>
/// <param name="Red">The red part.</param>
/// <param name="Green">The green part.</param>
/// <param name="Blue">The blue part.</param>
public readonly record struct SplashColor(byte Red, byte Green, byte Blue)
{
	/// <summary>White.</summary>
	public static readonly SplashColor White = new(255, 255, 255);

	/// <summary>
	/// Reads a color from its text in the file.
	/// </summary>
	/// <param name="text">The text, as the launcher's settings file has it.</param>
	/// <param name="color">The color.</param>
	/// <returns><see langword="true"/> when the text is a color.</returns>
	public static bool TryParse(string? text, out SplashColor color)
	{
		color = default;

		string trimmed = text?.Trim() ?? string.Empty;

		if (trimmed.Length == 0)
			return false;

		if (trimmed[0] == '#')
		{
			string digits = trimmed[1..];

			if (digits.Length == 3)
				digits = string.Concat(digits.Select(static digit => new string(digit, 2)));

			if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
				return false;

			color = new SplashColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);

			return true;
		}

		return SplashColorNames.TryGet(trimmed, out color);
	}

	/// <summary>The text of the color in the file: <c>#RRGGBB</c>.</summary>
	/// <returns>The text.</returns>
	public string ToHtml()
		=> "#" + Red.ToString("X2", CultureInfo.InvariantCulture) + Green.ToString("X2", CultureInfo.InvariantCulture) + Blue.ToString("X2", CultureInfo.InvariantCulture);

	/// <inheritdoc/>
	public override string ToString()
		=> ToHtml();
}

/// <summary>
/// A bar of the splash screen, the top one or the bottom one: a gradient between two colors, each with its own transparency.
/// </summary>
/// <param name="Flow">The direction of the gradient.</param>
/// <param name="StartColor">The color at the start.</param>
/// <param name="StartAlpha">The opacity of the start color, from 0 (transparent) to 255.</param>
/// <param name="EndColor">The color at the end.</param>
/// <param name="EndAlpha">The opacity of the end color, from 0 to 255.</param>
public sealed record SplashBar(SplashGradientFlow Flow, SplashColor StartColor, int StartAlpha, SplashColor EndColor, int EndAlpha)
{
	/// <summary>The bar that a new project has: a gradient from <c>#404040</c> to <c>#202020</c> at 192 of 255, from the top to the bottom.</summary>
	public static readonly SplashBar Default = new(SplashGradientFlow.TopToBottom, new SplashColor(0x40, 0x40, 0x40), 192, new SplashColor(0x20, 0x20, 0x20), 192);

	/// <summary>
	/// Brings the opacities into their range.
	/// </summary>
	/// <returns>The bar.</returns>
	public SplashBar Clamped()
		=> this with { StartAlpha = Math.Clamp(StartAlpha, SplashSettings.MinAlpha, SplashSettings.MaxAlpha), EndAlpha = Math.Clamp(EndAlpha, SplashSettings.MinAlpha, SplashSettings.MaxAlpha) };
}

/// <summary>
/// The settings of the splash screen of the launcher, <c>splash.xml</c> in the engine folder: the accent of the window, the two bars, the color of the text and how long
/// the splash is shown. The element names and the spellings of the values are the ones of the launcher and the old page.
/// </summary>
/// <param name="WindowAccent">The accent of the window.</param>
/// <param name="TopBar">The bar at the top.</param>
/// <param name="BottomBar">The bar at the bottom.</param>
/// <param name="FontColor">The color of the text.</param>
/// <param name="DisplayTimeMilliseconds">How long the splash is shown, in milliseconds, from 1000 to 5000 (the page shows seconds with one decimal).</param>
public sealed record SplashSettings(SplashAccent WindowAccent, SplashBar TopBar, SplashBar BottomBar, SplashColor FontColor, int DisplayTimeMilliseconds)
{
	/// <summary>The lowest opacity.</summary>
	public const int MinAlpha = 0;

	/// <summary>The highest opacity.</summary>
	public const int MaxAlpha = 255;

	/// <summary>The shortest time that the splash is shown, in milliseconds.</summary>
	public const int MinDisplayTime = 1000;

	/// <summary>The longest time that the splash is shown, in milliseconds.</summary>
	public const int MaxDisplayTime = 5000;

	/// <summary>The settings that a new project has.</summary>
	public static readonly SplashSettings Default = new(SplashAccent.AcrylicBlur, SplashBar.Default, SplashBar.Default, SplashColor.White, 1500);

	/// <summary>The accents that the page offers.</summary>
	public static readonly IReadOnlyList<SplashAccent> OfferedAccents = [SplashAccent.None, SplashAccent.AcrylicBlur];

	/// <summary>Gets the accents that can be chosen for these settings: the ones that the page offers, and the one that the file has, which the page keeps in its list.</summary>
	public IReadOnlyList<SplashAccent> AllowedAccents
		=> [.. OfferedAccents.Append(WindowAccent).Distinct()];

	/// <summary>
	/// Brings every value into its range: the opacities from 0 to 255 and the time from 1000 to 5000 milliseconds.
	/// </summary>
	/// <returns>The settings.</returns>
	public SplashSettings Clamped()
		=> this with { TopBar = TopBar.Clamped(), BottomBar = BottomBar.Clamped(), DisplayTimeMilliseconds = Math.Clamp(DisplayTimeMilliseconds, MinDisplayTime, MaxDisplayTime) };
}
