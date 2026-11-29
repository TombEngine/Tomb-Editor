using Nickelony.Toolkit.NativeIcons;
using System;
using System.Buffers.Binary;
using System.IO;

namespace TombIDE.Core.Game;

/// <summary>
/// A small decoder of PCX files, which no library reads (plan step 8.2b). It reads the two forms that the games' pictures have: 8 bits with the 256 colour palette at the end of the file, and
/// 24 bits in three planes, both run-length coded. Anything else (1, 2 and 4 bit pictures, four planes, a file with no palette) is refused as data that is not a picture the page reads.
/// </summary>
internal static class PcxDecoder
{
	private const int HeaderSize = 128;
	private const int PaletteSize = 768;

	/// <summary>
	/// Reads a PCX file.
	/// </summary>
	/// <param name="file">The content of the file.</param>
	/// <returns>The picture.</returns>
	/// <exception cref="InvalidDataException">The file is not a PCX file of the two forms, or it is cut short.</exception>
	public static DecodedImage Decode(ReadOnlySpan<byte> file)
	{
		if (file.Length < HeaderSize || file[0] != 0x0A || file[2] != 1)
			throw new InvalidDataException("The data is not a PCX file.");

		int bitsPerPixel = file[3];
		int width = BinaryPrimitives.ReadUInt16LittleEndian(file[8..]) - BinaryPrimitives.ReadUInt16LittleEndian(file[4..]) + 1;
		int height = BinaryPrimitives.ReadUInt16LittleEndian(file[10..]) - BinaryPrimitives.ReadUInt16LittleEndian(file[6..]) + 1;
		int planes = file[65];
		int bytesPerLine = BinaryPrimitives.ReadUInt16LittleEndian(file[66..]);

		if (bitsPerPixel != 8 || planes is not (1 or 3))
			throw new InvalidDataException("Only the 8-bit and the 24-bit PCX files are read.");

		if (width <= 0 || height <= 0 || (long)width * height > ImageDecoder.MaxPixels || bytesPerLine < width || bytesPerLine % 2 != 0)
			throw new InvalidDataException("The PCX file has a size that cannot be read.");

		int lineLength = checked(bytesPerLine * planes);
		byte[] scanlines = new byte[checked(lineLength * height)];
		int position = HeaderSize;

		// The run-length code: a byte of 0xC0 and above says that the byte after it is repeated by the low six bits; any other byte is itself.
		for (int index = 0; index < scanlines.Length;)
		{
			if (position >= file.Length)
				throw new InvalidDataException("The PCX file is cut short.");

			byte value = file[position++];
			int count = 1;

			if ((value & 0xC0) == 0xC0)
			{
				count = value & 0x3F;

				if (position >= file.Length)
					throw new InvalidDataException("The PCX file is cut short.");

				value = file[position++];
			}

			if (index + count > scanlines.Length)
				throw new InvalidDataException("A run of the PCX file is longer than its picture.");

			scanlines.AsSpan(index, count).Fill(value);

			index += count;
		}

		byte[] pixels = new byte[checked(width * height * 4)];

		if (planes == 1)
			FillFromPalette(file, position, scanlines, bytesPerLine, width, height, pixels);
		else
			FillFromPlanes(scanlines, bytesPerLine, width, height, pixels);

		return new DecodedImage(new RasterImage(width, height, pixels), ImageFileFormat.Pcx, planes == 1 ? 8 : 24, FileHasAlpha: false);
	}

	// The palette is the last 769 bytes of the file: the marker 0x0C and 256 colours of three bytes.
	private static void FillFromPalette(ReadOnlySpan<byte> file, int dataEnd, byte[] scanlines, int bytesPerLine, int width, int height, byte[] pixels)
	{
		int paletteStart = file.Length - PaletteSize;

		if (paletteStart - 1 < dataEnd || file[paletteStart - 1] != 0x0C)
			throw new InvalidDataException("The PCX file has no palette of 256 colours.");

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int colour = paletteStart + (scanlines[(y * bytesPerLine) + x] * 3);
				int target = ((y * width) + x) * 4;

				pixels[target] = file[colour];
				pixels[target + 1] = file[colour + 1];
				pixels[target + 2] = file[colour + 2];
				pixels[target + 3] = 255;
			}
		}
	}

	// A line holds the red of the whole row, then its green, then its blue.
	private static void FillFromPlanes(byte[] scanlines, int bytesPerLine, int width, int height, byte[] pixels)
	{
		for (int y = 0; y < height; y++)
		{
			int line = y * bytesPerLine * 3;

			for (int x = 0; x < width; x++)
			{
				int target = ((y * width) + x) * 4;

				pixels[target] = scanlines[line + x];
				pixels[target + 1] = scanlines[line + bytesPerLine + x];
				pixels[target + 2] = scanlines[line + (bytesPerLine * 2) + x];
				pixels[target + 3] = 255;
			}
		}
	}
}
