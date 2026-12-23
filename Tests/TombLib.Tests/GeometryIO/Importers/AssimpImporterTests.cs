using Assimp;
using TombLib.GeometryIO.Importers;

namespace TombLib.Tests.GeometryIO.Importers;

[TestClass]
public sealed class AssimpImporterTests
{
    [TestMethod]
    public void EmbeddedTexelsKeepTheirRowsChannelsAndAlpha()
    {
        Texel[] pixels = [new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), new(13, 14, 15, 16)];
        var texture = new EmbeddedTexture(2, 2, pixels, "colors");
        var image = AssimpImporter.DecodeEmbeddedTexture(texture);

        Assert.AreEqual(2, image.Width);
        Assert.AreEqual(2, image.Height);
        byte[] expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        CollectionAssert.AreEqual(expected, image.ToByteArray());
    }
}
