using Nickelony.Toolkit.NativeIcons;
using System;
using System.Buffers.Binary;
using System.IO;

namespace TombIDE.Core.Game;

/// <summary>
/// Reads TGA files with Pfim, the library that Tomb Editor reads them with (plan step 8.2b), so a file that loads in the level editor loads here. A TGA file has no magic number at its
/// start, so it is told by its header, as the level editor does; a picture that Pfim cannot read, or a pixel format that is not one of the ones below, is refused like any other data that is not
/// a picture.
/// </summary>
internal static class TgaDecoder
{
	private const int HeaderSize = 18;

	// The signature that the footer of a version 2 file ends with (the last 18 bytes of the file).
	private static readonly byte[] s_footerSignature = "TRUEVISION-XFILE.\0"u8.ToArray();

	/// <summary>
	/// Tells whether data is a TGA file: by the footer of the second version of the format, or by a header that makes sense (the checks of the level editor, which are those of the FreeType
	/// loader of TGA): a colour map that is none or one, an image type of 1, 2, 3, 9, 10 or 11, a size above zero and a depth of 8, 16, 24 or 32 bits.
	/// </summary>
	/// <param name="file">The content of the file, or its beginning.</param>
	/// <returns><see langword="true"/> when the data looks like a TGA file.</returns>
	public static bool LooksLikeTga(ReadOnlySpan<byte> file)
	{
		if (file.Length >= HeaderSize + s_footerSignature.Length && file[^s_footerSignature.Length..].SequenceEqual(s_footerSignature))
			return true;

		if (file.Length < HeaderSize)
			return false;

		byte colorMapType = file[1];
		byte imageType = file[2];
		ushort colorMapFirstEntry = BinaryPrimitives.ReadUInt16LittleEndian(file[3..]);
		ushort colorMapLength = BinaryPrimitives.ReadUInt16LittleEndian(file[5..]);
		byte colorMapSize = file[7];
		ushort width = BinaryPrimitives.ReadUInt16LittleEndian(file[12..]);
		ushort height = BinaryPrimitives.ReadUInt16LittleEndian(file[14..]);
		byte pixelDepth = file[16];

		if (colorMapType > 1)
			return false;

		if (colorMapType == 1 && (colorMapFirstEntry >= colorMapLength || colorMapSize == 0 || colorMapSize > 32))
			return false;

		return width != 0 && height != 0 && imageType is 1 or 2 or 3 or 9 or 10 or 11 && pixelDepth is 8 or 16 or 24 or 32;
	}

	/// <summary>
	/// Reads a TGA file.
	/// </summary>
	/// <param name="file">The content of the file.</param>
	/// <returns>The picture.</returns>
	/// <exception cref="InvalidDataException">The file cannot be read: it is cut short or damaged, or Pfim returns a pixel format that the page does not convert.</exception>
	public static DecodedImage Decode(ReadOnlySpan<byte> file)
	{
		if (file.Length < HeaderSize)
			throw new InvalidDataException("The data is not a TGA file.");

		int width = BinaryPrimitives.ReadUInt16LittleEndian(file[12..]);
		int height = BinaryPrimitives.ReadUInt16LittleEndian(file[14..]);
		int depth = file[16];

		// The low four bits of the descriptor say how many bits of a pixel are alpha: a 32-bit file with none has a fourth byte that means nothing.
		bool hasAlpha = depth == 32 && (file[17] & 0x0F) != 0;

		if ((long)width * height > ImageDecoder.MaxPixels)
			throw new InvalidDataException("The picture is too large.");

		// Pfim reads what is there of a file that is cut short and gives the rest as black, so the length is checked first.
		if (!HasAllPixels(file, width, height, depth))
			throw new InvalidDataException("The TGA file is cut short.");

		try
		{
			using var stream = new MemoryStream(file.ToArray(), writable: false);
			using Pfim.IImage image = Pfim.Targa.Create(stream, new Pfim.PfimConfig());

			return new DecodedImage(new RasterImage(image.Width, image.Height, ToRgba(image, hasAlpha)), ImageFileFormat.Targa, depth, hasAlpha);
		}
		catch (Exception exception) when (exception is not (InvalidDataException or OutOfMemoryException))
		{
			// Pfim reports a file that is cut short or damaged with whatever exception its reader happens to raise.
			throw new InvalidDataException("The TGA file cannot be read.", exception);
		}
	}

	// Walks the data of the picture, past the identification field and the colour map, and tells whether it holds every pixel: the size of an uncompressed picture, the packets of a run-length
	// coded one (this reads the lengths of the packets and nothing else).
	private static bool HasAllPixels(ReadOnlySpan<byte> file, int width, int height, int depth)
	{
		int bytesPerPixel = (depth + 7) / 8;
		long position = HeaderSize + file[0];

		if (file[1] == 1)
			position += (long)BinaryPrimitives.ReadUInt16LittleEndian(file[5..]) * ((file[7] + 7) / 8);

		long pixels = (long)width * height;

		if (file[2] < 9)
			return position + (pixels * bytesPerPixel) <= file.Length;

		long found = 0;

		while (found < pixels)
		{
			if (position >= file.Length)
				return false;

			int packet = file[(int)position++];
			int count = (packet & 0x7F) + 1;

			position += (packet & 0x80) != 0 ? bytesPerPixel : (long)count * bytesPerPixel;
			found += count;
		}

		return position <= file.Length;
	}

	// Pfim gives the pixels as blue, green, red and alpha bytes, with the rows from the top whatever the origin of the file was.
	private static byte[] ToRgba(Pfim.IImage image, bool hasAlpha)
	{
		int width = image.Width;
		int height = image.Height;
		byte[] data = image.Data;
		int stride = image.Stride;
		byte[] pixels = new byte[checked(width * height * 4)];

		for (int y = 0; y < height; y++)
		{
			int source = y * stride;
			int target = y * width * 4;

			for (int x = 0; x < width; x++, target += 4)
			{
				switch (image.Format)
				{
					case Pfim.ImageFormat.Rgba32:
						pixels[target] = data[source + 2];
						pixels[target + 1] = data[source + 1];
						pixels[target + 2] = data[source];
						pixels[target + 3] = hasAlpha ? data[source + 3] : (byte)255;
						source += 4;
						break;

					case Pfim.ImageFormat.Rgb24:
						pixels[target] = data[source + 2];
						pixels[target + 1] = data[source + 1];
						pixels[target + 2] = data[source];
						pixels[target + 3] = 255;
						source += 3;
						break;

					case Pfim.ImageFormat.Rgb8:
						pixels[target] = pixels[target + 1] = pixels[target + 2] = data[source];
						pixels[target + 3] = 255;
						source += 1;
						break;

					case Pfim.ImageFormat.R5g5b5:
					case Pfim.ImageFormat.R5g6b5:
						WriteFrom16Bits(pixels, target, BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(source)), image.Format == Pfim.ImageFormat.R5g6b5);
						source += 2;
						break;

					default:
						throw new InvalidDataException("The pixel format " + image.Format + " of a TGA file is not read.");
				}
			}
		}

		return pixels;
	}

	private static void WriteFrom16Bits(byte[] pixels, int target, ushort value, bool greenHasSixBits)
	{
		int red = (value >> (greenHasSixBits ? 11 : 10)) & 0x1F;
		int green = greenHasSixBits ? (value >> 5) & 0x3F : (value >> 5) & 0x1F;
		int blue = value & 0x1F;

		pixels[target] = (byte)((red << 3) | (red >> 2));
		pixels[target + 1] = greenHasSixBits ? (byte)((green << 2) | (green >> 4)) : (byte)((green << 3) | (green >> 2));
		pixels[target + 2] = (byte)((blue << 3) | (blue >> 2));
		pixels[target + 3] = 255;
	}
}
