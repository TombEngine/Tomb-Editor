using NLog;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.Icons;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the picture key of a view model (a plain string, so that the view models know no WPF type) into an image: an icon of <c>TombLib.Icons</c>, an engine badge or a mode picture.
/// A key that names no picture gives no image and one warning in the log, so a missing resource never stops a view from showing.
/// </summary>
public sealed class ShellImageConverter : IValueConverter
{
	/// <summary>The key of the logo of TombIDE, which is the icon of the window.</summary>
	public const string LogoKey = "ide.logo";

	private const string PackPrefix = "pack://application:,,,/TombIDE.Wpf;component/";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly ConcurrentDictionary<string, ImageSource?> s_cache = new(StringComparer.Ordinal);

	private static int s_cacheVersion = IconSources.Version;

	/// <summary>Gets or sets which family of pictures the keys name.</summary>
	public ShellImageKind Kind { get; set; }

	/// <summary>
	/// Loads the picture of a key.
	/// </summary>
	/// <param name="kind">The family of the picture.</param>
	/// <param name="key">The key.</param>
	/// <returns>The frozen image, or <see langword="null"/> when the key names none.</returns>
	public static ImageSource? Load(ShellImageKind kind, string key)
	{
		// An icon of TombLib.Icons takes its colors from the palette (inverted on a light one), so the pictures of the palette before are dropped.
		int version = IconSources.Version;

		if (Interlocked.Exchange(ref s_cacheVersion, version) != version)
			s_cache.Clear();

		return s_cache.GetOrAdd(kind + ":" + key, _ => Create(kind, key));
	}

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } key ? Load(Kind, key) : null;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	private static ImageSource? Create(ShellImageKind kind, string key)
	{
		try
		{
			switch (kind)
			{
				case ShellImageKind.Badge:
					return LoadPng("Resources/Badges/" + key + ".png");

				case ShellImageKind.Mode:
					// A mode picture is a PNG of the application, or an icon of TombLib.Icons (the key names its category: the Game page has one).
					return key.Contains('/', StringComparison.Ordinal) ? IconSources.Load(IconId.Parse(key)) : LoadPng("Resources/Modes/" + key + ".png");

				default:
					return key == LogoKey ? LoadPng("TIDE.ico") : IconSources.Load(IconId.Parse(key));
			}
		}
		catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException or UriFormatException)
		{
			s_logger.Warn(exception, "The picture {0} ({1}) could not be loaded.", key, kind);

			return null;
		}
	}

	private static BitmapSource LoadPng(string relativePath)
	{
		var image = new BitmapImage();

		image.BeginInit();
		image.UriSource = new Uri(PackPrefix + relativePath, UriKind.Absolute);
		image.CacheOption = BitmapCacheOption.OnLoad;
		image.EndInit();
		image.Freeze();

		return image;
	}
}
