using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Game;

/// <summary>
/// A change of one bar of the splash screen: the values that are given change, the others stay. Unlike the controls of the Game page, which bring a value into its range, a change refuses
/// a value outside of it, so whoever asked for it learns that it was not written.
/// </summary>
/// <param name="Flow">The direction of the gradient.</param>
/// <param name="StartColor">The color at the start.</param>
/// <param name="StartAlpha">The opacity of the start color, from 0 to 255.</param>
/// <param name="EndColor">The color at the end.</param>
/// <param name="EndAlpha">The opacity of the end color, from 0 to 255.</param>
public sealed record SplashBarChange(SplashGradientFlow? Flow = null, SplashColor? StartColor = null, int? StartAlpha = null, SplashColor? EndColor = null, int? EndAlpha = null)
{
	/// <summary>Gets a value indicating whether the change gives no value.</summary>
	public bool IsEmpty => Flow is null && StartColor is null && StartAlpha is null && EndColor is null && EndAlpha is null;

	/// <summary>
	/// Makes the bar that the change gives.
	/// </summary>
	/// <param name="bar">The bar now.</param>
	/// <param name="name">The name of the bar, for the message.</param>
	/// <returns>The bar after the change.</returns>
	/// <exception cref="ArgumentException">A direction is not one of its values, or an opacity is outside of its range.</exception>
	public SplashBar ApplyTo(SplashBar bar, string name)
	{
		if (Flow is { } flow && !Enum.IsDefined(flow))
			throw new ArgumentException($"The direction of the {name} is not one of its values.");

		return bar with
		{
			Flow = Flow ?? bar.Flow,
			StartColor = StartColor ?? bar.StartColor,
			StartAlpha = CheckAlpha(StartAlpha, name) ?? bar.StartAlpha,
			EndColor = EndColor ?? bar.EndColor,
			EndAlpha = CheckAlpha(EndAlpha, name) ?? bar.EndAlpha
		};
	}

	private static int? CheckAlpha(int? alpha, string name)
	{
		if (alpha is { } value && (value < SplashSettings.MinAlpha || value > SplashSettings.MaxAlpha))
			throw new ArgumentException($"An opacity of the {name} is from {SplashSettings.MinAlpha} to {SplashSettings.MaxAlpha}, not {value}.");

		return alpha;
	}
}

/// <summary>
/// A change of the settings of the splash screen (<c>splash.xml</c>): the values that are given change, the others stay. The rules are the ones of the Game page: an opacity from 0 to 255,
/// a time from 1 to 5 seconds, and an accent that the page offers or that the file has already; a value that the page would not set is refused, not brought into range.
/// </summary>
/// <param name="WindowAccent">The accent of the window.</param>
/// <param name="TopBar">The change of the bar at the top.</param>
/// <param name="BottomBar">The change of the bar at the bottom.</param>
/// <param name="FontColor">The color of the text.</param>
/// <param name="DisplayTimeMilliseconds">How long the splash is shown, in milliseconds.</param>
public sealed record SplashSettingsChange(
	SplashAccent? WindowAccent = null,
	SplashBarChange? TopBar = null,
	SplashBarChange? BottomBar = null,
	SplashColor? FontColor = null,
	int? DisplayTimeMilliseconds = null)
{
	/// <summary>Gets a value indicating whether the change touches a bar; the bars are drawn only around a picture.</summary>
	public bool ChangesBars => TopBar is { IsEmpty: false } || BottomBar is { IsEmpty: false };

	/// <summary>
	/// The accents that a change may set when the settings have an accent now: the ones that the page offers, and the one that the file has, which the page keeps in its list.
	/// </summary>
	/// <param name="current">The accent that the settings have now.</param>
	/// <returns>The accents.</returns>
	public static IReadOnlyList<SplashAccent> AllowedAccents(SplashAccent current)
		=> [.. SplashSettings.OfferedAccents.Append(current).Distinct()];

	/// <summary>
	/// Makes the settings that the change gives.
	/// </summary>
	/// <param name="settings">The settings now.</param>
	/// <returns>The settings after the change.</returns>
	/// <exception cref="ArgumentException">A value is outside of its range, or the accent is not one that the page offers or the file has.</exception>
	public SplashSettings ApplyTo(SplashSettings settings)
	{
		if (WindowAccent is { } accent && !AllowedAccents(settings.WindowAccent).Contains(accent))
			throw new ArgumentException($"The accent of the window is {string.Join(" or ", AllowedAccents(settings.WindowAccent))}, not {accent}.");

		if (DisplayTimeMilliseconds is { } time && (time < SplashSettings.MinDisplayTime || time > SplashSettings.MaxDisplayTime))
			throw new ArgumentException($"The splash screen is shown from {SplashSettings.MinDisplayTime} to {SplashSettings.MaxDisplayTime} milliseconds, not {time}.");

		return settings with
		{
			WindowAccent = WindowAccent ?? settings.WindowAccent,
			TopBar = TopBar?.ApplyTo(settings.TopBar, "top bar") ?? settings.TopBar,
			BottomBar = BottomBar?.ApplyTo(settings.BottomBar, "bottom bar") ?? settings.BottomBar,
			FontColor = FontColor ?? settings.FontColor,
			DisplayTimeMilliseconds = DisplayTimeMilliseconds ?? settings.DisplayTimeMilliseconds
		};
	}
}
