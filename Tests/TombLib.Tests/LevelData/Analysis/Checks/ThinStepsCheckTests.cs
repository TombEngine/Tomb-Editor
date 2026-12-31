using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for thin steps: it finds a wedge between two floors that meet at one corner, and passes steps, slopes and walls.</summary>
[TestClass]
public class ThinStepsCheckTests
{
    [TestMethod]
    [DataRow(20, 0, true, DisplayName = "A wedge")]
    [DataRow(64, 0, false, DisplayName = "A wedge of a quarter of a click")]
    [DataRow(20, 20, false, DisplayName = "A low step")]
    [DataRow(0, 0, false, DisplayName = "One floor")]
    public void AWedgeBelowAQuarterOfAClickIsAWarning(int atNorth, int atSouth, bool found)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Hall", 6, 3);
        room.FloorCorners(3, 1, atNorth, atNorth, atSouth, atSouth);

        LevelFinding[] findings = [.. new ThinStepsCheck().Run(builder.Build())];

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0].Sector == new VectorInt2(3, 1));
    }

    [TestMethod]
    public void AnEngineOfWholeClicksIsLeftToTheCheckOfTheClicks()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Hall", 6, 3);
        room.FloorCorners(3, 1, 20, 20, 0, 0);
        Level level = builder.Build();

        Assert.AreEqual(0, new ThinStepsCheck().Run(level).Count());
        Assert.AreEqual(1, new WholeClicksCheck().Run(level).Count());
    }
}
