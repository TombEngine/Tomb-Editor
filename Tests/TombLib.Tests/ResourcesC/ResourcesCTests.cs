using TombLib.Utils;
using EmbeddedResources = TombLib.ResourcesC.ResourcesC;

namespace TombLib.Tests.ResourcesC;

[TestClass]
public class ResourcesCTests
{
    // The level settings hand the default pages to the compilers and the texture dialogs, which may draw on them; a change must not reach the
    // next level that asks for the same page.
    [TestMethod]
    public void EveryLoadOfAPageIsAnImageOfItsOwn()
    {
        foreach (Func<ImageC> load in new Func<ImageC>[] { EmbeddedResources.LoadFontPage, EmbeddedResources.LoadSkyPage, EmbeddedResources.LoadTr5ExtraPage })
        {
            ImageC first = load();
            byte[] original = [.. first.ToByteArray()];

            for (int x = 0; x < first.Width; x++)
                first.SetPixel(x, 0, 1, 2, 3);

            CollectionAssert.AreNotEqual(original, first.ToByteArray());
            CollectionAssert.AreEqual(original, load().ToByteArray());
        }
    }
}
