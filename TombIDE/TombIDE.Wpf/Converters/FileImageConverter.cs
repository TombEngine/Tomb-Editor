using NLog;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Loads the image that a path names (the banner that a plugin ships). The file is read whole by .NET before the image is decoded, so that it is not held open (the plugin can be removed or
/// installed again while its banner is shown) and a path longer than 260 characters is read as well. A path that names no image, or a file that cannot be decoded, gives no image and a line in the
/// log: a converter that throws would take the window down.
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
			using var stream = new MemoryStream(File.ReadAllBytes(path), writable: false);
			var image = new BitmapImage();

			image.BeginInit();
			image.StreamSource = stream;
			image.CacheOption = BitmapCacheOption.OnLoad;
			image.EndInit();
			image.Freeze();

			return image;
		}
		catch (Exception exception) when (exception is IOException or NotSupportedException or FormatException or ExternalException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
		{
			s_logger.Warn(exception, "The image {0} could not be loaded.", path);

			return null;
		}
	}

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
