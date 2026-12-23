using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class SkinJointVertexLimitTests
{
    [TestMethod]
    [DataRow(255, 127)]
    [DataRow(256, 127)]
    [DataRow(257, 0)]
    [DataRow(327, 70)]
    [DataRow(511, 127)]
    [DataRow(512, 127)]
    [DataRow(600, 87)]
    public void TheLimitIsTheLastBlockOf256VerticesMinusOne_AndNeverAbove127(int vertexCount, int expected)
        => Assert.AreEqual(expected, SkinJointVertexLimit.GetHighestSafeIndex(vertexCount));
}
