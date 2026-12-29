using DarkUI.WPF;
using System;
using System.Collections.Generic;
using System.Windows.Media;
using TombLib.Icons;
using TombLib.WPF.Controls.Problems;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// The images of the <see cref="StudioIcon"/> set in the colors of the palette that is on now.
/// </summary>
/// <remarks>
/// An image is built once for a palette: the cache is dropped when <see cref="ThemeManager"/> changes the palette, and the controls that
/// show an icon (<see cref="StudioIconImage"/>) ask again. Call every member on the UI thread. The three severities are the icons of <c>TombLib.Icons</c> that
/// the whole program shares (<see cref="SeverityIcon.GetPath"/>), which read their colors from the palette too.
/// </remarks>
internal static class StudioIcons
{
	private static readonly Dictionary<StudioIcon, ImageSource> s_cache = [];

	private static bool s_isSubscribed;

	/// <summary>
	/// Gets the image of an icon for the palette that is on.
	/// </summary>
	/// <param name="icon">The icon.</param>
	/// <returns>The frozen image.</returns>
	public static ImageSource Get(StudioIcon icon)
	{
		Subscribe();

		if (!s_cache.TryGetValue(icon, out ImageSource? image))
			s_cache[icon] = image = GetSharedId(icon) is { } id ? IconSources.Load(id) : StudioIconDrawings.Create(icon, static key => ThemeTokens.Color(key));

		return image;
	}

	/// <summary>
	/// Gets the image for the key that a result row carries (<see cref="GetKey"/>), which is the glyph hook of a tree.
	/// </summary>
	/// <param name="key">The key, or <see langword="null"/>.</param>
	/// <returns>The image, or <see langword="null"/> when the key names no icon.</returns>
	public static ImageSource? Resolve(string? key)
		=> key is not null && Enum.TryParse(key, ignoreCase: false, out StudioIcon icon) ? Get(icon) : null;

	/// <summary>
	/// Gets the key that <see cref="Resolve"/> turns into the image of an icon.
	/// </summary>
	/// <param name="icon">The icon.</param>
	/// <returns>The key.</returns>
	public static string GetKey(StudioIcon icon)
		=> icon.ToString();

	private static string? GetSharedId(StudioIcon icon)
		=> icon switch
		{
			StudioIcon.Error => SeverityIcon.GetPath(ProblemSeverity.Error),
			StudioIcon.Warning => SeverityIcon.GetPath(ProblemSeverity.Warning),
			StudioIcon.Information => SeverityIcon.GetPath(ProblemSeverity.Information),
			_ => null
		};

	private static void Subscribe()
	{
		if (s_isSubscribed)
			return;

		s_isSubscribed = true;
		ThemeManager.ThemeDefinitionChanged += static _ => s_cache.Clear();
	}
}
