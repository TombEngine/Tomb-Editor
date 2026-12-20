using TombLib.Utils;

namespace TombLib.Tests.Utils;

[TestClass]
public sealed class ImageCTests
{
    [TestMethod]
    [DataRow(".png", "89504E47")]
    [DataRow(".bmp", "424D")]
    [DataRow(".dib", "424D")]
    [DataRow(".jpg", "FFD8")]
    [DataRow(".jfif", "FFD8")]
    [DataRow(".gif", "474946")]
    public void ExportedTexturesKeepFormatDimensionsAndChannelOrder(string extension, string signature)
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var path = Path.Combine(directory.FullName, "texture" + extension);
            var source = ImageC.CreateNew(32, 16);

            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                    source.SetPixel(x, y, 210, 80, 35);
            }

            source.SaveToFile(path);
            var bytes = File.ReadAllBytes(path);
            Assert.IsTrue(bytes.AsSpan().StartsWith(Convert.FromHexString(signature)));
            var loaded = ImageC.FromFile(path);
            Assert.AreEqual(source.Width, loaded.Width);
            Assert.AreEqual(source.Height, loaded.Height);
            var pixel = loaded.GetPixel(10, 4);
            Assert.AreEqual(210.0, pixel.R, 4.0);
            Assert.AreEqual(80.0, pixel.G, 4.0);
            Assert.AreEqual(35.0, pixel.B, 4.0);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [TestMethod]
    public void AtlasDownsamplingPreservesAlphaAndLeavesTheOriginalTextureIntact()
    {
        var source = ImageC.CreateNew(2, 1);
        source.SetPixel(0, 0, 255, 0, 0);
        source.SetPixel(1, 0, 0, 0, 255, 0);
        var original = source.ToByteArray().ToArray();
        var result = ImageC.Resize(source, 1, 1);
        var pixel = result.GetPixel(0, 0);

        Assert.AreEqual(255, (int)pixel.R);
        Assert.AreEqual(0, (int)pixel.B);
        Assert.AreEqual(127.5, pixel.A, 0.5);
        CollectionAssert.AreEqual(original, source.ToByteArray());
    }
}
