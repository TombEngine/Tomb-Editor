using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The pictures that SkiaSharp does not read (plan step 8.2b): PCX with a decoder of our own, TGA with Pfim (the library of Tomb Editor), and what a damaged WEBP, JPEG or bitmap does.
/// </summary>
[TestClass]
public class ImageDecodingFormatTests
{
	private static readonly ImageDecoder s_decoder = new();

	[TestMethod]
	public void A24BitPcxKeepsItsPixels()
	{
		var source = TestImages.Gradient(33, 9, blue: 230);

		DecodedImage decoded = s_decoder.Decode(TestImages.Pcx(source));

		Assert.AreEqual(ImageFileFormat.Pcx, decoded.Format);
		Assert.AreEqual(24, decoded.BitsPerPixel);
		Assert.IsFalse(decoded.FileHasAlpha);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray(), "The run-length code and the odd width are handled.");
	}

	[TestMethod]
	public void An8BitPcxIsReadThroughItsPalette()
	{
		(byte, byte, byte)[] palette = [(10, 20, 30), (200, 100, 50), (0, 255, 0)];
		byte[] indices = [0, 1, 2, 2, 1, 0, 1, 1, 0];

		DecodedImage decoded = s_decoder.Decode(TestImages.Pcx8(3, 3, indices, palette));

		Assert.AreEqual(ImageFileFormat.Pcx, decoded.Format);
		Assert.AreEqual(8, decoded.BitsPerPixel);
		Assert.AreEqual(3, decoded.Width);
		Assert.AreEqual(((byte)10, (byte)20, (byte)30, (byte)255), TestImages.Pixel(decoded.Pixels, 0, 0));
		Assert.AreEqual(((byte)0, (byte)255, (byte)0, (byte)255), TestImages.Pixel(decoded.Pixels, 2, 0));
		Assert.AreEqual(((byte)200, (byte)100, (byte)50, (byte)255), TestImages.Pixel(decoded.Pixels, 1, 2));
	}

	[TestMethod]
	public void APcxThatIsCutShortOrOfAnotherFormIsInvalidData()
	{
		byte[] full = TestImages.Pcx(TestImages.Gradient(20, 10));
		byte[] eight = TestImages.Pcx8(4, 2, [0, 1, 0, 1, 1, 0, 1, 0], [(1, 2, 3), (4, 5, 6)]);

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(full[..(full.Length / 2)]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(full[..100]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(eight[..^300]), "The palette is gone.");

		byte[] oneBit = [.. full];

		oneBit[3] = 1;

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(oneBit), "Only 8 and 24 bits are read.");

		byte[] fourPlanes = [.. full];

		fourPlanes[65] = 4;

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(fourPlanes));

	}

	[TestMethod]
	public void ARunThatReachesPastTheLastScanlineIsCutAtItWhereTheDecoderOfTheHostRefusedTheFile()
	{
		byte[] full = TestImages.Pcx(TestImages.Gradient(20, 10));
		byte[] hugeRun = [.. full[..128], 0xFF, 0x55, .. Enumerable.Repeat((byte)0xFF, 600)];

		DecodedImage clipped = s_decoder.Decode(hugeRun);

		Assert.AreEqual(20, clipped.Pixels.Width);
		Assert.AreEqual(10, clipped.Pixels.Height);
	}

	[TestMethod]
	[DataRow(24, false, false)]
	[DataRow(24, true, false)]
	[DataRow(24, false, true)]
	[DataRow(24, true, true)]
	[DataRow(32, false, false)]
	[DataRow(32, true, true)]
	public void ATgaOfEitherOriginAndEitherCodingKeepsItsPixels(int depth, bool rle, bool topLeft)
	{
		var source = TestImages.With(TestImages.Gradient(40, 25, alpha: depth == 32 ? (byte)180 : (byte)255, blue: 77), 3, 4, 9, 9, 9, depth == 32 ? (byte)40 : (byte)255);

		DecodedImage decoded = s_decoder.Decode(TestImages.Tga(source, depth, rle, topLeft));

		Assert.AreEqual(ImageFileFormat.Targa, decoded.Format);
		Assert.AreEqual(".tga", decoded.Extension);
		Assert.AreEqual(depth, decoded.BitsPerPixel);
		Assert.AreEqual(depth == 32, decoded.FileHasAlpha);
		Assert.AreEqual(40, decoded.Width);
		CollectionAssert.AreEqual(source.Pixels.ToArray(), decoded.Pixels.Pixels.ToArray(), "The rows come the right way up whatever the origin bit says.");
	}

	[TestMethod]
	public void A32BitTgaWithNoAlphaBitsIsOpaque()
	{
		var source = TestImages.Gradient(8, 8, alpha: 0);

		DecodedImage decoded = s_decoder.Decode(TestImages.Tga(source, 32, withAlphaBits: false));

		Assert.IsFalse(decoded.FileHasAlpha);
		Assert.AreEqual((byte)255, TestImages.Pixel(decoded.Pixels, 2, 2).A, "The fourth byte means nothing then.");
	}

	[TestMethod]
	public void AColourMappedTgaIsReadThroughItsMapOrRefusedCleanly()
	{
		(byte, byte, byte)[] map = [(255, 0, 0), (0, 255, 0), (0, 0, 255)];

		DecodedImage decoded = s_decoder.Decode(TestImages.TgaColorMapped(3, 2, [0, 1, 2, 2, 1, 0], map));

		Assert.AreEqual(ImageFileFormat.Targa, decoded.Format);
		Assert.AreEqual(((byte)255, (byte)0, (byte)0, (byte)255), TestImages.Pixel(decoded.Pixels, 0, 0));
		Assert.AreEqual(((byte)0, (byte)0, (byte)255, (byte)255), TestImages.Pixel(decoded.Pixels, 2, 0));
		Assert.AreEqual(((byte)255, (byte)0, (byte)0, (byte)255), TestImages.Pixel(decoded.Pixels, 2, 1));
	}

	[TestMethod]
	public void ATgaThatIsCutShortIsInvalidData()
	{
		byte[] plain = TestImages.Tga(TestImages.Gradient(30, 30));
		byte[] coded = TestImages.Tga(TestImages.Gradient(30, 30), rle: true);

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(plain[..(plain.Length / 2)]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(coded[..(coded.Length / 2)]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(plain[..20]));
	}

	[TestMethod]
	public void ADamagedWebpJpegOrBitmapFailsCleanly()
	{
		byte[] webp = TestImages.Webp(TestImages.Gradient(64, 64));
		byte[] jpeg = TestImages.Jpeg(TestImages.Gradient(64, 64));
		byte[] damagedWebp = [.. webp[..30], .. Enumerable.Repeat((byte)0xAB, 20)];
		byte[] damagedJpeg = [.. jpeg[..20], .. Enumerable.Repeat((byte)0x00, 50)];

		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(webp[..(webp.Length / 2)]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(damagedWebp));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(damagedJpeg));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(jpeg[..30]));
		Assert.ThrowsException<InvalidDataException>(() => s_decoder.Decode(TestImages.Bitmap24(TestImages.Gradient(20, 20))[..60]));
	}
}
