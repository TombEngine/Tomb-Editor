using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;

namespace TombLib.Tests.LevelData.Analysis;

/// <summary>When a level can be played: Build and play and <c>level.play</c> ask for Lara both in the wads and placed in a room.</summary>
[TestClass]
public class LaraStartTests
{
    [TestMethod]
    public void ALevelIsPlayableOnlyWhenTheWadsHaveLaraAndARoomHoldsHer()
    {
        (Level placedOnly, _) = FixtureLevel.CreateLevel();
        (Level wadOnly, _) = FixtureLevel.CreateLevel();
        (Level both, _) = FixtureLevel.CreateLevel();

        FixtureLevel.PlaceLara(placedOnly);
        InMemoryWad.AddLara(wadOnly.Settings);
        InMemoryWad.AddLara(both.Settings);
        FixtureLevel.PlaceLara(both);

        Assert.IsFalse(LaraStart.IsPlayable(placedOnly), "Lara is placed, but no wad has her.");
        Assert.IsFalse(LaraStart.IsPlayable(wadOnly), "A wad has Lara, but no room holds her.");
        Assert.IsTrue(LaraStart.IsPlayable(both));
    }
}
