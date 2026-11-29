using Nickelony.Toolkit.NativeIcons;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns pixels and the size that they are drawn at (in device-independent units, a square) into a bitmap that has that size in device pixels when the pixels are larger, so that it is drawn 1:1
/// and not shrunk by the graphics card (<see cref="PreviewScaler"/>); the 96 px tile of the icon mosaic is the 256 px image scaled this way. Pixels that are not larger are not scaled.
/// </summary>
public sealed class ScaledRasterImageConverter : IMultiValueConverter
{
	/// <inheritdoc/>
	public object? Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
	{
		if (values.Length < 2 || values[0] is not RasterImage image || values[1] is not int size || size <= 0)
			return RasterImageConverter.ToBitmap(values.Length > 0 ? values[0] as RasterImage : null);

		DpiScale dpi = Application.Current?.MainWindow is { } window ? VisualTreeHelper.GetDpi(window) : new DpiScale(1, 1);

		return PreviewScaler.GetKey(image.Width, image.Height, null, size, size, dpi.DpiScaleX, dpi.DpiScaleY) is { } key ? PreviewScaler.GetScaled(image, key) : RasterImageConverter.ToBitmap(image);
	}

	/// <inheritdoc/>
	public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
