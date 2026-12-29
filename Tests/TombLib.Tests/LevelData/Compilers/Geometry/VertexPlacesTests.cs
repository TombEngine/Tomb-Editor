using TombLib.LevelData.Compilers.Geometry;

namespace TombLib.Tests.LevelData.Compilers.Geometry;

/// <summary>The vertices at a place come in the order of the list, and those of other places are left out.</summary>
[TestClass]
public sealed class VertexPlacesTests
{
    [TestMethod]
    public void TheVerticesAtAPlaceComeInTheOrderOfTheList()
    {
        var random = new Random(1);
        int[] places = [.. Enumerable.Range(0, 500).Select(_ => random.Next(100))];
        var vertices = new VertexPlaces<int>();

        foreach (int place in places)
            vertices.Add(place);

        Assert.AreEqual(places.Length, vertices.Count);

        // The last places have no vertex.
        for (int place = 0; place < 110; place++)
        {
            List<int> found = [];

            for (int i = vertices.GetFirst(place); i != VertexPlaces<int>.None; i = vertices.GetNext(i))
                found.Add(i);

            CollectionAssert.AreEqual(Enumerable.Range(0, places.Length).Where(i => places[i] == place).ToList(), found);
        }
    }
}
