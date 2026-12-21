using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using System.Drawing;
using System.Drawing.Imaging;
using SkiaSharp;
using TombIDE.Core.Game;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Pictures that the tests make: generated pixels, and files of each type made from them (the page itself never writes a WEBP or a JPEG; the tests do, to have something to read).
/// </summary>
internal static class TestImages
{
	/// <summary>
	/// A picture whose pixels differ by place, so that a crop or a scale can be told from a wrong one: red grows to the right, green downwards, blue is a fixed value.
	/// </summary>
	public static RasterImage Gradient(int width, int height, byte alpha = 255, byte blue = 90)
	{
		byte[] pixels = new byte[width * height * 4];

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int index = (y * width + x) * 4;

				pixels[index] = (byte)(x * 255 / Math.Max(1, width - 1));
				pixels[index + 1] = (byte)(y * 255 / Math.Max(1, height - 1));
				pixels[index + 2] = blue;
				pixels[index + 3] = alpha;
			}
		}

		return new RasterImage(width, height, pixels);
	}

	/// <summary>A picture of one color.</summary>
	public static RasterImage Solid(int width, int height, byte red, byte green, byte blue, byte alpha = 255)
	{
		byte[] pixels = new byte[width * height * 4];

		for (int i = 0; i < pixels.Length; i += 4)
		{
			pixels[i] = red;
			pixels[i + 1] = green;
			pixels[i + 2] = blue;
			pixels[i + 3] = alpha;
		}

		return new RasterImage(width, height, pixels);
	}

	/// <summary>The pixel at a place, as red, green, blue and alpha.</summary>
	public static (byte R, byte G, byte B, byte A) Pixel(RasterImage image, int x, int y)
	{
		int index = (y * image.Width + x) * 4;
		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		return (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]);
	}

	/// <summary>The same picture with one pixel changed.</summary>
	public static RasterImage With(RasterImage image, int x, int y, byte red, byte green, byte blue, byte alpha)
	{
		byte[] pixels = image.Pixels.ToArray();
		int index = (y * image.Width + x) * 4;

		pixels[index] = red;
		pixels[index + 1] = green;
		pixels[index + 2] = blue;
		pixels[index + 3] = alpha;

		return new RasterImage(image.Width, image.Height, pixels);
	}

	/// <summary>
	/// An icon file (.ico) with a square <see cref="Gradient"/> image of each size: the 256 pixel image stored as a PNG, as Windows stores it, the others as bitmaps.
	/// </summary>
	/// <param name="images">The edge of each image in pixels, and its blue value, which tells the images of two icons apart.</param>
	/// <returns>The bytes of the file.</returns>
	public static byte[] Icon(params (int Size, byte Blue)[] images)
		=> IcoCodec.Encode(new IconImageSet(images.Select(static image => image.Size >= 256 ? IconImage.FromPng(Gradient(image.Size, image.Size, blue: image.Blue)) : IconImage.FromBitmap(Gradient(image.Size, image.Size, blue: image.Blue)))));

	/// <summary>A PNG file.</summary>
	public static byte[] Png(RasterImage image)
		=> ImageEncoder.EncodePng(image);

	/// <summary>A 24-bit bitmap file.</summary>
	public static byte[] Bitmap24(RasterImage image)
		=> ImageEncoder.EncodeBitmap24(image);

	/// <summary>A 32-bit bitmap file whose fourth byte is zero, as many programs write it (it is not an alpha channel).</summary>
	public static byte[] Bitmap32WithoutAlpha(RasterImage image)
	{
		int width = image.Width;
		int height = image.Height;
		byte[] file = new byte[14 + 40 + width * height * 4];

		file[0] = (byte)'B';
		file[1] = (byte)'M';

		BitConverter.GetBytes(file.Length).CopyTo(file, 2);
		BitConverter.GetBytes(54).CopyTo(file, 10);
		BitConverter.GetBytes(40).CopyTo(file, 14);
		BitConverter.GetBytes(width).CopyTo(file, 18);
		BitConverter.GetBytes(height).CopyTo(file, 22);
		BitConverter.GetBytes((short)1).CopyTo(file, 26);
		BitConverter.GetBytes((short)32).CopyTo(file, 28);

		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int source = (y * width + x) * 4;
				int target = 54 + ((height - 1 - y) * width + x) * 4;

				file[target] = pixels[source + 2];
				file[target + 1] = pixels[source + 1];
				file[target + 2] = pixels[source];
				file[target + 3] = 0;
			}
		}

		return file;
	}

	/// <summary>A JPEG file, made by GDI+.</summary>
	public static byte[] Jpeg(RasterImage image)
	{
		using Bitmap bitmap = ToBitmap(image);
		using var stream = new MemoryStream();

		bitmap.Save(stream, ImageFormat.Jpeg);

		return stream.ToArray();
	}

	/// <summary>A lossless WEBP file, made by SkiaSharp (the page itself never writes WEBP; the tests do, to have something to read).</summary>
	public static byte[] Webp(RasterImage image)
	{
		var info = new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
		byte[] pixels = image.Pixels.ToArray();

		using SKImage skImage = SKImage.FromPixelCopy(info, pixels) ?? throw new InvalidOperationException("The picture cannot be made.");
		using SKData encoded = skImage.Encode(SKEncodedImageFormat.Webp, 100) ?? throw new InvalidOperationException("The WEBP cannot be made.");

		return encoded.ToArray();
	}

	/// <summary>A 24-bit PCX file (three planes, run-length coded), written here because no library writes the type.</summary>
	public static byte[] Pcx(RasterImage image)
	{
		int width = image.Width;
		int height = image.Height;
		int bytesPerLine = width + (width % 2);
		var file = new List<byte>();
		byte[] header = new byte[128];

		header[0] = 0x0A;
		header[1] = 5;
		header[2] = 1;
		header[3] = 8;

		BitConverter.GetBytes((short)(width - 1)).CopyTo(header, 8);
		BitConverter.GetBytes((short)(height - 1)).CopyTo(header, 10);
		BitConverter.GetBytes((short)72).CopyTo(header, 12);
		BitConverter.GetBytes((short)72).CopyTo(header, 14);

		header[65] = 3;

		BitConverter.GetBytes((short)bytesPerLine).CopyTo(header, 66);
		BitConverter.GetBytes((short)1).CopyTo(header, 68);

		file.AddRange(header);

		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int y = 0; y < height; y++)
		{
			for (int plane = 0; plane < 3; plane++)
			{
				for (int x = 0; x < bytesPerLine; x++)
				{
					byte value = x < width ? pixels[(y * width + x) * 4 + plane] : (byte)0;

					if (value >= 0xC0)
						file.Add(0xC1);

					file.Add(value);
				}
			}
		}

		return [.. file];
	}

	/// <summary>
	/// A 24-bit or 32-bit TGA file. The origin bit of the descriptor says whether the rows are stored from the top; a run-length coded file stores every row as runs of equal pixels.
	/// </summary>
	public static byte[] Tga(RasterImage image, int depth = 24, bool rle = false, bool topLeft = false, bool withAlphaBits = true)
	{
		int width = image.Width;
		int height = image.Height;
		int bytes = depth / 8;
		var file = new List<byte>();
		byte[] header = new byte[18];

		header[2] = (byte)(rle ? 10 : 2);

		BitConverter.GetBytes((short)width).CopyTo(header, 12);
		BitConverter.GetBytes((short)height).CopyTo(header, 14);

		header[16] = (byte)depth;
		header[17] = (byte)((topLeft ? 0x20 : 0) | (depth == 32 && withAlphaBits ? 8 : 0));

		file.AddRange(header);

		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int row = 0; row < height; row++)
		{
			int y = topLeft ? row : height - 1 - row;
			var line = new List<byte[]>();

			for (int x = 0; x < width; x++)
			{
				int index = ((y * width) + x) * 4;

				line.Add(bytes == 4 ? [pixels[index + 2], pixels[index + 1], pixels[index], pixels[index + 3]] : [pixels[index + 2], pixels[index + 1], pixels[index]]);
			}

			if (!rle)
			{
				foreach (byte[] pixel in line)
					file.AddRange(pixel);

				continue;
			}

			// Runs of equal pixels, at most 128 long, a packet of one pixel for a pixel that is alone.
			for (int x = 0; x < width;)
			{
				int run = 1;

				while (x + run < width && run < 128 && line[x + run].SequenceEqual(line[x]))
					run++;

				file.Add((byte)(0x80 | (run - 1)));
				file.AddRange(line[x]);

				x += run;
			}
		}

		return [.. file];
	}

	/// <summary>An 8-bit TGA file with a color map of 24-bit entries (image type 1): every pixel is an index into the map.</summary>
	public static byte[] TgaColorMapped(int width, int height, byte[] indices, (byte R, byte G, byte B)[] map)
	{
		var file = new List<byte>();
		byte[] header = new byte[18];

		header[1] = 1;
		header[2] = 1;

		BitConverter.GetBytes((short)0).CopyTo(header, 3);
		BitConverter.GetBytes((short)map.Length).CopyTo(header, 5);

		header[7] = 24;

		BitConverter.GetBytes((short)width).CopyTo(header, 12);
		BitConverter.GetBytes((short)height).CopyTo(header, 14);

		header[16] = 8;
		header[17] = 0x20;

		file.AddRange(header);

		foreach ((byte r, byte g, byte b) in map)
			file.AddRange([b, g, r]);

		file.AddRange(indices);

		return [.. file];
	}

	/// <summary>An 8-bit PCX file with a palette of 256 colors at its end, run-length coded.</summary>
	public static byte[] Pcx8(int width, int height, byte[] indices, (byte R, byte G, byte B)[] palette)
	{
		int bytesPerLine = width + (width % 2);
		var file = new List<byte>();
		byte[] header = new byte[128];

		header[0] = 0x0A;
		header[1] = 5;
		header[2] = 1;
		header[3] = 8;

		BitConverter.GetBytes((short)(width - 1)).CopyTo(header, 8);
		BitConverter.GetBytes((short)(height - 1)).CopyTo(header, 10);

		header[65] = 1;

		BitConverter.GetBytes((short)bytesPerLine).CopyTo(header, 66);
		BitConverter.GetBytes((short)1).CopyTo(header, 68);

		file.AddRange(header);

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < bytesPerLine; x++)
			{
				byte value = x < width ? indices[(y * width) + x] : (byte)0;

				if (value >= 0xC0)
					file.Add(0xC1);

				file.Add(value);
			}
		}

		file.Add(0x0C);

		for (int i = 0; i < 256; i++)
			file.AddRange(i < palette.Length ? [palette[i].R, palette[i].G, palette[i].B] : new byte[] { 0, 0, 0 });

		return [.. file];
	}

	private static Bitmap ToBitmap(RasterImage image)
	{
		var bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int y = 0; y < image.Height; y++)
		{
			for (int x = 0; x < image.Width; x++)
			{
				int index = (y * image.Width + x) * 4;

				bitmap.SetPixel(x, y, Color.FromArgb(pixels[index + 3], pixels[index], pixels[index + 1], pixels[index + 2]));
			}
		}

		return bitmap;
	}
}
