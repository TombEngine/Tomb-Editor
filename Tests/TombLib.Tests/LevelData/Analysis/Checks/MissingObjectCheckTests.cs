using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for placed objects that the game does not have: one finding per kind of object and room, with the sectors, and none for objects that a loaded wad has.</summary>
[TestClass]
public class MissingObjectCheckTests
{
    private const uint Known = 35;
    private const uint Unknown = 36;

    [TestMethod]
    public void AMovableAndAStaticThatNoWadHasAreAnErrorEach_AtTheirSector()
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(Known), Position = Center(1, 1) });
        room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(Unknown), Position = Center(2, 1) });
        room.Add(new StaticInstance { WadObjectId = new WadStaticId(7), Position = Center(3, 2) });

        LevelFinding[] findings = [.. new MissingObjectCheck().Run(builder.Build())];

        Assert.AreEqual(2, findings.Length);
        Assert.IsTrue(findings.All(finding => finding.Severity == LevelFindingSeverity.Error && finding.Room == room.Room));
        CollectionAssert.AreEqual(new VectorInt2?[] { new VectorInt2(2, 1), new VectorInt2(3, 2) }, findings.Select(static finding => finding.Sector).ToArray());
        StringAssert.Contains(findings[0].Message.ToString(), "moveable (36)");
        StringAssert.Contains(findings[1].Message.ToString(), "static mesh (7)");
    }

    [TestMethod]
    public void ManyObjectsOfOneKindAreOneFindingWithTheirNumber_AndHasAPlaceForEach()
    {
        LevelBuilder builder = Level(out RoomBuilder room);

        for (int index = 0; index < 12; index++)
            room.Add(new StaticInstance { WadObjectId = new WadStaticId(7), Position = Center(1 + index % 6, 1 + index / 6) });

        LevelFinding finding = new MissingObjectCheck().Run(builder.Build()).Single();

        StringAssert.Contains(finding.Message.ToString(), "12 times");
        CollectionAssert.AreEqual(room.Room.Objects.ToArray(), finding.Places.Select(static place => place.Object).ToArray());
        Assert.AreEqual(new VectorInt2(2, 1), finding.Places[1].Sector);
    }

    [TestMethod]
    public void AMissingLaraIsLeftToTheCheckOfTheStart()
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        room.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(1, 1) });

        Assert.AreEqual(0, new MissingObjectCheck().Run(builder.Build()).Count());
        Assert.AreEqual(1, new LaraCheck().Run(builder.Level).Count());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, 1)]
    [DataRow(TRVersion.Game.TR3, 1)]
    [DataRow(TRVersion.Game.TR4, 0)]
    public void ARoomSpriteIsMissingOnlyWhereTheEngineHasRoomSprites(TRVersion.Game version, int findings)
    {
        LevelBuilder builder = Level(out RoomBuilder room, version);
        room.Add(new SpriteInstance { Sequence = 5, Position = Center(1, 1) });

        Assert.AreEqual(findings, new MissingObjectCheck().Run(builder.Build()).Count());
    }

    [TestMethod]
    public void AnImportedGeometryWithoutAModelIsAnError()
    {
        LevelBuilder builder = Level(out RoomBuilder room);
        room.Add(new ImportedGeometryInstance { Position = Center(2, 2) });

        StringAssert.Contains(new MissingObjectCheck().Run(builder.Build()).Single().Message.ToString(), "has no model");
    }

    // A room of 8 by 8 sectors, and a wad with one moveable.
    private static LevelBuilder Level(out RoomBuilder room, TRVersion.Game version = TRVersion.Game.TR4)
    {
        var builder = new LevelBuilder(version);
        room = builder.AddRoom("Hall", 8, 8);
        InMemoryWad.AddMoveable(builder.Level.Settings, new WadMoveableId(Known));

        return builder;
    }

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * TombLib.LevelData.Level.SectorSizeUnit, 0.0f, (z + 0.5f) * TombLib.LevelData.Level.SectorSizeUnit);
}
