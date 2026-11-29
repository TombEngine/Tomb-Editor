using System;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// How many pixels of a picture are transparent, opaque, and in between.
/// </summary>
/// <param name="Transparent">The pixels whose alpha is 0.</param>
/// <param name="Opaque">The pixels whose alpha is 255.</param>
/// <param name="Partial">The pixels whose alpha is from 1 to 254.</param>
public readonly record struct AlphaHistogram(long Transparent, long Opaque, long Partial)
{
	/// <summary>Whether any pixel is neither transparent nor opaque.</summary>
	public bool HasPartial => Partial > 0;

	/// <summary>Whether any pixel is not opaque.</summary>
	public bool HasTransparency => Transparent > 0 || Partial > 0;
}

/// <summary>
/// What the inspector found out about a picture: its size, its file type and depth, and its transparency.
/// </summary>
/// <param name="Size">The size in pixels.</param>
/// <param name="Format">The type of the file.</param>
/// <param name="BitsPerPixel">The depth that the file stores.</param>
/// <param name="FileHasAlpha">Whether the file stores transparency.</param>
/// <param name="Alpha">The transparency of the pixels.</param>
/// <param name="BlackPixels">The opaque pixels that are black (<c>#000000</c>).</param>
/// <param name="NearBlackPixels">The opaque pixels that are nearly black but not black (every colour at most 16, one at least 1).</param>
public sealed record ImageInfo(ImageSize Size, ImageFileFormat Format, int BitsPerPixel, bool FileHasAlpha, AlphaHistogram Alpha, long BlackPixels, long NearBlackPixels)
{
	/// <summary>The width in pixels.</summary>
	public int Width => Size.Width;

	/// <summary>The height in pixels.</summary>
	public int Height => Size.Height;

	/// <summary>The width divided by the height.</summary>
	public double Ratio => (double)Size.Width / Size.Height;
}

/// <summary>
/// Looks at the pixels of a picture (plan step 8.2b): the size, the type and depth of its file, and a histogram of its alpha channel.
/// </summary>
public static class ImageInspector
{
	private const int NearBlackLimit = 16;

	/// <summary>
	/// Inspects a picture.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <returns>What was found.</returns>
	public static ImageInfo Inspect(DecodedImage image)
	{
		ReadOnlySpan<byte> pixels = image.Pixels.Pixels.Span;
		long transparent = 0;
		long opaque = 0;
		long partial = 0;
		long black = 0;
		long nearBlack = 0;

		for (int i = 0; i < pixels.Length; i += 4)
		{
			byte alpha = pixels[i + 3];

			if (alpha == 0)
			{
				transparent++;

				continue;
			}

			if (alpha != 255)
			{
				partial++;

				continue;
			}

			opaque++;

			int brightest = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2]));

			if (brightest == 0)
				black++;
			else if (brightest <= NearBlackLimit)
				nearBlack++;
		}

		return new ImageInfo(new ImageSize(image.Width, image.Height), image.Format, image.BitsPerPixel, image.FileHasAlpha, new AlphaHistogram(transparent, opaque, partial), black, nearBlack);
	}
}
