namespace TombLib.Rendering.Graphics.Tests;

[TestClass]
public sealed class ViewportTexturesTests
{
    [TestMethod]
    public void EmbeddedViewportImagesHaveVisibleTexels()
    {
        var markers = Enum.GetValues<ServiceObjectTexture>().Select(ViewportTextures.Load);
        var sectors = Enum.GetValues<SectorTexture>().Where(texture => texture != SectorTexture.None).Select(ViewportTextures.Load);

        foreach (var image in markers.Concat(sectors))
        {
            var bytes = image.ToByteArray();
            Assert.AreEqual(image.Width * image.Height * 4, bytes.Length);
            Assert.IsTrue(Enumerable.Range(0, image.Width * image.Height).Any(index => bytes[index * 4 + 3] != 0));
        }
    }
}
