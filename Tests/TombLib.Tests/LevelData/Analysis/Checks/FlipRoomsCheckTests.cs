using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check of the flip rooms: one information for a pair of rooms, with the static meshes that only one of the two has.</summary>
[TestClass]
public class FlipRoomsCheckTests
{
    [TestMethod]
    public void StaticsOfOneVersionAreOneInformationForThePair_AndAMovedStaticPasses()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Hall", 6, 6);
        StaticInstance statue = Place(room, 1, 2);
        RoomBuilder flipped = builder.AddFlipRoom(room.Room, 1);

        Assert.AreEqual(0, new FlipRoomsCheck().Run(builder.Build()).Count(), "The flip room has a copy of the statue.");

        statue.Position += new Vector3(512, 0, 0);
        Assert.AreEqual(0, new FlipRoomsCheck().Run(builder.Level).Count(), "The statue stands somewhere else in one version.");

        Place(room, 2, 1);
        Place(room, 3, 1);
        Place(flipped, 4, 1);

        LevelFinding finding = new FlipRoomsCheck().Run(builder.Level).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        Assert.AreSame(room.Room, finding.Room);
        StringAssert.Contains(finding.Message.ToString(), "Only in 'Hall': (2)");
        StringAssert.Contains(finding.Message.ToString(), "Only in 'Hall (Flipped)': (4)");
    }

    private static StaticInstance Place(RoomBuilder room, uint id, int x)
        => room.Add(new StaticInstance { WadObjectId = new WadStaticId(id), Position = new Vector3((x + 0.5f) * 1024, 0, 1536) });
}
