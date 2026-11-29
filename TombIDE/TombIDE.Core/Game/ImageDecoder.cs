using FreeImageAPI;
using Nickelony.Toolkit.NativeIcons;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;

namespace TombIDE.Core.Game;

/// <summary>
/// Reads a picture file into pixels.
/// </summary>
public interface IImageDecoder
{
	/// <summary>
	/// Reads a picture.
	/// </summary>
	/// <param name="data">The content of the file.</param>
	/// <returns>The picture.</returns>
	/// <exception cref="InvalidDataException">The data is not a picture that can be read, or the picture is larger than the page handles.</exception>
	DecodedImage Decode(ReadOnlyMemory<byte> data);
}

/// <summary>
/// Reads the picture types of the games: PNG with the managed decoder of the Toolkit, and the others (BMP, JPEG, WEBP, PCX, and what else the library knows) with FreeImage, which has
/// decoded WEBP since version 3.18 and is already shipped with the IDE (plan step 8.2b). Nothing here encodes WEBP.
/// </summary>
public sealed class ImageDecoder : IImageDecoder
{
	/// <summary>The most pixels that a picture may have, which is more than any picture a game can use (a square of 16384 pixels).</summary>
	public const long MaxPixels = 16384L * 16384L;

	private static readonly byte[] s_pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>
	/// Tells the type of a picture file from its first bytes.
	/// </summary>
	/// <param name="data">The content of the file, or its beginning.</param>
	/// <returns>The type, or <see cref="ImageFileFormat.Other"/> when the bytes are none of the known ones.</returns>
	public static ImageFileFormat Sniff(ReadOnlySpan<byte> data)
	{
		if (data.StartsWith(s_pngSignature))
			return ImageFileFormat.Png;

		if (data.Length >= 2 && data[0] == (byte)'B' && data[1] == (byte)'M')
			return ImageFileFormat.Bitmap;

		if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
			return ImageFileFormat.Jpeg;

		if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
			return ImageFileFormat.Webp;

		// A PCX file starts with the manufacturer byte 10, a version and the encoding byte 1 (run-length).
		if (data.Length >= 4 && data[0] == 0x0A && data[1] <= 5 && data[2] == 1)
			return ImageFileFormat.Pcx;

		return ImageFileFormat.Other;
	}

	/// <inheritdoc/>
	public DecodedImage Decode(ReadOnlyMemory<byte> data)
	{
		ImageFileFormat format = Sniff(data.Span);

		try
		{
			return format == ImageFileFormat.Png ? DecodePng(data) : DecodeWithFreeImage(data, format);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException or OverflowException or DllNotFoundException or BadImageFormatException)
		{
			throw new InvalidDataException("The data is not a picture that can be read.", exception);
		}
	}

	private static DecodedImage DecodePng(ReadOnlyMemory<byte> data)
	{
		ReadOnlySpan<byte> bytes = data.Span;

		// The header chunk follows the signature: length, "IHDR", width, height. The decoder reads the header too and refuses what it cannot hold.
		if (bytes.Length >= 24)
		{
			long area = (long)BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]) * BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]);

			if (area > MaxPixels)
				throw new InvalidDataException("The picture is too large.");
		}

		RasterImage pixels = PngCodec.Decode(bytes, (int)Math.Min(int.MaxValue, MaxPixels));

		return new DecodedImage(pixels, ImageFileFormat.Png, ReadPngDepth(bytes, out bool hasAlpha), hasAlpha);
	}

	// The depth and the transparency that a PNG file stores, from its header and the chunks that tell about transparency (a palette picture with a tRNS chunk has transparent colours).
	private static int ReadPngDepth(ReadOnlySpan<byte> png, out bool hasAlpha)
	{
		// The header chunk follows the signature: length, "IHDR", width, height, bit depth, colour type.
		int bitDepth = png.Length > 24 ? png[24] : 8;
		int colourType = png.Length > 25 ? png[25] : 6;
		int channels = colourType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };

		hasAlpha = colourType is 4 or 6 || (colourType != 3 && ContainsChunk(png, "tRNS")) || (colourType == 3 && ContainsChunk(png, "tRNS"));

		return bitDepth * channels;
	}

	private static bool ContainsChunk(ReadOnlySpan<byte> png, string type)
	{
		int position = 8;

		while (position + 12 <= png.Length)
		{
			uint length = BinaryPrimitives.ReadUInt32BigEndian(png[position..]);

			if (png.Slice(position + 4, 4).SequenceEqual(System.Text.Encoding.ASCII.GetBytes(type)))
				return true;

			long next = position + 12L + length;

			if (next > png.Length)
				return false;

			position = (int)next;
		}

		return false;
	}

	private static DecodedImage DecodeWithFreeImage(ReadOnlyMemory<byte> data, ImageFileFormat format)
	{
		using var stream = new MemoryStream(data.ToArray(), writable: false);

		FREE_IMAGE_FORMAT detected = FREE_IMAGE_FORMAT.FIF_UNKNOWN;
		FIBITMAP loaded = FreeImage.LoadFromStream(stream, FREE_IMAGE_LOAD_FLAGS.DEFAULT, ref detected);

		if (loaded.IsNull)
			throw new InvalidDataException("The data is not a picture that can be read.");

		FIBITMAP converted = default;

		try
		{
			if (FreeImage.GetImageType(loaded) != FREE_IMAGE_TYPE.FIT_BITMAP)
				throw new InvalidDataException("The picture has a pixel type that the page does not read.");

			int depth = (int)FreeImage.GetBPP(loaded);
			bool hasAlpha = FreeImage.IsTransparent(loaded);

			// A 32-bit bitmap that has no alpha mask stores an unused fourth byte, which is often zero: the picture is opaque.
			bool ignoreAlpha = format == ImageFileFormat.Bitmap && IsBitmapWithoutAlpha(data.Span);

			converted = FreeImage.ConvertTo32Bits(loaded);

			if (converted.IsNull)
				throw new InvalidDataException("The picture cannot be converted to 32 bits.");

			int width = (int)FreeImage.GetWidth(converted);
			int height = (int)FreeImage.GetHeight(converted);

			if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
				throw new InvalidDataException("The picture is too large.");

			byte[] pixels = CopyPixels(converted, width, height, ignoreAlpha);

			if (ignoreAlpha)
				hasAlpha = false;

			return new DecodedImage(new RasterImage(width, height, pixels), format, depth, hasAlpha);
		}
		finally
		{
			FreeImage.UnloadEx(ref loaded);

			if (!converted.IsNull && converted != loaded)
				FreeImage.UnloadEx(ref converted);
		}
	}

	// The 32 bits per pixel of a bitmap hold an alpha channel only when its header is one of the later ones (V4, V5) or says that it uses colour masks (BI_BITFIELDS) with an alpha mask.
	private static bool IsBitmapWithoutAlpha(ReadOnlySpan<byte> bitmap)
	{
		if (bitmap.Length < 34)
			return true;

		int headerSize = BinaryPrimitives.ReadInt32LittleEndian(bitmap[14..]);
		int bitCount = BinaryPrimitives.ReadUInt16LittleEndian(bitmap[28..]);
		int compression = BinaryPrimitives.ReadInt32LittleEndian(bitmap[30..]);

		if (bitCount != 32)
			return true;

		if (headerSize >= 108 && bitmap.Length >= 14 + 56)
			return BinaryPrimitives.ReadUInt32LittleEndian(bitmap[(14 + 52)..]) == 0;

		return compression == 0;
	}

	// FreeImage keeps the rows from the bottom up and the bytes of a pixel as blue, green, red, alpha.
	private static byte[] CopyPixels(FIBITMAP bitmap, int width, int height, bool ignoreAlpha)
	{
		byte[] result = new byte[checked(width * height * 4)];
		byte[] row = new byte[width * 4];

		for (int y = 0; y < height; y++)
		{
			IntPtr scanline = FreeImage.GetScanLine(bitmap, height - 1 - y);

			Marshal.Copy(scanline, row, 0, row.Length);

			int target = y * width * 4;

			for (int x = 0; x < width; x++)
			{
				int source = x * 4;

				result[target + source] = row[source + 2];
				result[target + source + 1] = row[source + 1];
				result[target + source + 2] = row[source];
				result[target + source + 3] = ignoreAlpha ? (byte)255 : row[source + 3];
			}
		}

		return result;
	}
}
