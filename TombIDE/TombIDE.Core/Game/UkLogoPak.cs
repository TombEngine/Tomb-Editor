using Nickelony.Toolkit.NativeIcons;
using System;
using System.Buffers.Binary;
using System.IO;
using TombLib.Utils;

namespace TombIDE.Core.Game;

/// <summary>
/// The logo of the classic engines, <c>data/uklogo.pak</c> (plan step 8.2b, ported from the old Utilities page). The file is the size of the raw picture as a 32-bit number, then the
/// raw picture compressed with zlib. The raw picture is three bytes (red, green, blue) for each pixel of 512 by 256 pixels, row by row from the top; black (<c>#000000</c>) is the
/// colour that the game does not draw.
/// </summary>
public static class UkLogoPak
{
	/// <summary>The width of the picture in pixels.</summary>
	public const int Width = 512;

	/// <summary>The height of the picture in pixels.</summary>
	public const int Height = 256;

	/// <summary>The size of the raw picture in bytes.</summary>
	public const int RawSize = Width * Height * 3;

	/// <summary>
	/// Reads the raw picture out of the content of a pak file.
	/// </summary>
	/// <param name="pak">The content of the file.</param>
	/// <returns>The raw picture.</returns>
	/// <exception cref="InvalidDataException">The data is not a pak file of the logo.</exception>
	public static byte[] Unpack(ReadOnlySpan<byte> pak)
	{
		if (pak.Length < 5)
			throw new InvalidDataException("The pak file is too small.");

		byte[] raw;

		try
		{
			raw = ZLib.DecompressData(pak[4..].ToArray());
		}
		catch (InvalidDataException)
		{
			throw;
		}
		catch (Exception exception) when (exception is IOException or InvalidOperationException)
		{
			throw new InvalidDataException("The pak file cannot be decompressed.", exception);
		}

		if (raw.Length != RawSize)
			throw new InvalidDataException("The pak file holds a picture of another size than " + Width + " x " + Height + ".");

		return raw;
	}

	/// <summary>
	/// Makes the content of a pak file from a raw picture.
	/// </summary>
	/// <param name="raw">The raw picture.</param>
	/// <returns>The content of the file.</returns>
	/// <exception cref="ArgumentException">The raw picture is not the size of the logo.</exception>
	public static byte[] Pack(byte[] raw)
	{
		if (raw.Length != RawSize)
			throw new ArgumentException("The raw picture has to be " + Width + " x " + Height + " pixels.", nameof(raw));

		byte[] compressed = ZLib.CompressData(raw);
		byte[] pak = new byte[4 + compressed.Length];

		BinaryPrimitives.WriteInt32LittleEndian(pak, raw.Length);
		compressed.CopyTo(pak, 4);

		return pak;
	}

	/// <summary>
	/// Makes the raw picture of the logo that is all black: the game draws no logo.
	/// </summary>
	/// <returns>The raw picture.</returns>
	public static byte[] Blank()
		=> new byte[RawSize];

	/// <summary>
	/// Tells whether a raw picture is black everywhere.
	/// </summary>
	/// <param name="raw">The raw picture.</param>
	/// <returns><see langword="true"/> when the game draws nothing of it.</returns>
	public static bool IsBlank(ReadOnlySpan<byte> raw)
		=> raw.IndexOfAnyExcept((byte)0) < 0;

	/// <summary>
	/// Makes the raw picture from pixels: a transparent pixel is black, and an opaque pixel that is black is made <c>#010101</c>, which the game draws.
	/// </summary>
	/// <param name="image">The picture, of the size of the logo.</param>
	/// <returns>The raw picture.</returns>
	/// <exception cref="InvalidOperationException">The picture is not 512 by 256 pixels.</exception>
	public static byte[] PixelsToRaw(RasterImage image)
	{
		if (image.Width != Width || image.Height != Height)
			throw new InvalidOperationException("The logo has to be " + Width + " x " + Height + " pixels.");

		ReadOnlySpan<byte> pixels = image.Pixels.Span;
		byte[] raw = new byte[RawSize];

		for (int i = 0, target = 0; i < pixels.Length; i += 4, target += 3)
		{
			if (pixels[i + 3] == 0)
				continue;

			byte red = pixels[i];
			byte green = pixels[i + 1];
			byte blue = pixels[i + 2];

			if (red == 0 && green == 0 && blue == 0)
				red = green = blue = 1;

			raw[target] = red;
			raw[target + 1] = green;
			raw[target + 2] = blue;
		}

		return raw;
	}

	/// <summary>
	/// Makes pixels from a raw picture: black is transparent, as the game takes it.
	/// </summary>
	/// <param name="raw">The raw picture.</param>
	/// <returns>The picture.</returns>
	/// <exception cref="ArgumentException">The raw picture is not the size of the logo.</exception>
	public static RasterImage RawToPixels(ReadOnlySpan<byte> raw)
	{
		if (raw.Length != RawSize)
			throw new ArgumentException("The raw picture has to be " + Width + " x " + Height + " pixels.", nameof(raw));

		byte[] pixels = new byte[Width * Height * 4];

		for (int i = 0, target = 0; i < raw.Length; i += 3, target += 4)
		{
			byte red = raw[i];
			byte green = raw[i + 1];
			byte blue = raw[i + 2];

			pixels[target] = red;
			pixels[target + 1] = green;
			pixels[target + 2] = blue;
			pixels[target + 3] = red == 0 && green == 0 && blue == 0 ? (byte)0 : (byte)255;
		}

		return new RasterImage(Width, Height, pixels);
	}
}
