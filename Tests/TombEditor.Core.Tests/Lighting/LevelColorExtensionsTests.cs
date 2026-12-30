using System.Numerics;
using TombEditor.Lighting;

namespace TombEditor.Tests.Lighting;

/// <summary>The colors of the level as the editor shows them: half of what is stored, and nothing is lost or clamped on the way there and back.</summary>
[TestClass]
public sealed class LevelColorExtensionsTests
{
    [TestMethod]
    public void AShownColorIsHalfOfTheStoredOne()
    {
        Assert.AreEqual(new Vector3(0.5f, 1.0f, 0.0f), new Vector3(1.0f, 2.0f, 0.0f).ToShownColor());
        Assert.AreEqual(new Vector3(1.0f, 2.0f, 0.0f), new Vector3(0.5f, 1.0f, 0.0f).ToStoredColor());
    }

    [TestMethod]
    public void TheWayThereAndBackGivesTheSameColor_AlsoOutsideTheRange()
    {
        foreach (Vector3 color in new[] { new Vector3(0.1f, 1.0f / 3.0f, 1.9999999f), new Vector3(-0.25f, 7.3f, 128.0f) })
        {
            Assert.AreEqual(color, color.ToShownColor().ToStoredColor());
            Assert.AreEqual(color, color.ToStoredColor().ToShownColor());
        }
    }
}
