using System.Buffers.Binary;
using TombLib.Utils;

namespace TombLib.Data.Tests.Imaging;

/// <summary>The files that <see cref="ImageC.SaveToFile"/> writes and refuses without the native encoder that TombLib adds.</summary>
[TestClass]
public class ImageEncodersTests
{
    [TestMethod]
    public void ABitmapHas24BitsPerPixelAndKeepsTheColorsUnderATransparentAlpha()
    {
        ImageC image = ImageC.CreateNew(3, 2);
        image.SetPixel(0, 0, 10, 20, 30, 0);
        image.SetPixel(2, 1, 40, 50, 60, 128);

        byte[] file = Save(image, "picture.bmp");
        ImageC loaded = ImageC.DecodeTexture(new MemoryStream(file));

        Assert.AreEqual(24, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(28)));
        Assert.AreEqual(new ColorC(10, 20, 30), loaded.GetPixel(0, 0));
        Assert.AreEqual(new ColorC(40, 50, 60), loaded.GetPixel(2, 1));
    }

    // The JPEG encoder comes with TombLib, which this library does not use.
    [TestMethod]
    [DataRow("picture.gif")]
    [DataRow("PICTURE.GIF")]
    [DataRow("picture.tga")]
    [DataRow("picture.dds")]
    [DataRow("picture.pcx")]
    [DataRow("picture.tif")]
    [DataRow("picture.tiff")]
    [DataRow("picture.webp")]
    [DataRow("picture.jpg")]
    public void AFormatWithoutAnEncoderIsRefusedAndLeavesTheFileAlone(string fileName)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(directory.FullName, fileName);
            File.WriteAllText(path, "kept");

            var exception = Assert.ThrowsException<NotSupportedException>(() => ImageC.Black.SaveToFile(path));

            StringAssert.Contains(exception.Message, Path.GetExtension(fileName));
            Assert.AreEqual("kept", File.ReadAllText(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow("picture.png")]
    [DataRow("picture")]
    [DataRow("picture.texture")]
    public void PngIsWrittenForItsOwnNameAndForNamesOfNoImageFormat(string fileName)
        => Assert.IsTrue(Save(ImageC.Black, fileName).AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));

    private static byte[] Save(ImageC image, string fileName)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(directory.FullName, fileName);
            image.SaveToFile(path);

            return File.ReadAllBytes(path);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
