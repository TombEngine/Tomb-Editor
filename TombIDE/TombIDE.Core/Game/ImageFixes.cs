using Nickelony.Toolkit.NativeIcons;
using System;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// The fixes of a picture (plan step 8.2b, rules U05): each makes a new picture and leaves the one it was given as it is. None of them makes a picture larger than it was, and none
/// crops unless it is the fix whose job is to crop.
/// </summary>
public static class ImageFixes
{
	private const double SameShapeTolerance = 0.005;

	/// <summary>
	/// Scales a picture down to fit inside a size, keeping its shape, and puts it in the middle of a canvas of that size. A picture that already fits is not scaled up: it is put in the
	/// middle of the canvas.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <param name="width">The width of the canvas.</param>
	/// <param name="height">The height of the canvas.</param>
	/// <param name="transparentFill">Whether the canvas is transparent where the picture is not (a logo); otherwise it is black.</param>
	/// <returns>The picture on its canvas.</returns>
	public static RasterImage Fit(RasterImage image, int width, int height, bool transparentFill)
	{
		double scale = Math.Min(1d, Math.Min((double)width / image.Width, (double)height / image.Height));
		int fittedWidth = Math.Max(1, (int)Math.Round(image.Width * scale));
		int fittedHeight = Math.Max(1, (int)Math.Round(image.Height * scale));

		RasterImage fitted = fittedWidth == image.Width && fittedHeight == image.Height ? image : image.Resize(fittedWidth, fittedHeight);

		byte[] canvas = new byte[width * height * 4];

		if (!transparentFill)
		{
			for (int i = 3; i < canvas.Length; i += 4)
				canvas[i] = 255;
		}

		int left = (width - fittedWidth) / 2;
		int top = (height - fittedHeight) / 2;

		CopyRows(fitted.Pixels.Span, fittedWidth, fittedHeight, canvas, width, left, top);

		return new RasterImage(width, height, canvas);
	}

	/// <summary>
	/// Crops the middle of a picture to the shape of a size and scales it down to that size. A picture that is smaller than the size is cropped to the shape and not scaled up.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <param name="width">The width of the result.</param>
	/// <param name="height">The height of the result.</param>
	/// <returns>The picture, which has the shape of the size and is at most as large as the size.</returns>
	public static RasterImage Fill(RasterImage image, int width, int height)
	{
		RasterImage cropped = CropToRatio(image, (double)width / height);

		if (cropped.Width <= width && cropped.Height <= height)
			return cropped;

		return cropped.Resize(width, height);
	}

	/// <summary>
	/// Scales a picture down to a size that has its shape.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <param name="width">The width of the result.</param>
	/// <param name="height">The height of the result.</param>
	/// <returns>The picture at the new size; the picture itself when it has the size already.</returns>
	public static RasterImage Resize(RasterImage image, int width, int height)
		=> image.Width == width && image.Height == height ? image : image.Resize(width, height);

	/// <summary>
	/// Makes every pixel transparent (alpha below 128) or opaque (alpha 128 and above): the 50 % threshold.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <returns>The picture with alpha values of 0 and 255 only.</returns>
	public static RasterImage RoundAlpha(RasterImage image)
	{
		byte[] pixels = image.Pixels.ToArray();

		for (int i = 3; i < pixels.Length; i += 4)
			pixels[i] = pixels[i] >= 128 ? (byte)255 : (byte)0;

		return new RasterImage(image.Width, image.Height, pixels);
	}

	/// <summary>
	/// Crops the middle of a picture to a shape. Only the longer side is cut; nothing is scaled.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <param name="shape">The shape.</param>
	/// <returns>The cropped picture; the picture itself when it has the shape already.</returns>
	public static RasterImage CropToShape(RasterImage image, ScreenShape shape)
		=> CropToRatio(image, shape.Ratio);

	/// <summary>
	/// Makes the pixels that are black transparent, as the games that take black as transparent do.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <returns>The picture whose black pixels are transparent.</returns>
	public static RasterImage BlackToTransparent(RasterImage image)
	{
		byte[] pixels = image.Pixels.ToArray();

		for (int i = 0; i < pixels.Length; i += 4)
		{
			if (pixels[i + 3] == 255 && pixels[i] == 0 && pixels[i + 1] == 0 && pixels[i + 2] == 0)
				pixels[i + 3] = 0;
		}

		return new RasterImage(image.Width, image.Height, pixels);
	}

	/// <summary>
	/// Tells whether two ratios are the same shape for the purpose of a fix: they differ by less than half a percent.
	/// </summary>
	/// <param name="first">The first ratio.</param>
	/// <param name="second">The second ratio.</param>
	/// <returns><see langword="true"/> when the shapes are the same.</returns>
	public static bool IsSameShape(double first, double second)
		=> Math.Abs(first / second - 1d) < SameShapeTolerance;

	private static RasterImage CropToRatio(RasterImage image, double ratio)
	{
		double current = (double)image.Width / image.Height;

		if (IsSameShape(current, ratio))
			return image;

		int width = image.Width;
		int height = image.Height;

		if (current > ratio)
			width = Math.Max(1, (int)Math.Round(image.Height * ratio));
		else
			height = Math.Max(1, (int)Math.Round(image.Width / ratio));

		int left = (image.Width - width) / 2;
		int top = (image.Height - height) / 2;
		byte[] pixels = new byte[width * height * 4];
		ReadOnlySpan<byte> source = image.Pixels.Span;

		for (int y = 0; y < height; y++)
			source.Slice(((top + y) * image.Width + left) * 4, width * 4).CopyTo(pixels.AsSpan(y * width * 4));

		return new RasterImage(width, height, pixels);
	}

	// Copies a picture into a canvas of RGBA pixels at a position, row by row.
	private static void CopyRows(ReadOnlySpan<byte> source, int width, int height, byte[] canvas, int canvasWidth, int left, int top)
	{
		for (int y = 0; y < height; y++)
			source.Slice(y * width * 4, width * 4).CopyTo(canvas.AsSpan(((top + y) * canvasWidth + left) * 4));
	}
}
