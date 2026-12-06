using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// The images of the <see cref="StudioIcon"/> set in the colours of the palette that is on now.
/// </summary>
/// <remarks>
/// An image is built once for a palette: the cache is dropped when <see cref="ThemeManager"/> changes the palette, and the controls that
/// show an icon (<see cref="StudioIconImage"/>) ask again. Call every member on the UI thread.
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
			s_cache[icon] = image = StudioIconDrawings.Create(icon, GetColor);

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

	private static Color GetColor(string key)
		=> Application.Current?.TryFindResource(key) is Color color ? color : Colors.Gray;

	private static void Subscribe()
	{
		if (s_isSubscribed)
			return;

		s_isSubscribed = true;
		ThemeManager.ThemeDefinitionChanged += static _ => s_cache.Clear();
	}
}
