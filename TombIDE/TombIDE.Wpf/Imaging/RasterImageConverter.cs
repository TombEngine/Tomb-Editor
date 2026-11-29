using Nickelony.Toolkit.NativeIcons;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// Turns the pixels of a picture of the view models (a <see cref="RasterImage"/>, red, green, blue and alpha, which the view models hold so that they know no WPF type) into a frozen bitmap for
/// the screen. This is the only place where pixels become a <see cref="BitmapSource"/>; the same pixels give the same bitmap, so a picture that many views show is converted once.
/// </summary>
public sealed class RasterImageConverter : IValueConverter
{
	private static readonly ConditionalWeakTable<RasterImage, BitmapSource> s_cache = [];

	/// <summary>
	/// Makes the bitmap of some pixels.
	/// </summary>
	/// <param name="image">The pixels, or <see langword="null"/>.</param>
	/// <returns>The frozen bitmap, or <see langword="null"/> when there are no pixels.</returns>
	public static BitmapSource? ToBitmap(RasterImage? image)
		=> image is null ? null : s_cache.GetValue(image, Create);

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> ToBitmap(value as RasterImage);

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();

	private static BitmapSource Create(RasterImage image)
	{
		ReadOnlySpan<byte> rgba = image.Pixels.Span;
		byte[] bgra = new byte[rgba.Length];

		for (int i = 0; i + 3 < rgba.Length; i += 4)
		{
			bgra[i] = rgba[i + 2];
			bgra[i + 1] = rgba[i + 1];
			bgra[i + 2] = rgba[i];
			bgra[i + 3] = rgba[i + 3];
		}

		BitmapSource bitmap = BitmapSource.Create(image.Width, image.Height, 96.0, 96.0, PixelFormats.Bgra32, null, bgra, image.Width * 4);

		bitmap.Freeze();

		return bitmap;
	}
}
