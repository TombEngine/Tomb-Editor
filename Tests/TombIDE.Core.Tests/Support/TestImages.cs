using FreeImageAPI;
using Nickelony.Toolkit.NativeIcons;
using System.Drawing;
using System.Drawing.Imaging;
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

	/// <summary>A picture of one colour.</summary>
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

	/// <summary>A lossless WEBP file, made by FreeImage.</summary>
	public static byte[] Webp(RasterImage image)
	{
		using Bitmap bitmap = ToBitmap(image);
		using var freeImage = new FreeImageBitmap(bitmap);
		using var stream = new MemoryStream();

		freeImage.Save(stream, FREE_IMAGE_FORMAT.FIF_WEBP, FREE_IMAGE_SAVE_FLAGS.WEBP_LOSSLESS);

		return stream.ToArray();
	}

	/// <summary>A 24-bit PCX file (three planes, run-length coded), written here because FreeImage reads the type and does not write it.</summary>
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
