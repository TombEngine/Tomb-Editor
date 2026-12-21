using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Bmp;
using Nickelony.Toolkit.Imaging.Pcx;
using Nickelony.Toolkit.Imaging.Png;
using Nickelony.Toolkit.Imaging.Tga;
using SkiaSharp;
using System;
using System.Buffers.Binary;
using System.IO;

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
/// Reads the picture types of the games: PNG, BMP, PCX and TGA with the managed decoders of the Toolkit (the decoders that Tomb Editor reads them with, so a file that loads there loads
/// here), and JPEG and WEBP with SkiaSharp. Nothing here encodes WEBP, JPEG, TGA or PCX.
/// </summary>
public sealed class ImageDecoder : IImageDecoder
{
	/// <summary>The most pixels that a picture may have, which is more than any picture a game can use (a square of 16384 pixels).</summary>
	public const long MaxPixels = 16384L * 16384L;

	private static readonly byte[] s_pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	// The managed decoders read the header first and refuse a picture beyond the bound before they allocate a pixel.
	private static readonly ImageDecodeOptions s_decodeOptions = new() { MaxPixels = (int)Math.Min(int.MaxValue, MaxPixels) };

	/// <summary>
	/// Tells the type of a picture file from its first bytes. A TGA file has no magic number at its start: it is told by its header (see <see cref="TgaCodec.CanDecode"/>), which is a
	/// weaker test, so it is the last one made.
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

		return TgaCodec.CanDecode(data) ? ImageFileFormat.Targa : ImageFileFormat.Other;
	}

	/// <inheritdoc/>
	public DecodedImage Decode(ReadOnlyMemory<byte> data)
	{
		ImageFileFormat format = Sniff(data.Span);

		try
		{
			return format switch
			{
				ImageFileFormat.Png => DecodePng(data),
				ImageFileFormat.Bitmap => DecodeBitmap(data),
				ImageFileFormat.Jpeg or ImageFileFormat.Webp => DecodeWithSkia(data, format),
				ImageFileFormat.Pcx => DecodePcx(data),
				ImageFileFormat.Targa => DecodeTga(data),
				_ => throw new InvalidDataException("The data is not a picture that can be read.")
			};
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException or OverflowException or DllNotFoundException or BadImageFormatException)
		{
			throw new InvalidDataException("The data is not a picture that can be read.", exception);
		}
	}

	private static DecodedImage DecodePng(ReadOnlyMemory<byte> data)
	{
		ReadOnlySpan<byte> bytes = data.Span;
		ImageDecodeResult decoded = PngCodec.Decode(bytes, s_decodeOptions);
		RasterImage pixels = decoded.Image ?? throw new InvalidDataException(decoded.Message ?? "The PNG file cannot be read.");

		return new DecodedImage(pixels, ImageFileFormat.Png, ReadPngDepth(bytes, out bool hasAlpha), hasAlpha);
	}

	private static DecodedImage DecodeBitmap(ReadOnlyMemory<byte> data)
	{
		ReadOnlySpan<byte> bytes = data.Span;
		ImageDecodeResult decoded = BmpCodec.Decode(bytes, s_decodeOptions);
		RasterImage pixels = decoded.Image ?? throw new InvalidDataException(decoded.Message ?? "The bitmap cannot be read.");
		int depth = ReadBitmapDepth(bytes);

		// The 32 bits of a bitmap hold an alpha channel only when its header says so: the unused fourth byte of the older ones is often zero, and the picture is opaque.
		bool hasAlpha = depth == 32 && BitmapHasAlphaMask(bytes);

		return new DecodedImage(hasAlpha ? pixels : Opaque(pixels), ImageFileFormat.Bitmap, depth, hasAlpha);
	}

	private static DecodedImage DecodeTga(ReadOnlyMemory<byte> data)
	{
		ReadOnlySpan<byte> bytes = data.Span;
		ImageDecodeResult decoded = TgaCodec.Decode(bytes, s_decodeOptions);
		RasterImage pixels = decoded.Image ?? throw new InvalidDataException(decoded.Message ?? "The TGA file cannot be read.");

		// The header holds the image type at 2 and the depth at 16, and the low four bits of the descriptor at 17 say how many bits of a pixel are alpha. A 32-bit file, or a 16-bit
		// gray one, with none has a byte that means nothing, so the picture is opaque.
		int depth = bytes[16];
		bool hasAlpha = (bytes[17] & 0x0F) != 0 && (depth == 32 || (depth == 16 && bytes[2] is 3 or 11));

		return new DecodedImage(hasAlpha ? pixels : Opaque(pixels), ImageFileFormat.Targa, depth, hasAlpha);
	}

	private static DecodedImage DecodePcx(ReadOnlyMemory<byte> data)
	{
		ReadOnlySpan<byte> bytes = data.Span;
		ImageDecodeResult decoded = PcxCodec.Decode(bytes, s_decodeOptions);
		RasterImage pixels = decoded.Image ?? throw new InvalidDataException(decoded.Message ?? "The PCX file cannot be read.");

		// The two forms that the decoder reads have 8 bits in one plane (a palette) or in three (red, green and blue); the number of planes is the byte at 65 of the header.
		return new DecodedImage(pixels, ImageFileFormat.Pcx, bytes[65] == 1 ? 8 : 24, FileHasAlpha: false);
	}

	// The depth and the transparency that a PNG file stores, from its header and the chunks that tell about transparency (a palette picture with a tRNS chunk has transparent colors).
	private static int ReadPngDepth(ReadOnlySpan<byte> png, out bool hasAlpha)
	{
		// The header chunk follows the signature: length, "IHDR", width, height, bit depth, color type.
		int bitDepth = png.Length > 24 ? png[24] : 8;
		int colorType = png.Length > 25 ? png[25] : 6;
		int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };

		hasAlpha = colorType is 4 or 6 || ContainsChunk(png, "tRNS");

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

	private static DecodedImage DecodeWithSkia(ReadOnlyMemory<byte> data, ImageFileFormat format)
	{
		using var skData = SKData.CreateCopy(data.Span);
		using SKCodec codec = SKCodec.Create(skData) ?? throw new InvalidDataException("The data is not a picture that can be read.");

		SKImageInfo source = codec.Info;

		if (source.Width <= 0 || source.Height <= 0 || (long)source.Width * source.Height > MaxPixels)
			throw new InvalidDataException("The picture is too large.");

		// The pixels come as red, green, blue and alpha with straight alpha, which is what the rest of the page works with.
		var target = new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
		using var bitmap = new SKBitmap(target);

		if (codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
			throw new InvalidDataException("The picture is damaged or incomplete.");

		byte[] pixels = bitmap.GetPixelSpan().ToArray();
		bool hasAlpha = format != ImageFileFormat.Jpeg && source.AlphaType != SKAlphaType.Opaque;

		return new DecodedImage(new RasterImage(source.Width, source.Height, pixels), format, hasAlpha ? 32 : 24, hasAlpha);
	}

	private static int ReadBitmapDepth(ReadOnlySpan<byte> bitmap)
		=> bitmap.Length >= 30 ? BinaryPrimitives.ReadUInt16LittleEndian(bitmap[28..]) : 24;

	// The headers that have an alpha mask are the later ones (V4 and V5, 108 and 124 bytes): a bitmap with the color masks of BI_BITFIELDS and a mask for alpha.
	private static bool BitmapHasAlphaMask(ReadOnlySpan<byte> bitmap)
	{
		if (bitmap.Length < 14 + 4)
			return false;

		int headerSize = BinaryPrimitives.ReadInt32LittleEndian(bitmap[14..]);

		return headerSize >= 108 && bitmap.Length >= 14 + 56 && BinaryPrimitives.ReadUInt32LittleEndian(bitmap[(14 + 52)..]) != 0;
	}

	private static RasterImage Opaque(RasterImage image)
	{
		byte[] pixels = image.Pixels.ToArray();

		for (int i = 3; i < pixels.Length; i += 4)
			pixels[i] = 255;

		return new RasterImage(image.Width, image.Height, pixels);
	}
}
