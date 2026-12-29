using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>That every edit of sectors and of whole rooms takes the added faces along, and that a face that is gone for a while keeps its own.</summary>
[TestClass]
public sealed class AddedFaceEditsTests
{
    private readonly Level _level = Level.CreateSimpleLevel();
    private readonly LevelTexture _picture;
    private readonly RandomAddedFaces _random = new(5);

    public AddedFaceEditsTests()
        => _level.Settings.Textures.Add(_picture = new LevelTexture(_level.Settings, "a.png"));

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void AFaceHasOneGroupOfEachExtensionAndName()
    {
        var looks = new SectorLooks();
        AddedFaceGroup floor = Group("Test", SectorFace.Floor);
        AddedFaceGroup other = Group("Other", SectorFace.Floor);
        AddedFaceGroup ceiling = Group("Test", SectorFace.Ceiling);
        AddedFaceGroup newFloor = Group("TEST", SectorFace.Floor);

        looks.AddFaces(floor);
        looks.AddFaces(other);
        looks.AddFaces(ceiling);
        looks.AddFaces(newFloor);

        AssertGroups([newFloor, other, ceiling], looks);

        looks.RemoveAddedFaces(static group => group.ExtensionId == "Other");
        AssertGroups([newFloor, ceiling], looks);

        // Unlike the ids, the names are compared exactly.
        AddedFaceGroup stones = Group("Test", SectorFace.Floor, "Stones");
        AddedFaceGroup small = Group("Test", SectorFace.Floor, "stones");
        AddedFaceGroup newStones = Group("test", SectorFace.Floor, "Stones");

        looks.AddFaces(stones);
        looks.AddFaces(small);
        looks.AddFaces(newStones);
        AssertGroups([newFloor, ceiling, newStones, small], looks);
    }

    [TestMethod]
    public void ACopyHasTheSameFaces_AndAChangeOfItLeavesTheSectorAlone()
    {
        Sector sector = CreateSector();
        ImmutableArray<AddedFaceGroup> groups = sector.Looks.AddedFaces;
        Sector copy = sector.Clone();

        AssertGroups(groups, copy.Looks);
        Assert.IsTrue(sector.HasSameGeometry(copy));

        copy.Looks.RemoveAddedFaces(static group => group.Target.Face == SectorFace.Ceiling);

        Assert.IsFalse(sector.HasSameGeometry(copy));
        AssertGroups(groups, sector.Looks);
    }

    // As a paste from another level does it: a face keeps its shape and shows what the face of the sector shows.
    [TestMethod]
    public void TakingOverTheGeometry_LeavesOutTheTexturesThatTheLevelLacks()
    {
        Sector source = CreateSector();
        var target = new Sector(0, Room.DefaultHeight);
        target.Looks.AddFaces(Group("Other", SectorFace.Floor));

        target.ReplaceGeometry(_level, source);

        AssertGroups(source.Looks.AddedFaces, target.Looks);
        Assert.IsTrue(target.Looks.AddedFaces.Any(static group => !group.Textures.IsEmpty));

        target.ReplaceGeometry(Level.CreateSimpleLevel(), source);

        Assert.AreEqual(source.Looks.AddedFaces.Length, target.Looks.AddedFaces.Length);
        Assert.IsTrue(target.Looks.AddedFaces.All(static group => group.Textures.IsEmpty));
        CollectionAssert.AreEqual(source.Looks.AddedFaces[0].Corners, target.Looks.AddedFaces[0].Corners);
    }

    [TestMethod]
    public void CopyingOneFaceTakesItsGroupsAndNoOthers()
    {
        Sector source = CreateSector();
        var target = new Sector(0, Room.DefaultHeight);
        AddedFaceGroup ceiling = Group("Other", SectorFace.Ceiling);
        target.Looks.AddFaces(ceiling);
        target.Looks.AddFaces(Group("Other", SectorFace.Floor));

        target.Looks.CopyFace(SectorFace.Floor, source.Looks);

        AssertGroups([ceiling, .. source.Looks.AddedFaces.Where(static group => group.Target.Face == SectorFace.Floor)], target.Looks);
    }

    // The walls below the floor belong to it, those above the ceiling to that, and the ones between to neither.
    [TestMethod]
    public void TurningOnlyTheFloorTurnsOnlyItsFaces()
    {
        var turn = new RectTransformation { QuadrantRotation = 1 };

        foreach (bool onlyFloor in new[] { true, false })
        {
            Sector sector = CreateSector();
            ImmutableArray<AddedFaceGroup> before = sector.Looks.AddedFaces;

            sector.Transform(turn, onlyFloor, static _ => FaceShape.Quad);

            foreach ((AddedFaceGroup old, AddedFaceGroup turned) in before.Zip(sector.Looks.AddedFaces))
            {
                SectorFace face = old.Target.Face;
                bool isTurned = onlyFloor ? face.IsFloor() || face.IsFloorWall() : face.IsCeiling() || face.IsCeilingWall();

                Assert.AreEqual(isTurned ? old.Transform(turn) : old, turned, face.ToString());
            }
        }
    }

    [TestMethod]
    public void WholeRoomEditsKeepTheFaces()
    {
        Room room = CreateRoom();
        ImmutableArray<AddedFaceGroup>[,] before = Groups(room);

        Room copy = RoomCopy.Create(room, _level);
        AssertSame(before, copy, 0, 0);

        RoomArea.Resize(copy, _level, new RectangleInt2(-1, -2, 5, 6), 0, 3072, useFloor: true);
        AssertSame(before, copy, 1, 2);

        Room moved = RoomSplit.Split(room, _level, new RectangleInt2(1, 1, 4, 4));

        for (int x = 1; x < 3; x++)
        {
            for (int z = 1; z < 3; z++)
                AssertGroups(before[x + 1, z + 1], moved.Sectors[x, z].Looks);
        }
    }

    [TestMethod]
    public void AnUndoOfARoomChangeBringsTheFacesBack()
    {
        Room room = CreateRoom();
        ImmutableArray<AddedFaceGroup>[,] before = Groups(room);
        RoomStructureSnapshot snapshot = RoomStructureSnapshot.Capture(_level, [room]);

        foreach (Sector sector in room.Sectors)
            sector.Looks.RemoveAddedFaces(static _ => true);

        snapshot.Restore();
        AssertSame(before, room, 0, 0);
    }

    // The faces of the whole floor rest while the sector has a diagonal step, and the faces of a wall while the wall is not there.
    [TestMethod]
    public void AFaceThatComesBackHasItsAddedFacesAgain()
    {
        Room room = _level.Rooms[0]!;
        Sector sector = room.Sectors[2, 2];
        AddedFaceGroup group = Group("Test", SectorFace.Floor);
        sector.Looks.AddFaces(group);

        sector.Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.BuildGeometry();
        sector.Type = SectorType.Wall;
        room.BuildGeometry();
        sector.Type = SectorType.Floor;
        sector.Floor.DiagonalSplit = DiagonalSplit.None;
        room.BuildGeometry();

        AssertGroups([group], sector.Looks);
        Assert.IsNotNull(PlainFace.Find(room, 2, 2, group.Target));
    }

    [TestMethod]
    public void TheBytesOfAGroupGiveItBack()
    {
        Sector sector = CreateSector();
        LevelTexture[] textures = [new LevelTexture(_level.Settings, "b.png"), _picture];

        foreach (AddedFaceGroup group in sector.Looks.AddedFaces)
        {
            byte[] bytes = AddedFaceGroupBytes.Write(group, texture => Array.IndexOf(textures, texture));

            Assert.AreEqual(group, AddedFaceGroupBytes.Read(bytes, number => textures[number], out bool hasUnknownData));
            Assert.IsFalse(hasUnknownData);

            AddedFaceGroup? without = AddedFaceGroupBytes.Read(bytes, static _ => null, out _);
            Assert.AreEqual(group.WithTextures(static _ => TextureArea.None), without);
        }
    }

    // A later version writes more behind the last value, new flags, and faces that this version does not know. None of that is lost without a word.
    [TestMethod]
    public void WhatALaterVersionWroteIsReportedAsUnknown()
    {
        AddedFaceGroup group = Group("Test", SectorFace.Floor);
        byte[] bytes = AddedFaceGroupBytes.Write(group, static _ => 0);

        Assert.AreEqual(group, AddedFaceGroupBytes.Read([.. bytes, 1], static _ => null, out bool hasUnknownData));
        Assert.IsTrue(hasUnknownData, "More values");

        byte[] withFlag = [.. bytes];
        withFlag[1] |= 0x80;
        Assert.AreEqual(group, AddedFaceGroupBytes.Read(withFlag, static _ => null, out hasUnknownData));
        Assert.IsTrue(hasUnknownData, "A flag");

        byte[] withFace = [.. bytes];
        withFace[2] = (byte)SectorFace.Count;
        Assert.IsNull(AddedFaceGroupBytes.Read(withFace, static _ => null, out hasUnknownData));
        Assert.IsTrue(hasUnknownData, "A face of a sector");

        // The low byte is that of a face that this version knows.
        byte[] withHighFace = [.. bytes];
        withHighFace[3] = 1;
        Assert.IsNull(AddedFaceGroupBytes.Read(withHighFace, static _ => null, out hasUnknownData));
        Assert.IsTrue(hasUnknownData, "A face of a sector above 255");

        byte[] withHalf = [.. bytes];
        withHalf[4] = 3;
        Assert.IsNull(AddedFaceGroupBytes.Read(withHalf, static _ => null, out hasUnknownData));
        Assert.IsTrue(hasUnknownData, "A half");

        byte[] withTurn = AddedFaceGroupBytes.Write(group.Transform(new RectTransformation { QuadrantRotation = 1 }), static _ => 0);
        Assert.AreEqual(1, withTurn[^1]);
        withTurn[^1] = 9;
        Assert.AreEqual(1, AddedFaceGroupBytes.Read(withTurn, static _ => null, out hasUnknownData)?.Turn.QuadrantRotation);
        Assert.IsTrue(hasUnknownData, "A turn");
    }

    // A later version can allow more than this one, such as places outside of the face, or write a value in another way. A known flag with such a value is damage, which a user may save away; with an unknown one the level is not to be saved.
    [TestMethod]
    public void ValuesThatOnlyALaterVersionCanReadAreUnknownAndNotDamaged()
    {
        byte[] bytes = AddedFaceGroupBytes.Write(Group("Test", SectorFace.Floor), static _ => 0);

        // Flags, face and half, two texts with their lengths, and the number of the corners stand before the first place.
        const int place = 2 + 2 + 1 + 5 + 1 + 2;

        Assert.AreEqual(4, bytes[place - 2]);
        bytes[place + 1] = 0x7F;
        Assert.ThrowsException<ArgumentException>(() => AddedFaceGroupBytes.Read(bytes, static _ => null, out _));

        bytes[1] |= 0x01;
        Assert.IsNull(AddedFaceGroupBytes.Read(bytes, static _ => null, out bool hasUnknownData));
        Assert.IsTrue(hasUnknownData, "A place");

        Assert.IsNull(AddedFaceGroupBytes.Read(bytes[..^3], static _ => null, out hasUnknownData));
        Assert.IsTrue(hasUnknownData, "Another order");
    }

    [TestMethod]
    public void AGroupWithoutNameDataAndTurnHasNoTraceOfThem()
    {
        AddedFaceGroup plain = Group("Test", SectorFace.Floor);
        AddedFaceGroup full = Group("Test", SectorFace.Floor, "Name", new AddedFaceData(7, [1, 2]));
        byte[] bytes = AddedFaceGroupBytes.Write(plain, static _ => 0);
        byte[] more = AddedFaceGroupBytes.Write(full.Transform(new RectTransformation { MirrorX = true, QuadrantRotation = 2 }), static _ => 0);

        Assert.AreEqual(2 + 2 + 1 + 5 + 1 + 2 + (4 * 10) + 2 + 9, bytes.Length);
        CollectionAssert.AreEqual(new byte[] { 4, (byte)'N', (byte)'a', (byte)'m', (byte)'e', 6, 7, 0, 0, 0, 2, 0, 0, 0, 1, 2 }, more[bytes.Length..]);
    }

    // Bytes that are cut or changed give a group or one of the errors that say so, never another one.
    [TestMethod]
    public void DamagedBytesAreAnErrorOrAGroup()
    {
        AddedFaceGroup group = _random.Create(new AddedFaceTarget(SectorFace.Floor), [_picture]);
        byte[] bytes = AddedFaceGroupBytes.Write(group, static _ => 0);
        var random = new Random(1);
        int errors = 0;

        for (int i = 0; i < 2000; i++)
        {
            byte[] damaged = i % 2 == 0 ? bytes[..random.Next(bytes.Length)] : [.. bytes];

            if (i % 2 == 1)
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);

            try
            {
                AddedFaceGroupBytes.Read(damaged, _ => _picture, out _);
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or FormatException)
            {
                errors++;
            }
        }

        Assert.IsTrue(errors > 1000, $"{errors} errors");
    }

    private static AddedFaceGroup Group(string extension, SectorFace face, string name = "", AddedFaceData? data = null)
        => new(extension, new AddedFaceTarget(face), [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)], [new(0, 1, 2, 3)]) { Name = name, Data = data };

    private static void AssertGroups(IEnumerable<AddedFaceGroup> expected, SectorLooks looks)
        => CollectionAssert.AreEqual(expected.ToArray(), looks.AddedFaces.ToArray());

    private static ImmutableArray<AddedFaceGroup>[,] Groups(Room room)
    {
        var groups = new ImmutableArray<AddedFaceGroup>[room.NumXSectors, room.NumZSectors];

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
                groups[x, z] = room.Sectors[x, z].Looks.AddedFaces;
        }

        return groups;
    }

    private static void AssertSame(ImmutableArray<AddedFaceGroup>[,] expected, Room room, int offsetX, int offsetZ)
    {
        // The border walls of a room that got larger are new.
        for (int x = 1; x < expected.GetLength(0) - 1; x++)
        {
            for (int z = 1; z < expected.GetLength(1) - 1; z++)
                AssertGroups(expected[x, z], room.Sectors[x + offsetX, z + offsetZ].Looks);
        }
    }

    private Sector CreateSector()
    {
        var sector = new Sector(0, Room.DefaultHeight);
        _random.Fill(sector, [_picture]);

        return sector;
    }

    private Room CreateRoom()
    {
        Room room = new RandomRooms(2, maxSplits: 2).Create(_level, 40, 40);

        foreach (Sector sector in room.Sectors)
            _random.Fill(sector, [_picture]);

        room.BuildGeometry();
        return room;
    }
}
