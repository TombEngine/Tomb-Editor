using Nickelony.Toolkit.NativeIcons;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// What a preview needs from a picture, in pixels: the part of it (the crop) and the size on the screen that it is drawn at. It is the key of the cache of scaled previews.
/// </summary>
/// <param name="CropX">The left edge of the part of the picture, in its pixels.</param>
/// <param name="CropY">The top edge of the part.</param>
/// <param name="CropWidth">The width of the part.</param>
/// <param name="CropHeight">The height of the part.</param>
/// <param name="PixelWidth">The width in device pixels at which the part is drawn.</param>
/// <param name="PixelHeight">The height in device pixels at which the part is drawn.</param>
public readonly record struct PreviewScaleKey(int CropX, int CropY, int CropWidth, int CropHeight, int PixelWidth, int PixelHeight);

/// <summary>
/// Scales the pictures of the previews on the CPU to the exact size of the device pixels that they are drawn on (owner report 2026-11-29: the previews were pixelated). WPF shrinks a bitmap on the
/// graphics card, which aliases badly when it shrinks by a factor of five or more (a 1920 x 1080 picture into a frame of 216 px); the area filter of <see cref="RasterImage.Resize"/>, in linear light,
/// does not. The result is drawn 1:1. A part of a picture is cropped first. A picture is never enlarged here (WPF does that, with its own filter), and the scaled bitmaps are cached by their key, so
/// a redraw or a change of theme does not scale again.
/// </summary>
public static class PreviewScaler
{
	private const int CachedPerImage = 8;

	private static readonly ConditionalWeakTable<RasterImage, Dictionary<PreviewScaleKey, BitmapSource>> s_cache = [];

	/// <summary>
	/// Works out how a part of a picture has to be scaled to be drawn at a size.
	/// </summary>
	/// <param name="imageWidth">The width of the picture in pixels.</param>
	/// <param name="imageHeight">The height of the picture in pixels.</param>
	/// <param name="crop">The part of the picture to draw, relative to the picture (0 to 1), or <see langword="null"/> for all of it.</param>
	/// <param name="width">The width of the destination in device-independent units.</param>
	/// <param name="height">The height of the destination in device-independent units.</param>
	/// <param name="dpiScaleX">The device pixels of a unit across.</param>
	/// <param name="dpiScaleY">The device pixels of a unit down.</param>
	/// <returns>The key; <see langword="null"/> when the part is not larger than the destination in both directions (nothing is scaled down), or there is nothing to draw.</returns>
	public static PreviewScaleKey? GetKey(int imageWidth, int imageHeight, Rect? crop, double width, double height, double dpiScaleX, double dpiScaleY)
	{
		if (imageWidth <= 0 || imageHeight <= 0)
			return null;

		Rect part = crop ?? new Rect(0, 0, 1, 1);
		int cropX = Math.Clamp((int)Math.Round(part.X * imageWidth), 0, Math.Max(0, imageWidth - 1));
		int cropY = Math.Clamp((int)Math.Round(part.Y * imageHeight), 0, Math.Max(0, imageHeight - 1));
		int cropWidth = Math.Clamp((int)Math.Round(part.Width * imageWidth), 1, imageWidth - cropX);
		int cropHeight = Math.Clamp((int)Math.Round(part.Height * imageHeight), 1, imageHeight - cropY);
		int pixelWidth = (int)Math.Round(width * dpiScaleX);
		int pixelHeight = (int)Math.Round(height * dpiScaleY);

		if (pixelWidth <= 0 || pixelHeight <= 0)
			return null;

		// A part that is not larger than where it goes in both directions is left to WPF, which enlarges it with its own filter: nothing is enlarged here.
		return cropWidth <= pixelWidth || cropHeight <= pixelHeight ? null : new PreviewScaleKey(cropX, cropY, cropWidth, cropHeight, pixelWidth, pixelHeight);
	}

	/// <summary>
	/// Gets the bitmap of a part of a picture at the size of the device pixels that it is drawn on.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <param name="key">What to cut and how large to make it (<see cref="GetKey"/>).</param>
	/// <returns>The frozen bitmap, which has exactly the size of the key; it is made once for each key.</returns>
	public static BitmapSource GetScaled(RasterImage image, PreviewScaleKey key)
	{
		Dictionary<PreviewScaleKey, BitmapSource> cache = s_cache.GetOrCreateValue(image);

		lock (cache)
		{
			if (cache.TryGetValue(key, out BitmapSource? cached))
				return cached;

			RasterImage part = key.CropX == 0 && key.CropY == 0 && key.CropWidth == image.Width && key.CropHeight == image.Height ? image : Crop(image, key);
			BitmapSource bitmap = RasterImageConverter.ToBitmap(part.Resize(key.PixelWidth, key.PixelHeight))!;

			// A few sizes for each picture (the screen shapes and the DPI of the windows): the oldest are dropped.
			if (cache.Count >= CachedPerImage)
				cache.Clear();

			cache[key] = bitmap;

			return bitmap;
		}
	}

	private static RasterImage Crop(RasterImage image, PreviewScaleKey key)
	{
		ReadOnlySpan<byte> source = image.Pixels.Span;
		byte[] part = new byte[key.CropWidth * key.CropHeight * 4];

		for (int row = 0; row < key.CropHeight; row++)
			source.Slice((((key.CropY + row) * image.Width) + key.CropX) * 4, key.CropWidth * 4).CopyTo(part.AsSpan(row * key.CropWidth * 4, key.CropWidth * 4));

		return new RasterImage(key.CropWidth, key.CropHeight, part);
	}
}
