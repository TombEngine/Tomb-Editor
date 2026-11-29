using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The logo file of the classic engines, <c>data/uklogo.pak</c> (plan step 8.2b, ported from the old page): the size of the raw picture as a 32-bit number, then the raw picture
/// compressed with zlib.
/// </summary>
[TestClass]
public class UkLogoPakTests
{
	[TestMethod]
	public void AFileOfTheBundledTemplatesIsReadAndWrittenBackToTheSameLogo()
	{
		byte[] pak = File.ReadAllBytes(Path.Combine(RepositoryResources.TemplatesDirectory, "Defaults", "TR4 Resources", "uklogo.pak"));

		byte[] raw = UkLogoPak.Unpack(pak);

		Assert.AreEqual(UkLogoPak.RawSize, raw.Length);
		CollectionAssert.AreEqual(new byte[] { 0x00, 0x00, 0x06, 0x00 }, pak[..4], "The old page wrote the same four bytes: the raw size, 393216.");
		CollectionAssert.AreEqual(raw, UkLogoPak.Unpack(UkLogoPak.Pack(raw)));
		CollectionAssert.AreEqual(pak[..4], UkLogoPak.Pack(raw)[..4]);
	}

	[TestMethod]
	public void TheLogoOfThePackageHasSomethingToDraw()
	{
		byte[] raw = UkLogoPak.Unpack(File.ReadAllBytes(Path.Combine(RepositoryResources.TemplatesDirectory, "Defaults", "TR4 Resources", "uklogo.pak")));

		Assert.IsFalse(UkLogoPak.IsBlank(raw));
		Assert.IsTrue(ImageInspector.Inspect(new DecodedImage(UkLogoPak.RawToPixels(raw), ImageFileFormat.Other, 24, false)).Alpha.Transparent > 0, "Black around it is the colour that is not drawn.");
	}

	[TestMethod]
	public void TheBlankIsBlackEverywhere()
	{
		byte[] blank = UkLogoPak.Blank();

		Assert.AreEqual(512 * 256 * 3, blank.Length);
		Assert.IsTrue(UkLogoPak.IsBlank(blank));
		Assert.IsTrue(UkLogoPak.IsBlank(UkLogoPak.Unpack(UkLogoPak.Pack(blank))));
		Assert.AreEqual(0, ImageInspector.Inspect(new DecodedImage(UkLogoPak.RawToPixels(blank), ImageFileFormat.Other, 24, false)).Alpha.Opaque);
	}

	[TestMethod]
	public void TransparentPixelsAreBlackAndOpaqueBlackIsNearlyBlackSoThatItIsDrawn()
	{
		RasterImage image = TestImages.Solid(512, 256, 0, 0, 0, 0);

		image = TestImages.With(image, 1, 0, 0, 0, 0, 255);
		image = TestImages.With(image, 2, 0, 10, 20, 30, 255);

		byte[] raw = UkLogoPak.PixelsToRaw(image);

		CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 1, 1, 1, 10, 20, 30 }, raw[..9]);

		RasterImage back = UkLogoPak.RawToPixels(raw);

		Assert.AreEqual(0, TestImages.Pixel(back, 0, 0).A);
		Assert.AreEqual((byte)255, TestImages.Pixel(back, 1, 0).A);
		Assert.AreEqual((byte)30, TestImages.Pixel(back, 2, 0).B);
	}

	[TestMethod]
	public void WhatIsNoLogoFileIsInvalidData()
	{
		Assert.ThrowsException<InvalidDataException>(() => UkLogoPak.Unpack([1, 2, 3]));
		Assert.ThrowsException<InvalidDataException>(() => UkLogoPak.Unpack([0, 0, 6, 0, 9, 9, 9, 9, 9]));

		// A pak of a picture of another size.
		byte[] small = UkLogoPak.Pack(UkLogoPak.Blank());
		byte[] smallRaw = TombLib.Utils.ZLib.CompressData(new byte[300]);

		Assert.ThrowsException<InvalidDataException>(() => UkLogoPak.Unpack([.. small[..4], .. smallRaw]));
		Assert.ThrowsException<ArgumentException>(() => UkLogoPak.Pack(new byte[10]));
		Assert.ThrowsException<InvalidOperationException>(() => UkLogoPak.PixelsToRaw(TestImages.Solid(10, 10, 1, 1, 1)));
	}
}
