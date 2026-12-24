using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check of the placed static meshes: one finding for each static mesh, at the first place where it stands, whatever number of them is placed.</summary>
[TestClass]
public class StaticMeshCheckTests
{
    private const uint Hill = 7;

    [TestMethod]
    public void AStaticThatReachesTooFarIsOneFindingAtItsFirstPlace_AndNoneWhereItIsNotPlaced()
    {
        LevelBuilder builder = Level(out RoomBuilder room, Static(Hill, new BoundingBox(new Vector3(39936, 500, 0), new Vector3(99328, 0, 100))));

        Assert.AreEqual(0, new StaticMeshCheck().Run(builder.Build()).Count(), "A static mesh that stands nowhere is in the wads only.");

        Place(room, Hill, 2, 3);
        Place(room, Hill, 4, 3);

        LevelFinding finding = new StaticMeshCheck().Run(builder.Build()).Single();

        Assert.AreEqual((room.Room, new VectorInt2(2, 3)), (finding.Room, finding.Sector));
        StringAssert.Contains(finding.Message, "99328 units");
    }

    private static WadStatic Static(uint id, BoundingBox box)
        => new(new WadStaticId(id)) { VisibilityBox = box, CollisionBox = box };

    private static void Place(RoomBuilder room, uint id, int x, int z)
        => room.Add(new StaticInstance { WadObjectId = new WadStaticId(id), Position = new Vector3((x + 0.5f) * 1024, 0, (z + 0.5f) * 1024) });

    // A room of 8 by 8 sectors, and a wad with the static meshes.
    private static LevelBuilder Level(out RoomBuilder room, params WadStatic[] statics)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        foreach (WadStatic wadStatic in statics)
            wad.Statics.Add(wadStatic.Id, wadStatic);

        builder.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
        room = builder.AddRoom("Hall", 8, 8);

        return builder;
    }
}
