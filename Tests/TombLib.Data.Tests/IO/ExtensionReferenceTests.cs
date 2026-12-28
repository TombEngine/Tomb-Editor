using System.IO;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;

namespace TombLib.Data.Tests.IO;

/// <summary>
/// The rooms and the objects that extensions name in a level: they are the same ones after the level was saved and opened again, whatever happened to it in between and whether or not the extension was there.
/// </summary>
[TestClass]
public class ExtensionReferenceTests
{
    [TestMethod]
    public void RoomsAndObjectsAreTheSameOnesAfterLoading()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);

        Keep(level, [rooms[2], null, rooms[0], rooms[2]], [.. objects, null]);

        // A level with portals has the order of its objects from the first loading on.
        byte[] file = Save(Load(Save(level)));
        Level loaded = Load(file);

        Assert.AreEqual("Cellar, -, Hall, Cellar", DescribeRooms(loaded));
        Assert.AreEqual("eye, notes, trigger, portal of Hall, -", DescribeObjects(loaded));
        CollectionAssert.AreEqual(new byte[] { 7 }, loaded.ExtensionParts.Find("sample.notes")?.Content.ToArray());
        CollectionAssert.AreEqual(file, Save(loaded));
    }

    [TestMethod]
    public void ALevelWithoutPartsChangesInTheSamePlacesWhenItIsSavedAgain()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);
        byte[] first = Save(level);
        byte[] second = Save(Load(first));

        Keep(level, rooms, objects);

        byte[] withParts = Save(level);

        CollectionAssert.AreEqual(first[..^1], withParts[..(first.Length - 1)]);
        CollectionAssert.AreEqual(second[..^1], Save(Load(withParts))[..(second.Length - 1)]);
    }

    [TestMethod]
    public void WithoutTheExtensionTheyFollowNewNumbers_AndDeletedOnesAreGone()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);

        Keep(level, rooms, objects);

        Level without = Load(Save(level));
        Room hall = without.Rooms[0];
        Room attic = without.Rooms[1];
        Room cellar = without.Rooms[2];

        // The attic goes, a new room gets its number, and the cellar gets another number.
        attic.RemoveObject(without, attic.Objects.Single());
        RemovePortals(without, attic);
        without.Rooms[1] = new Room(without, 5, 5, System.Numerics.Vector3.One, "New");
        without.Rooms[7] = cellar;
        without.Rooms[2] = null;
        hall.AddObject(without, new CameraInstance { LuaName = "newer" });
        cellar.RemoveObject(without, cellar.Triggers.Single());

        Level again = Load(Save(without));

        Assert.AreEqual("Hall, -, Cellar", DescribeRooms(again));
        Assert.AreEqual("eye, -, -, -", DescribeObjects(again));
        Assert.AreSame(again.Rooms[7], FindRooms(again)[2]);
    }

    [TestMethod]
    public void OneThatComesBackIsMeantAgain()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);
        Room hall = rooms[0];

        Keep(level, rooms, objects);
        hall.RemoveObject(level, objects[0]);
        Assert.AreEqual("-, notes, trigger, portal of Hall", DescribeObjects(level));
        Assert.AreEqual("-, notes, trigger, portal of Hall", DescribeObjects(Load(Save(level))));

        hall.AddObject(level, objects[0]);
        Assert.AreEqual("eye, notes, trigger, portal of Hall", DescribeObjects(Load(Save(level))));
    }

    [TestMethod]
    public void TheyFollowARoomThatIsTurned()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);

        Keep(level, rooms, objects);

        IReadOnlyList<Room> turned = level.TransformRooms([rooms[2]], new RectTransformation { QuadrantRotation = 1 });

        Assert.AreNotSame(rooms[2], turned.Single());
        Assert.AreSame(turned.Single(), FindRooms(level)[2]);
        Assert.AreEqual("Hall, Attic, Cellar", DescribeRooms(Load(Save(level))));

        // What an undo does.
        level.Rooms[Array.IndexOf(level.Rooms, turned.Single())] = rooms[2];
        Assert.AreSame(rooms[2], FindRooms(level)[2]);
    }

    [TestMethod]
    public void TheyFollowATriggerThatIsCutWithItsRoom()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);
        Room cellar = rooms[2];

        Keep(level, rooms, objects);
        RoomArea.Resize(cellar, level, new RectangleInt2(0, 0, 4, 4));

        Assert.AreNotSame(objects[2], cellar.Triggers.Single());
        Assert.AreSame(cellar.Triggers.Single(), FindObjects(level)[2]);
        Assert.AreEqual("eye, notes, trigger, portal of Hall", DescribeObjects(Load(Save(level))));
    }

    [TestMethod]
    [DataRow(PortalDirection.WallPositiveX, 7, 2, 7, 4, DisplayName = "A portal that the hole does not touch")]
    [DataRow(PortalDirection.Floor, 1, 1, 6, 6, DisplayName = "A portal around the hole")]
    public void AfterAHoleIsCutIntoItsRoom_APortalIsStillTheOneOfTheOldRoom(PortalDirection direction, int x0, int z0, int x1, int z1)
    {
        Level level = CreateWithPortal(direction, new RectangleInt2(x0, z0, x1, z1), out PortalInstance portal);
        Room hall = portal.Room;

        Keep(level, [], [portal]);
        SplitOff(level, hall, new RectangleInt2(1, 1, 5, 5));

        Assert.AreSame(hall, FindObjects(level).Single()?.Room);
    }

    [TestMethod]
    public void AfterItsRoomWasSplit_APortalMeansOneOfTheTwo_AndIsGoneWhenThatOneIsDeleted()
    {
        Level level = CreateWithPortal(PortalDirection.Floor, new RectangleInt2(1, 1, 6, 6), out PortalInstance portal);
        Room hall = portal.Room;
        PortalInstance opposite = portal.AdjoiningRoom.Portals.Single();

        Keep(level, [], [portal, opposite]);
        SplitOff(level, hall, new RectangleInt2(0, 0, 4, 7));

        PortalInstance left = hall.Portals.Single(static portal => portal.Direction == PortalDirection.Floor);
        Assert.AreSame(left, FindObjects(level)[0]);
        Assert.AreSame(hall, ((PortalInstance?)FindObjects(level)[1])?.AdjoiningRoom);

        hall.RemoveObject(level, left);

        CollectionAssert.AreEqual(new ObjectInstance?[] { null, null }, FindObjects(level));
    }

    [TestMethod]
    public void ARoomThatWasMergedMeansTheOneThatTookItIn()
    {
        Level level = Create(out Room[] rooms, out _);

        Keep(level, rooms, []);

        RoomStructureSnapshot before = RoomStructureSnapshot.Capture(level, rooms);

        level.ReplaceRoomReferences(new Dictionary<Room, Room> { [rooms[2]] = rooms[0] });
        Assert.AreEqual("Hall, Attic, Cellar", DescribeRooms(level), "It is still there.");

        level.Rooms[2] = null;
        Assert.AreEqual("Hall, Attic, Hall", DescribeRooms(Load(Save(level))));

        // After an undo of the merge, a deleted room is gone and does not mean the other one.
        before.Commit();
        before.Restore();
        Assert.AreEqual("Hall, Attic, Cellar", DescribeRooms(level));
        level.Rooms[2] = null;
        Assert.AreEqual("Hall, Attic, -", DescribeRooms(level));
    }

    [TestMethod]
    public void WhatALaterVersionAddsBehindTheListsIsKept()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);

        Keep(level, rooms, objects);

        byte[] file = Save(Load(Save(level)));
        int content = file.AsSpan().LastIndexOf("ExtensionPart"u8) + "ExtensionPart".Length;
        int section = file.AsSpan().LastIndexOf("TeExtensionData"u8) + "TeExtensionData".Length;

        // One value more in the part, whose length and that of the section are one byte here.
        byte[] later = [.. file[..^2], 99, .. file[^2..]];
        later[content]++;
        later[section]++;

        Level loaded = Load(later);

        Assert.AreEqual("Hall, Attic, Cellar", DescribeRooms(loaded));
        CollectionAssert.AreEqual(later, Save(loaded));

        loaded.Rooms[7] = loaded.Rooms[2];
        loaded.Rooms[2] = null;
        Assert.AreEqual(99, Save(loaded)[^3]);
        Assert.AreEqual("Hall, Attic, Cellar", DescribeRooms(Load(Save(loaded))));
    }

    [TestMethod]
    public void NoDamageOfTheListsLosesTheLevel()
    {
        Level level = Create(out Room[] rooms, out ObjectInstance[] objects);

        Keep(level, rooms, objects);

        byte[] file = Save(level);

        for (int i = file.AsSpan().LastIndexOf("ExtensionPart"u8); i < file.Length - 2; i++)
        {
            foreach (byte value in new byte[] { 0, 0x3F, 0x7F, 0x80, 0xFF })
            {
                byte[] damaged = [.. file];
                damaged[i] = value;

                Level loaded = Load(damaged);

                Assert.IsFalse(loaded.Settings.HasUnknownData);
                Assert.AreEqual(3, Load(Save(loaded)).ExistingRooms.Count);
            }
        }
    }

    private static Level Create(out Room[] rooms, out ObjectInstance[] objects)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8, slot: 0);
        RoomBuilder attic = builder.AddRoom("Attic", 8, 8, slot: 1);
        RoomBuilder cellar = builder.AddRoom("Cellar", 8, 8, slot: 2);

        hall.Room.Position = VectorInt3.Zero;
        attic.Room.Position = new VectorInt3(6, 0, 0);
        cellar.Room.Position = new VectorInt3(40, 0, 0);

        ObjectInstance eye = hall.Add(new CameraInstance { LuaName = "eye" });
        ObjectInstance notes = attic.Add(new CameraInstance { LuaName = "notes" });
        ObjectInstance trigger = cellar.Add(new TriggerInstance(new RectangleInt2(1, 1, 5, 5)) { TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(1) });
        Level level = builder.Build();
        var portal = (PortalInstance)hall.Room.AddObject(level, new PortalInstance(new RectangleInt2(7, 2, 7, 4), PortalDirection.WallPositiveX, attic.Room)).First();

        rooms = [hall.Room, attic.Room, cellar.Room];
        objects = [eye, notes, trigger, portal];

        return level;
    }

    private static Level CreateWithPortal(PortalDirection direction, RectangleInt2 area, out PortalInstance portal)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room hall = builder.AddRoom("Hall", 8, 8, slot: 0).Room;
        Room other = builder.AddRoom("Other", 8, 8, slot: 1).Room;

        hall.Position = VectorInt3.Zero;
        other.Position = direction == PortalDirection.Floor ? new VectorInt3(0, -Room.DefaultHeight, 0) : new VectorInt3(6, 0, 0);

        Level level = builder.Build();
        portal = (PortalInstance)hall.AddObject(level, new PortalInstance(area, direction, other)).First();

        return level;
    }

    // What the editor does with the area.
    private static void SplitOff(Level level, Room room, RectangleInt2 area)
    {
        HashSet<Room> neighbors = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];
        Room split = RoomSplit.Split(room, level, area);

        level.AssignRoomToFree(split);
        NeighborPortals.Fixup(level, [room, split], [room, split], ref neighbors);
    }

    private static void RemovePortals(Level level, Room room)
    {
        foreach (PortalInstance portal in room.Portals.ToList())
            room.RemoveObject(level, portal);
    }

    private static void Keep(Level level, Room?[] rooms, ObjectInstance?[] objects)
        => level.ExtensionParts = level.ExtensionParts.With(new ExtensionPart("sample.notes", "Room Notes", 1, new byte[] { 7 })
        {
            Rooms = [.. rooms.Select(static room => new ExtensionReference(room))],
            Objects = [.. objects.Select(static instance => new ExtensionReference(instance))]
        });

    private static Room?[] FindRooms(Level level)
        => [.. (level.ExtensionParts.Find("sample.notes")?.Rooms ?? []).Select(reference => reference.Find<Room>(level.Rooms.Contains))];

    private static ObjectInstance?[] FindObjects(Level level)
        => [.. (level.ExtensionParts.Find("sample.notes")?.Objects ?? []).Select(reference => reference.Find<ObjectInstance>(level.ExistingRooms.SelectMany(static room => room.AnyObjects).Contains))];

    private static string DescribeRooms(Level level)
        => string.Join(", ", FindRooms(level).Select(static room => room?.Name ?? "-"));

    private static string DescribeObjects(Level level)
        => string.Join(", ", FindObjects(level).Select(static instance => instance switch
        {
            CameraInstance camera => camera.LuaName,
            PortalInstance portal => "portal of " + portal.Room.Name,
            TriggerInstance => "trigger",
            _ => "-"
        }));

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);
        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2("test.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
