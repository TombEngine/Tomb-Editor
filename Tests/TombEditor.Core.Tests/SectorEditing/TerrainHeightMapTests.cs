using TombEditor.SectorEditing;

namespace TombEditor.Tests.SectorEditing;

/// <summary>The random hills of the terrain tool: their size for a room, and the heights that a known random source gives.</summary>
[TestClass]
public sealed class TerrainHeightMapTests
{
    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(2, 3)]
    [DataRow(3, 5)]
    [DataRow(16, 17)]
    [DataRow(20, 33)]
    [DataRow(32, 33)]
    public void TheMapHasAHeightForEachCornerOfTheRoom(int sectors, int size)
    {
        float[,] map = TerrainHeightMap.Create(sectors, new Random(1));

        Assert.AreEqual(size, map.GetLength(0));
        Assert.AreEqual(size, map.GetLength(1));
        Assert.IsTrue(map.Length >= (sectors + 1) * (sectors + 1));
    }

    [TestMethod]
    public void TheSameRandomSourceGivesTheSameHills()
    {
        CollectionAssert.AreEqual(TerrainHeightMap.Create(20, new Random(7)), TerrainHeightMap.Create(20, new Random(7)));
        CollectionAssert.AreNotEqual(TerrainHeightMap.Create(20, new Random(7)), TerrainHeightMap.Create(20, new Random(8)));
    }

    // Without a random part only the range is added to the sides of the squares, a whole one in the first round and 0.55 of it in the second.
    [TestMethod]
    public void TheHeightsWithoutARandomPart()
    {
        float[,] map = TerrainHeightMap.Create(4, new Middle());
        float[,] expected =
        {
            { 0.9875f, 0.9875f, 1.0f, 0.8625f, 0.0f },
            { 0.9875f, 0.5f, 0.9875f, 0.25f, 0.4375f },
            { 1.0f, 0.9875f, 0.0f, 0.8625f, 0.0f },
            { 0.8625f, 0.25f, 0.8625f, 0.0f, 0.3125f },
            { 0.0f, 0.4375f, 0.0f, 0.3125f, 0.0f }
        };

        for (int x = 0; x < 5; x++)
        {
            for (int y = 0; y < 5; y++)
                Assert.AreEqual(expected[x, y], map[x, y], 0.0001f, $"{x}, {y}");
        }
    }

    private sealed class Middle : Random
    {
        public override double NextDouble()
            => 0.5;
    }
}
