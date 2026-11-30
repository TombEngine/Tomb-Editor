using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Png;
using System;
using System.Buffers.Binary;

namespace TombIDE.Core.Game;

/// <summary>
/// Writes the picture files that the Game page makes: a PNG, and the 24-bit bitmap of the classic engines. It never writes a WEBP or a JPEG: those are copied as they are or replaced by a
/// PNG (plan step 8.2b, decision Q4).
/// </summary>
public static class ImageEncoder
{
	private const int BitmapFileHeaderSize = 14;
	private const int BitmapInfoHeaderSize = 40;

	/// <summary>
	/// Writes a PNG file.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <returns>The content of the file.</returns>
	public static byte[] EncodePng(RasterImage image)
		=> PngCodec.Encode(image);

	/// <summary>
	/// Writes a 24-bit bitmap file with the rows from the bottom up. A transparent pixel is mixed with black, which is what a bitmap without alpha shows of it on the black of a game's
	/// screen.
	/// </summary>
	/// <param name="image">The picture.</param>
	/// <returns>The content of the file.</returns>
	public static byte[] EncodeBitmap24(RasterImage image)
	{
		int width = image.Width;
		int height = image.Height;
		int stride = (width * 3 + 3) & ~3;
		int imageSize = checked(stride * height);
		byte[] file = new byte[checked(BitmapFileHeaderSize + BitmapInfoHeaderSize + imageSize)];

		file[0] = (byte)'B';
		file[1] = (byte)'M';

		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), BitmapFileHeaderSize + BitmapInfoHeaderSize);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), BitmapInfoHeaderSize);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), width);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), height);
		BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(26), 1);
		BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(28), 24);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(34), imageSize);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(38), 2835);
		BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(42), 2835);

		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int y = 0; y < height; y++)
		{
			int target = BitmapFileHeaderSize + BitmapInfoHeaderSize + (height - 1 - y) * stride;
			int source = y * width * 4;

			for (int x = 0; x < width; x++)
			{
				int alpha = pixels[source + 3];

				file[target] = Mix(pixels[source + 2], alpha);
				file[target + 1] = Mix(pixels[source + 1], alpha);
				file[target + 2] = Mix(pixels[source], alpha);

				source += 4;
				target += 3;
			}
		}

		return file;
	}

	private static byte Mix(byte colour, int alpha)
		=> alpha == 255 ? colour : (byte)((colour * alpha + 127) / 255);
}
