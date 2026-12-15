using NLog;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.Icons;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the picture key of a view model (a plain string, so that the view models know no WPF type) into an image: an icon of <c>TombLib.Icons</c> (an image that follows the theme), an engine badge or a mode picture.
/// A key that names no picture gives no image and one warning in the log, so a missing resource never stops a view from showing.
/// </summary>
public sealed class ShellImageConverter : IValueConverter
{
	/// <summary>The key of the logo of TombIDE, which is the icon of the window.</summary>
	public const string LogoKey = "ide.logo";

	private const string PackPrefix = "pack://application:,,,/TombIDE.Wpf;component/";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly ConcurrentDictionary<string, ImageSource?> s_cache = new(StringComparer.Ordinal);

	/// <summary>Gets or sets which family of pictures the keys name.</summary>
	public ShellImageKind Kind { get; set; }

	/// <summary>
	/// Loads the picture of a key.
	/// </summary>
	/// <param name="kind">The family of the picture.</param>
	/// <param name="key">The key.</param>
	/// <returns>The image (a frozen picture of the application, or an icon that follows the theme), or <see langword="null"/> when the key names none.</returns>
	public static ImageSource? Load(ShellImageKind kind, string key)
		=> IsIcon(kind, key) ? CreateIcon(key) : s_cache.GetOrAdd(kind + ":" + key, _ => Create(kind, key));

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } key ? Load(Kind, key) : null;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	// An icon of TombLib.Icons takes its colors from the theme, so a binding that evaluates once gets the image that follows the theme, and is not kept here (the library keeps it).
	private static bool IsIcon(ShellImageKind kind, string key)
		=> kind switch
		{
			ShellImageKind.Badge => false,
			_ => key != LogoKey
		};

	private static ImageSource? CreateIcon(string key)
	{
		try
		{
			return IconSources.LoadLive(IconId.Parse(key));
		}
		catch (Exception exception) when (exception is ArgumentException or IOException)
		{
			s_logger.Warn(exception, "The picture {0} could not be loaded.", key);

			return null;
		}
	}

	private static ImageSource? Create(ShellImageKind kind, string key)
	{
		try
		{
			return kind switch
			{
				ShellImageKind.Badge => LoadPng("Resources/Badges/" + key + ".png"),
				_ => LoadPng("TIDE.ico")
			};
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
