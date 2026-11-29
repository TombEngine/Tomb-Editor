using Nickelony.Toolkit.NativeIcons;
using System.IO.Compression;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// Reading and writing the picture files of the games (plan step 8.2b): PNG, bitmaps of several depths, JPEG, WEBP and PCX come in; a PNG or a 24-bit bitmap goes out, and nothing
/// writes a WEBP.
/// </summary>
[TestClass]
public class ImageDecodingTests
{
	private static readonly ImageDecoder s_decoder = new();

	[TestMethod]
	public void APngKeepsItsPixelsAndItsAlpha()
	{
		RasterImage source = TestImages.With(TestImages.Gradient(20, 10), 3, 4, 10, 20, 30, 128);

		DecodedImage decoded = s_decoder.Decode(TestImages.Png(source));

		Assert.AreEqual(ImageFileFormat.Png, decoded.Format);
		Assert.AreEqual(20, decoded.Width);
		Assert.AreEqual(10, decoded.Height);
		Assert.AreEqual((byte)10, TestImages.Pixel(decoded.Pixels, 3, 4).R);
		Assert.AreEqual((byte)128, TestImages.Pixel(decoded.Pixels, 3, 4).A);
		Assert.AreEqual(".png", decoded.Extension);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray());
	}

	[TestMethod]
	public void APngWithAlphaIsA32BitFileAndOneWithoutIsA24BitFile()
	{
		DecodedImage opaque = s_decoder.Decode(TestImages.Png(TestImages.Gradient(8, 8)));
		DecodedImage transparent = s_decoder.Decode(TestImages.Png(TestImages.With(TestImages.Gradient(8, 8), 0, 0, 0, 0, 0, 0)));

		Assert.AreEqual(24, opaque.BitsPerPixel);
		Assert.IsFalse(opaque.FileHasAlpha);
		Assert.AreEqual(32, transparent.BitsPerPixel);
		Assert.IsTrue(transparent.FileHasAlpha);
	}

	[TestMethod]
	public void A24BitBitmapIsReadAsItIsAndKeepsItsDepth()
	{
		RasterImage source = TestImages.Gradient(33, 17);

		DecodedImage decoded = s_decoder.Decode(ImageEncoder.EncodeBitmap24(source));

		Assert.AreEqual(ImageFileFormat.Bitmap, decoded.Format);
		Assert.AreEqual(24, decoded.BitsPerPixel);
		Assert.AreEqual(33, decoded.Width);
		Assert.AreEqual(17, decoded.Height);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray(), "The rows come back the right way up, and the padding of the rows is skipped.");
	}

	[TestMethod]
	public void A32BitBitmapWithoutAnAlphaChannelIsOpaque()
	{
		RasterImage source = TestImages.Gradient(16, 8);

		DecodedImage decoded = s_decoder.Decode(TestImages.Bitmap32WithoutAlpha(source));

		Assert.AreEqual(ImageFileFormat.Bitmap, decoded.Format);
		Assert.AreEqual(32, decoded.BitsPerPixel);
		Assert.IsFalse(decoded.FileHasAlpha);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray(), "The unused fourth byte, which is zero, is not read as transparency.");
	}

	[TestMethod]
	public void AJpegIsReadAsAnOpaquePicture()
	{
		DecodedImage decoded = s_decoder.Decode(TestImages.Jpeg(TestImages.Gradient(40, 30)));

		Assert.AreEqual(ImageFileFormat.Jpeg, decoded.Format);
		Assert.AreEqual(".jpg", decoded.Extension);
		Assert.AreEqual(40, decoded.Width);
		Assert.AreEqual(30, decoded.Height);
		Assert.AreEqual((byte)255, TestImages.Pixel(decoded.Pixels, 5, 5).A);
	}

	[TestMethod]
	public void AWebpIsReadByTheLibraryThatShipsWithTheIde()
	{
		RasterImage source = TestImages.Gradient(48, 27);

		DecodedImage decoded = s_decoder.Decode(TestImages.Webp(source));

		Assert.AreEqual(ImageFileFormat.Webp, decoded.Format);
		Assert.AreEqual(".webp", decoded.Extension);
		Assert.AreEqual(48, decoded.Width);
		Assert.AreEqual(27, decoded.Height);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray(), "A lossless WEBP reads back pixel for pixel.");
	}

	[TestMethod]
	public void AWebpOfAPackageOfTheIdeIsRead()
	{
		string archive = Path.Combine(RepositoryResources.TemplatesDirectory, "Presets", "TR2X.zip");

		using ZipArchive zip = ZipFile.OpenRead(archive);
		using Stream stream = zip.GetEntry("Engine/data/images/legal.webp")!.Open();
		using var memory = new MemoryStream();

		stream.CopyTo(memory);

		DecodedImage decoded = s_decoder.Decode(memory.ToArray());

		Assert.AreEqual(ImageFileFormat.Webp, decoded.Format);
		Assert.IsTrue(decoded.Width > 0 && decoded.Height > 0);
	}

	[TestMethod]
	public void APcxIsRead()
	{
		DecodedImage decoded = s_decoder.Decode(TestImages.Pcx(TestImages.Gradient(24, 12)));

		Assert.AreEqual(ImageFileFormat.Pcx, decoded.Format);
		Assert.AreEqual(24, decoded.Width);
		Assert.AreEqual(12, decoded.Height);
	}

	[TestMethod]
	public void TheTypeOfAFileIsToldByItsBytesAndNotByItsName()
	{
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(TestImages.Png(TestImages.Gradient(4, 4))));
		Assert.AreEqual(ImageFileFormat.Bitmap, ImageDecoder.Sniff(TestImages.Bitmap24(TestImages.Gradient(4, 4))));
		Assert.AreEqual(ImageFileFormat.Jpeg, ImageDecoder.Sniff(TestImages.Jpeg(TestImages.Gradient(8, 8))));
		Assert.AreEqual(ImageFileFormat.Webp, ImageDecoder.Sniff(TestImages.Webp(TestImages.Gradient(8, 8))));
		Assert.AreEqual(ImageFileFormat.Other, ImageDecoder.Sniff("hello"u8));
		Assert.AreEqual(ImageFileFormat.Other, ImageDecoder.Sniff([]));
	}

	[TestMethod]
	public void WhatIsNoPictureIsInvalidData()
	{
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode("this is not a picture"u8.ToArray()));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(Array.Empty<byte>()));

		byte[] truncated = TestImages.Png(TestImages.Gradient(30, 30))[..40];

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(truncated));
	}

	[TestMethod]
	public void ABitmapIsWrittenWithTheRowsPaddedAndTransparencyMixedWithBlack()
	{
		RasterImage image = TestImages.With(TestImages.Solid(3, 2, 200, 100, 50), 0, 0, 200, 100, 50, 128);

		byte[] file = ImageEncoder.EncodeBitmap24(image);

		Assert.AreEqual(14 + 40 + 12 * 2, file.Length, "Three pixels of three bytes are padded to twelve.");
		Assert.AreEqual((byte)'B', file[0]);
		Assert.AreEqual(24, BitConverter.ToInt16(file, 28));

		DecodedImage back = s_decoder.Decode(file);

		Assert.AreEqual((byte)100, TestImages.Pixel(back.Pixels, 0, 0).R, "A half-transparent pixel is half as bright on black.");
		Assert.AreEqual((byte)200, TestImages.Pixel(back.Pixels, 1, 0).R);
	}
}
