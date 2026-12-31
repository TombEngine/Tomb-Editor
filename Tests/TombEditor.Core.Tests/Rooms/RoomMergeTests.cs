using System.Linq;
using System.Numerics;
using TombEditor.Rooms;
using TombLib;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Rooms;

[TestClass]
public sealed class RoomMergeTests
{
    private const int Size = 6;

    private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

    [TestMethod]
    public void TheFirstRoomIsKept_UnlessAnotherHasAFlipRoom()
    {
        Room first = AddRoom(0, 0);
        Room second = AddRoom(1, Size - 2);

        Assert.AreSame(first, new RoomMerge([first, second]).Kept);

        Room flip = AddRoom(2, Size - 2);

        second.AlternateRoom = flip;
        flip.AlternateBaseRoom = second;

        var merge = new RoomMerge([first, flip]);

        Assert.AreSame(second, merge.Kept);
        CollectionAssert.AreEqual(new[] { first, second }, merge.Rooms.ToArray());
    }

    [TestMethod]
    public void RoomsThatShareABorderWallDoNotOverlap()
    {
        var merge = new RoomMerge([AddRoom(0, 0), AddRoom(1, Size - 2)]);

        Assert.IsFalse(merge.Overlaps);
        Assert.AreEqual(new VectorInt2((2 * Size) - 2, Size), merge.Size);
        Assert.IsTrue(new RoomMerge([AddRoom(0, 0), AddRoom(1, Size - 3)]).Overlaps);
    }

    [TestMethod]
    public void TheKeptRoomGetsTheSectorsTheObjectsAndTheTriggersOfTheOther()
    {
        Room kept = AddRoom(0, 0);
        Room merged = AddRoom(1, Size - 2, 512);
        Room other = AddRoom(2, 40);
        var camera = new CameraInstance { Position = new Vector3(1536.0f, 0.0f, 2560.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.FlipEffect, Timer = merged };

        merged.Sectors[2, 3].Floor.SetHeight(256);
        merged.Sectors[Size - 1, 3].SetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZn, -512);
        merged.AddObject(_level, camera);
        other.AddObject(_level, trigger);
        kept.AddObject(_level, new PortalInstance(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, merged));

        var merge = new RoomMerge([kept, merged]);
        var changed = merge.Run(_level);

        Assert.AreEqual(new VectorInt2((2 * Size) - 2, Size), kept.SectorSize);
        Assert.AreEqual(kept.SectorSize, merge.Size);
        Assert.AreEqual(0, kept.Portals.Count(), "The portal between the rooms is gone.");
        Assert.IsTrue(changed.Contains(kept));
        Assert.AreEqual(256 + 512, kept.Sectors[Size - 2 + 2, 3].Floor.Max, "A floor keeps its height in the level.");
        Assert.AreEqual(0, kept.Sectors[2, 3].Floor.Max);
        Assert.AreEqual(0, kept.Sectors[(2 * Size) - 3, 3].GetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZn), "The split of the border wall came along, 512 higher.");
        Assert.AreSame(kept, camera.Room);
        Assert.AreEqual(new Vector3(1536.0f + (1024.0f * (Size - 2)), 512.0f, 2560.0f), camera.Position);
        CollectionAssert.AreEqual(new[] { other }, merge.PointTriggersAtKeptRoom(_level).ToArray());
        Assert.AreSame(kept, trigger.Timer);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatExtensionsKeepStillMeansTheObjectsOfBothRooms(bool withFlipRoom)
    {
        Room kept = AddRoom(0, 0);
        Room merged = AddRoom(1, Size - 2);
        Room third = AddRoom(2, 2 * (Size - 2));

        if (withFlipRoom)
        {
            Room flip = AddRoom(3, 0);

            kept.AlternateRoom = flip;
            kept.AlternateGroup = 1;
            flip.AlternateBaseRoom = kept;
            flip.AlternateGroup = 1;
        }

        var inKept = new TriggerInstance(new RectangleInt2(2, 2, 2, 2));
        var inMerged = new TriggerInstance(new RectangleInt2(2, 2, 3, 3));
        var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(3, 2) };
        var camera = new CameraInstance { Position = new Vector3(1536.0f, 0.0f, 2560.0f) };

        kept.AddObject(_level, inKept);
        merged.AddObject(_level, inMerged);
        merged.AddObject(_level, ghost);
        merged.AddObject(_level, camera);

        ObjectInstance[] objects =
        [
            inKept, inMerged, ghost, camera,
            .. merged.AddObject(_level, new PortalInstance(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, third))
        ];

        string before = string.Join(", ", objects.Select(static instance => instance.GetType().Name));

        _level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Notes", 1, new byte[1]) { Objects = [.. objects.Select(static instance => new ExtensionReference(instance))] });

        var merge = new RoomMerge([kept, merged]);

        merge.Run(_level);
        merge.PointTriggersAtKeptRoom(_level);
        _level.DeleteRoomWithAlternate(merged);

        ObjectInstance?[] found = [.. _level.ExtensionParts.Find("sample.notes")!.Objects.Select(reference
            => reference.Find<ObjectInstance>(_level.ExistingRooms.SelectMany(static room => room.AnyObjects).Contains))];

        Assert.AreEqual(before, string.Join(", ", found.Select(static instance => instance?.GetType().Name ?? "gone")));
        Assert.IsTrue(found[..^1].All(instance => instance?.Room == kept), "Not the ones of the flip room.");
        Assert.AreEqual(new RectangleInt2(Size, 2, Size + 1, 3), ((TriggerInstance)found[1]!).Area);
        Assert.AreSame(third, found[^1]?.Room);
    }

    [TestMethod]
    public void APortalThatIsWiderThanTheOtherRoomGoesWhole()
    {
        Room kept = AddRoom(0, 0);
        Room merged = AddRoom(1, Size - 2);

        merged.Position = new VectorInt3(Size - 2, 0, 2);

        // The sector at Z 2 leads to a corner of the border walls of the other room, which is no sector of the merged room.
        kept.AddObject(_level, new PortalInstance(new RectangleInt2(Size - 1, 2, Size - 1, Size - 2), PortalDirection.WallPositiveX, merged));

        var changed = new RoomMerge([kept, merged]).Run(_level);

        Assert.AreEqual(0, kept.Portals.Count(), "A portal to a room that is gone would be left.");
        Assert.AreEqual(0, merged.Portals.Count());
        Assert.IsTrue(changed.Contains(kept));
    }

    [TestMethod]
    public void AFloorPortalBetweenMergedRoomsGoes_AndSoDoesTheOneOfTheFlipRoom()
    {
        Room upper = AddRoom(0, 0, 3072);
        Room lower = AddRoom(1, 0);
        Room flip = AddRoom(2, 0);

        lower.AlternateRoom = flip;
        lower.AlternateGroup = 1;
        flip.AlternateBaseRoom = lower;
        flip.AlternateGroup = 1;
        upper.AddObject(_level, new PortalInstance(new RectangleInt2(2, 2, 3, 3), PortalDirection.Floor, lower));

        Assert.AreEqual(1, upper.Portals.Count());
        Assert.AreEqual(1, flip.Portals.Count(), "The flip room has a portal of its own, to the base room of the pair.");

        new RoomMerge([upper, flip]).Run(_level);

        Assert.AreEqual(0, lower.Portals.Count(), "The kept room would lead to itself.");
        Assert.AreEqual(0, flip.Portals.Count(), "The flip room would lead to the merged room.");
    }

    // Each room keeps the faces that are added to its own floors and walls, also on a wall that has no texture, and to the wall of the border that belongs to the neighbor.
    [TestMethod]
    public void TheAddedFacesOfBothRoomsComeAlong()
    {
        Room kept = AddRoom(0, 0);
        Room merged = AddRoom(1, Size - 2);

        AddedFaceGroup floor = Group("floor", SectorFace.Floor);
        AddedFaceGroup side = Group("side", SectorFace.Wall_PositiveX_Middle);
        AddedFaceGroup far = Group("far", SectorFace.Wall_NegativeX_Middle);

        kept.Sectors[2, 2].Looks.AddFaces(floor);
        kept.Sectors[Size - 1, 2].Looks.AddFaces(far);
        merged.Sectors[2, 2].Looks.AddFaces(floor);
        merged.Sectors[0, 3].Looks.AddFaces(side);
        merged.Sectors[Size - 1, 3].Looks.AddFaces(far);

        new RoomMerge([kept, merged]).Run(_level);

        (int X, int Z, string Group)[] found =
        [
            .. from x in Enumerable.Range(0, kept.NumXSectors)
               from z in Enumerable.Range(0, kept.NumZSectors)
               from @group in kept.Sectors[x, z].Looks.AddedFaces
               select (x, z, @group.ExtensionId)
        ];

        CollectionAssert.AreEquivalent(new[] { (2, 2, "floor"), (Size - 1, 2, "far"), (Size, 2, "floor"), (Size - 2, 3, "side"), ((2 * Size) - 3, 3, "far") }, found);

        static AddedFaceGroup Group(string extension, SectorFace face)
            => new(extension, new AddedFaceTarget(face), [new(0, 0), new(0, 1024), new(1024, 1024)], [new(0, 1, 2)]);
    }

    private Room AddRoom(int slot, int x, int y = 0)
    {
        var room = new Room(_level, Size, Size, Vector3.One, $"Room {slot}") { Position = new VectorInt3(x, y, 0) };

        _level.Rooms[slot] = room;

        return room;
    }
}
