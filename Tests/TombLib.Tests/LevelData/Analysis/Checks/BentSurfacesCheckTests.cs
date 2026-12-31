using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for floors and ceilings that are not one plane, in the games without triangles in their collision. DiagonalStepCollisionTests holds it to what the compiler writes.</summary>
[TestClass]
public class BentSurfacesCheckTests
{
    private const int Click = 256;

    [TestMethod]
    public void TheBentSurfacesOfARoomAreOneWarning_OnlyInTheGamesWithoutTriangles()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            Room room = OneRoom(engine.Version, out LevelBuilder builder);
            room.Sectors[2, 3].Floor = new SectorSurface { XpZp = Click };
            room.Sectors[2, 3].Ceiling = new SectorSurface { XnZn = 12 * Click, XnZp = 12 * Click, XpZn = 12 * Click, XpZp = 14 * Click };
            room.Sectors[1, 2].Floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp, XnZn = -Click };

            LevelFinding[] findings = [.. new BentSurfacesCheck().Run(builder.Build())];

            Assert.AreEqual(engine.Sectors.HasTriangles ? 0 : 1, findings.Length, engine.Name);

            if (findings.Length == 0)
                continue;

            Assert.IsTrue(findings[0].Room == room && findings[0].Severity == LevelFindingSeverity.Warning && findings[0].Suggestion is not null);
            Assert.AreEqual(new VectorInt2(1, 2), findings[0].Sector);
            StringAssert.StartsWith(findings[0].Message.ToString(), $"3 floors and ceilings of the room are not one plane. {engine.Name} writes one slope");
            CollectionAssert.AreEqual(new[] { "1,2 floor with a diagonal step", "2,3 floor, ceiling" }, findings[0].Places.Select(static place => $"{place.Sector?.X},{place.Sector?.Y} {place.Text}").ToArray());
        }
    }

    [TestMethod]
    public void OneSurfaceIsNamed()
    {
        Room room = OneRoom(TRVersion.Game.TR1, out LevelBuilder builder);
        room.Sectors[2, 3].Floor = new SectorSurface { XpZp = Click };

        LevelFinding finding = new BentSurfacesCheck().Run(builder.Build()).Single();

        StringAssert.StartsWith(finding.Message.ToString(), "The floor of sector (2, 3) is bent. TR1 writes one slope");
        Assert.AreEqual(0, finding.Places.Count);
    }

    [TestMethod]
    public void OnlyCeilingsAreANote_AndTheTextsSpeakOfCeilings()
    {
        Room room = OneRoom(TRVersion.Game.TR2, out LevelBuilder builder);
        var bent = new SectorSurface { XnZn = 12 * Click, XnZp = 12 * Click, XpZn = 12 * Click, XpZp = 14 * Click };
        room.Sectors[2, 3].Ceiling = bent;
        Level level = builder.Build();

        LevelFinding finding = new BentSurfacesCheck().Run(level).Single();
        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        Assert.AreEqual("BentSurfaces.Bent", finding.Id);
        Assert.AreEqual("The ceiling of sector (2, 3) is bent. TR2 writes one slope for the whole ceiling, so Lara does not collide with it as it is drawn.", finding.Message.ToString());

        room.Sectors[3, 3].Ceiling = bent;
        finding = new BentSurfacesCheck().Run(level).Single();
        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.StartsWith(finding.Message.ToString(), "2 ceilings of the room are not one plane.");
        Assert.AreEqual("BentSurfaces.Bent", finding.Id, "Whoever ignores the message of one ceiling ignores that of several too.");

        room.Sectors[1, 1].Floor = new SectorSurface { XpZp = Click };
        finding = new BentSurfacesCheck().Run(level).Single();
        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        StringAssert.StartsWith(finding.Message.ToString(), "3 floors and ceilings of the room are not one plane.");
    }

    [TestMethod]
    public void SlopesPass_AndWallsAndOpeningsAndHiddenRooms_AndStepsThatTheirOwnCheckNames()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR2);
        RoomBuilder lower = builder.AddRoom("Lower", 6, 6);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 6, new VectorInt3(0, Room.DefaultHeight, 0));
        lower.Portal(new RectangleInt2(2, 2, 2, 2), PortalDirection.Ceiling, upper.Room);

        // A slope over two corners and one over the diagonal, a full wall, a diagonal wall, and the opening between the rooms.
        lower.Room.Sectors[1, 1].Floor = new SectorSurface { XpZn = Click, XpZp = Click };
        lower.Room.Sectors[1, 2].Floor = new SectorSurface { XnZp = Click, XpZn = Click, XpZp = 2 * Click };
        lower.Room.Sectors[1, 3].Floor = new SectorSurface { XpZp = Click };
        lower.Room.Sectors[1, 3].Type = SectorType.Wall;
        lower.Room.Sectors[1, 4].Floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp, XnZn = -Click };
        lower.Room.Sectors[1, 4].Type = SectorType.Wall;

        // A step of two heights is a finding of the check for diagonal steps.
        lower.Room.Sectors[4, 4].Floor = new SectorSurface { DiagonalSplit = DiagonalSplit.XpZp, XnZp = Click };

        var hidden = builder.AddRoom("Hidden", 6, 6, new VectorInt3(20, 0, 0));
        hidden.Room.Sectors[2, 2].Floor = new SectorSurface { XpZp = Click };
        hidden.Room.Properties.Hidden = true;

        Level level = builder.Build();

        Assert.AreEqual(0, new BentSurfacesCheck().Run(level).Count());
        // So is the diagonal wall, whose solid half is not solid.
        Assert.AreEqual(2, new DiagonalStepsCheck().Run(level).Count());
    }

    private static Room OneRoom(TRVersion.Game game, out LevelBuilder builder)
    {
        builder = new LevelBuilder(game);

        return builder.AddRoom("Room", 6, 6).Room;
    }
}
