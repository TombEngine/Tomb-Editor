using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for heights that are not whole clicks in the engines whose collision knows whole clicks only.</summary>
[TestClass]
public class WholeClicksCheckTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 1)]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TRNG, 1)]
    [DataRow(TRVersion.Game.TombEngine, 0)]
    public void ARoomWithHeightsOffTheClicksIsOneFinding_ExceptInTombEngine(TRVersion.Game game, int expected)
    {
        var builder = new LevelBuilder(game);
        RoomBuilder snow = builder.AddRoom("Snow", 6, 6).Floor(new RectangleInt2(1, 1, 2, 1), 64).Ceiling(new RectangleInt2(4, 4, 4, 4), 2000);
        builder.AddRoom("Whole", 6, 6, new VectorInt3(20, 256, 0)).Floor(new RectangleInt2(1, 1, 2, 2), -512);

        LevelFinding[] findings = [.. new WholeClicksCheck().Run(builder.Build())];

        Assert.AreEqual(expected, findings.Length);

        if (expected == 0)
            return;

        Assert.AreSame(snow.Room, findings[0].Room);
        Assert.AreEqual(LevelFindingSeverity.Warning, findings[0].Severity);
        StringAssert.Contains(findings[0].Message.ToString(), "3 sectors");
        Assert.AreEqual("WholeClicks.Sector", findings[0].Id, "The message is put together of several texts and can still be ignored.");
        CollectionAssert.AreEqual(new[] { new VectorInt2(1, 1), new VectorInt2(2, 1), new VectorInt2(4, 4) }, findings[0].Places.Select(static place => place.Sector).ToArray());
    }

    [TestMethod]
    public void ARoomOffTheClicksIsFound_AndASplitOfAWallIsNot()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 6, 6).FloorSplit(2, 2, new SectorSplit(100));

        Assert.AreEqual(0, new WholeClicksCheck().Run(builder.Build()).Count(), "The extra splits of a wall are only drawn.");

        room.Room.Position = new VectorInt3(0, 128, 0);

        StringAssert.Contains(new WholeClicksCheck().Run(builder.Level).Single().Message.ToString(), "at the height 128");
    }

    [TestMethod]
    public void TheSolidHalfOfADiagonalWallHasNoSurface_SoItPasses_AndTheOpenHalfDoesNot()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 6, 6).Room;
        Sector sector = room.Sectors[2, 2];
        sector.Type = SectorType.Wall;
        sector.Floor.DiagonalSplit = DiagonalSplit.XpZp;
        sector.Floor.XpZp = 100;

        Assert.AreEqual(0, new WholeClicksCheck().Run(builder.Build()).Count());

        sector.Floor.XnZn = 100;

        StringAssert.Contains(new WholeClicksCheck().Run(builder.Level).Single().Message.ToString(), "(2, 2)");
    }

    [TestMethod]
    public void TheSurfaceOfAnOpeningHasNoCollision_SoItPasses()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder upper = builder.AddRoom("Upper", 5, 5).Floor(new RectangleInt2(2, 2, 2, 2), 128);
        RoomBuilder lower = builder.AddRoom("Lower", 5, 5, new VectorInt3(0, -1024, 0), ceiling: 1024).Ceiling(new RectangleInt2(2, 2, 2, 2), 1152);
        upper.Portal(new RectangleInt2(2, 2, 2, 2), PortalDirection.Floor, lower.Room);

        Assert.AreEqual(0, new WholeClicksCheck().Run(builder.Build()).Count());
    }
}
