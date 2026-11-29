using NLog;
using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Loads the image that a path names (the banner that a plugin ships). The file is read whole when the image is made, so that it is not held open: the plugin can be removed or installed again while
/// its banner is shown. A path that names no image gives no image, and a line in the log.
/// </summary>
public sealed class FileImageConverter : IValueConverter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is not string { Length: > 0 } path)
			return null;

		try
		{
			var image = new BitmapImage();

			image.BeginInit();
			image.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
			image.CacheOption = BitmapCacheOption.OnLoad;
			image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
			image.EndInit();
			image.Freeze();

			return image;
		}
		catch (Exception exception) when (exception is IOException or NotSupportedException or UriFormatException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
		{
			s_logger.Warn(exception, "The image {0} could not be loaded.", path);

			return null;
		}
	}

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
