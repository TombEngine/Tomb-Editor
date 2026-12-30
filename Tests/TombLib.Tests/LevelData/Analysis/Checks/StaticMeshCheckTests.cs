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
        StringAssert.Contains(finding.Message.ToString(), "99328 units");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 49u, 0)]
    [DataRow(TRVersion.Game.TR1, 50u, 1)]
    [DataRow(TRVersion.Game.TR1X, 50u, 0)]
    [DataRow(TRVersion.Game.TR2, 50u, 0)]
    public void AStaticInASlotThatTr1DoesNotHaveIsOneFinding(TRVersion.Game version, uint slot, int expected)
    {
        LevelBuilder builder = Level(out RoomBuilder room, Static(slot, new BoundingBox(Vector3.Zero, new Vector3(100))));
        builder.Level.Settings.GameVersion = version;
        Place(room, slot, 2, 3);
        Place(room, slot, 4, 3);

        LevelFinding[] findings = [.. new StaticMeshCheck().Run(builder.Build())];

        Assert.AreEqual(expected, findings.Length);
        Assert.IsTrue(expected == 0 || findings[0].Message.ToString().Contains("in the slot 50, but TR1 has places for 0 to 49", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false, 1)]
    [DataRow(TRVersion.Game.TR1, true, 0)]
    [DataRow(TRVersion.Game.TR1X, false, 0)]
    public void StaticsInSuchSlotsThatAreNotPlacedAreOneFindingOfTheLevel_UnlessTheLevelLeavesThemOut(TRVersion.Game version, bool removesUnused, int expected)
    {
        var bounds = new BoundingBox(Vector3.Zero, new Vector3(100));
        LevelBuilder builder = Level(out _, Static(49, bounds), Static(58, bounds), Static(70, bounds));
        builder.Level.Settings.GameVersion = version;
        builder.Level.Settings.RemoveUnusedObjects = removesUnused;

        LevelFinding[] findings = [.. new StaticMeshCheck().Run(builder.Build())];

        Assert.AreEqual(expected, findings.Length);
        Assert.IsTrue(expected == 0 || (findings[0].Room is null && findings[0].Message.ToString().Contains("in the slots 58, 70, but TR1", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ALargeBodyWithoutACollisionBoxIsFound_TheLargestFirst()
    {
        WadStatic car = Body(1, "car", new Vector3(-875, 0, -350), new Vector3(875, 540, 350));
        WadStatic wardrobe = Body(2, "wardrobe", new Vector3(-250, 0, -200), new Vector3(250, 850, 200));
        WadStatic counter = Body(3, "counter", new Vector3(-500, 0, -150), new Vector3(500, 400, 150));

        counter.CollisionBox = counter.VisibilityBox;

        LevelBuilder builder = Level(out RoomBuilder room, wardrobe, car, counter);

        Place(room, 2, 5, 5);
        Place(room, 1, 2, 3);
        Place(room, 1, 4, 3);
        Place(room, 3, 2, 5);

        LevelFinding[] findings = [.. new StaticMeshCheck().Run(builder.Build())];

        CollectionAssert.AreEqual(new[] { new VectorInt2(2, 3), new VectorInt2(5, 5) }, findings.Select(static finding => finding.Sector).ToArray());
        StringAssert.Contains(findings[0].Message.ToString(), "(car), 1750 x 540 x 700 units");
        Assert.IsTrue(findings.All(static finding => finding.Severity == LevelFindingSeverity.Information), "A light beam or a bush is as large and meant so.");
    }

    [TestMethod]
    public void TheFindingOfAStaticNamesEveryRoomWhereItIsOne()
    {
        WadStatic hill = Static(Hill, new BoundingBox(new Vector3(39936, 500, 0), new Vector3(99328, 0, 100)));
        LevelBuilder builder = Level(out RoomBuilder room, hill, Body(1, "wardrobe", new Vector3(-250, 0, -200), new Vector3(250, 850, 200)));
        RoomBuilder second = builder.AddRoom("Second", 8, 8, new VectorInt3(20, 0, 0));
        RoomBuilder third = builder.AddRoom("Third", 8, 8, new VectorInt3(40, 0, 0));

        foreach (RoomBuilder place in new[] { room, second, second, third })
            Place(place, Hill, 2, 3);

        // In the second room it is too small to matter.
        Place(room, 1, 3, 3);
        Place(third, 1, 3, 3);
        second.Add(new StaticInstance { WadObjectId = new WadStaticId(1), Position = new Vector3(3584, 0, 3584), Scale = 0.1f });

        LevelFinding[] findings = [.. new StaticMeshCheck().Run(builder.Build())];

        Assert.AreEqual(2, findings.Length);
        CollectionAssert.AreEqual(new[] { room.Room, second.Room, third.Room }, findings[0].Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { room.Room, third.Room }, findings[1].Rooms.ToArray());
    }

    [TestMethod]
    public void GrassSmallThingsAndWhatSheCannotReachStayQuiet()
    {
        WadStatic crate = Body(1, "crate", new Vector3(-150, 0, -150), new Vector3(150, 300, 150));
        WadStatic lamp = Body(2, "lamp", new Vector3(-400, 800, -400), new Vector3(400, 1200, 400));
        WadStatic slab = Body(3, "slab", new Vector3(-1000, 0, -1000), new Vector3(1000, 100, 1000));
        WadStatic hill = Body(4, "hill", new Vector3(20000, 0, 0), new Vector3(30000, 5000, 9000));
        var grass = new WadStatic(new WadStaticId(5)) { Mesh = new WadMesh { Name = "grass" } };

        // Two upright squares that cross, larger than a sector.
        AddQuad(grass.Mesh, new Vector3(-600, 0, 0), new Vector3(-600, 700, 0), new Vector3(600, 700, 0), new Vector3(600, 0, 0));
        AddQuad(grass.Mesh, new Vector3(0, 0, -600), new Vector3(0, 700, -600), new Vector3(0, 700, 600), new Vector3(0, 0, 600));

        LevelBuilder builder = Level(out RoomBuilder room, crate, lamp, slab, hill, grass);

        for (uint id = 1; id <= 5; id++)
            Place(room, id, 3, (int)id);

        Assert.AreEqual(string.Empty, string.Join(' ', new StaticMeshCheck().Run(builder.Build()).Select(static finding => finding.Message)));
    }

    [TestMethod]
    public void WhatHangsAboveHerHead_IsInTheWayOfALargerLara()
    {
        LevelBuilder builder = Level(out RoomBuilder room, Body(2, "lamp", new Vector3(-400, 800, -400), new Vector3(400, 1200, 400)));

        Place(room, 2, 3, 3);
        Assert.AreEqual(0, new StaticMeshCheck().Run(builder.Build()).Count());

        builder.Level.Settings.MovementProfile = MovementProfile.Default with { Headroom = 1000 };
        Assert.AreEqual(1, new StaticMeshCheck().Run(builder.Build()).Count());
    }

    // A box with its six faces and without a collision box.
    private static WadStatic Body(uint id, string name, Vector3 low, Vector3 high)
    {
        var mesh = new WadMesh { Name = name };

        Vector3 At(int x, int y, int z)
            => new(x == 0 ? low.X : high.X, y == 0 ? low.Y : high.Y, z == 0 ? low.Z : high.Z);

        AddQuad(mesh, At(0, 0, 0), At(0, 1, 0), At(1, 1, 0), At(1, 0, 0));
        AddQuad(mesh, At(1, 0, 1), At(1, 1, 1), At(0, 1, 1), At(0, 0, 1));
        AddQuad(mesh, At(0, 0, 1), At(0, 1, 1), At(0, 1, 0), At(0, 0, 0));
        AddQuad(mesh, At(1, 0, 0), At(1, 1, 0), At(1, 1, 1), At(1, 0, 1));
        AddQuad(mesh, At(0, 1, 0), At(0, 1, 1), At(1, 1, 1), At(1, 1, 0));
        AddQuad(mesh, At(0, 0, 1), At(0, 0, 0), At(1, 0, 0), At(1, 0, 1));

        return new WadStatic(new WadStaticId(id)) { Mesh = mesh, VisibilityBox = new BoundingBox(low, high) };
    }

    private static void AddQuad(WadMesh mesh, params Vector3[] corners)
    {
        int first = mesh.VertexPositions.Count;

        mesh.VertexPositions.AddRange(corners);
        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = first, Index1 = first + 1, Index2 = first + 2, Index3 = first + 3 });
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
