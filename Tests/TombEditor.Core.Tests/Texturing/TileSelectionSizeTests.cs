using TombEditor.Texturing;

namespace TombEditor.Tests.Texturing;

/// <summary>
/// The size of the tile that a click selects in the texture map: the key doubles it up to the largest size and then starts over at the smallest, and a size that the texture panel sets above
/// the largest becomes the smallest.
/// </summary>
[TestClass]
public sealed class TileSelectionSizeTests
{
    [TestMethod]
    public void TheKeyDoublesTheSizeUpToTheLargest_ThenStartsOverAtTheSmallest()
    {
        var sizes = new List<float>();
        float size = TileSelectionSize.Smallest;

        for (int i = 0; i < 5; i++)
        {
            sizes.Add(size);
            size = TileSelectionSize.Next(size);
        }

        CollectionAssert.AreEqual(new[] { 32.0f, 64.0f, 128.0f, 256.0f, 32.0f }, sizes);
    }

    [TestMethod]
    public void ASizeAboveTheLargestBecomesTheSmallest_AndOthersStay()
    {
        Assert.AreEqual(TileSelectionSize.Smallest, TileSelectionSize.Wrap(512.0f));
        Assert.AreEqual(256.0f, TileSelectionSize.Wrap(256.0f));
        Assert.AreEqual(16.0f, TileSelectionSize.Wrap(16.0f));
    }
}
