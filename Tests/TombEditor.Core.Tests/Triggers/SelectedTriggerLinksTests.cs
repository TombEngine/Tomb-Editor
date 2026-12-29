using System.Linq;
using System.Numerics;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Triggers;

/// <summary>When the links of the selection are found again.</summary>
[TestClass]
public sealed class SelectedTriggerLinksTests
{
    [TestMethod]
    public void TheLinksAreKeptUntilTheLevelOrTheSelectionChanges()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var door = new MoveableInstance { Position = new Vector3(4608.0f, 0.0f, 4608.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { Target = door };
        room.AddObject(level, door);
        room.AddObject(level, trigger);

        using var rig = new DocumentsRig(level);
        var links = new SelectedTriggerLinks();

        rig.Selection.SelectObject(door);
        IReadOnlyList<TriggerLink> found = links.Get(rig.Document, rig.Selection);

        Assert.AreEqual(1, found.Count);
        Assert.AreSame(found, links.Get(rig.Document, rig.Selection));

        door.Position += new Vector3(1024.0f, 0.0f, 0.0f);
        rig.Document.MarkChanged();
        Assert.AreEqual(door.WorldPosition, links.Get(rig.Document, rig.Selection).Single().To);

        room.RemoveObject(level, trigger);
        rig.Document.MarkChanged();
        Assert.AreEqual(0, links.Get(rig.Document, rig.Selection).Count);

        room.AddObject(level, trigger);
        rig.Document.MarkChanged();
        Assert.AreEqual(1, links.Get(rig.Document, rig.Selection).Count);

        rig.Selection.SelectObject(null);
        links.Forget();
        Assert.AreEqual(0, links.Get(rig.Document, rig.Selection).Count);
    }

    [TestMethod]
    public void EveryTriggerOnTheSelectedSectorsHasItsLinksOnce()
    {
        Level level = Level.CreateSimpleLevel();
        MoveableInstance door = Place(level.Rooms[0], 4608.0f);
        MoveableInstance lamp = Place(level.Rooms[0], 6656.0f);
        TriggerInstance wide = Trigger(level.Rooms[0], new RectangleInt2(1, 1, 3, 3), door);
        Trigger(level.Rooms[0], new RectangleInt2(2, 2, 2, 2), lamp);

        using var rig = new DocumentsRig(level);

        Assert.AreEqual(0, Find(rig).Count, "Nothing is selected.");

        // The line starts where it does for the selected trigger, also when only a corner of the trigger is selected.
        rig.Selection.SelectObject(wide);
        TriggerLink ofWide = Find(rig).Single();
        rig.Selection.SelectObject(null);
        Select(rig, new RectangleInt2(3, 3, 5, 5));
        Assert.AreEqual(ofWide, Find(rig).Single());

        Select(rig, new RectangleInt2(1, 1, 1, 3));
        Assert.AreEqual(ofWide, Find(rig).Single(), "One trigger on three of the sectors.");

        Select(rig, new RectangleInt2(2, 2, 2, 2));
        CollectionAssert.AreEquivalent(new[] { door.WorldPosition, lamp.WorldPosition }, Find(rig).Select(static link => link.To).ToArray());

        Select(rig, new RectangleInt2(5, 5, 6, 6));
        Assert.AreEqual(0, Find(rig).Count, "No trigger.");

        Select(rig, new RectangleInt2(0, 0, 40, 40));
        Assert.AreEqual(2, Find(rig).Count, "The selection is larger than the room.");
    }

    [TestMethod]
    public void WhatWasSelectedLastDecides()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, 4608.0f);
        MoveableInstance lamp = Place(room, 6656.0f);
        MoveableInstance other = Place(room, 8704.0f);
        TriggerInstance ofDoor = Trigger(room, new RectangleInt2(1, 1, 1, 1), door);
        TriggerInstance ofLamp = Trigger(room, new RectangleInt2(5, 5, 5, 5), lamp);
        var sectorOfDoor = new RectangleInt2(1, 1, 1, 1);

        using var rig = new DocumentsRig(level);

        foreach (ObjectInstance selected in new ObjectInstance[] { lamp, ofLamp })
        {
            // The object after the sectors, and the same sectors again while the object stays selected.
            Select(rig, sectorOfDoor);
            rig.Selection.SelectObject(selected);
            Assert.AreEqual(lamp.WorldPosition, Find(rig).Single().To, $"{selected}");

            Select(rig, sectorOfDoor);
            Assert.AreSame(selected, rig.Selection.Object);
            Assert.AreEqual(door.WorldPosition, Find(rig).Single().To, $"{selected}");

            // The same object again, and then its end.
            rig.Selection.SelectObject(selected);
            Assert.AreEqual(lamp.WorldPosition, Find(rig).Single().To, $"{selected}");

            rig.Selection.SelectObject(null);
            Assert.AreEqual(door.WorldPosition, Find(rig).Single().To, $"{selected}");

            rig.Selection.SelectObject(selected);
            rig.Selection.Forget(selected);
            Assert.AreEqual(door.WorldPosition, Find(rig).Single().To, $"{selected}");

            // Without sectors the object is what is left.
            rig.Selection.SelectObject(selected);
            Select(rig, sectorOfDoor);
            rig.Selection.ClearSectors();
            Assert.AreEqual(lamp.WorldPosition, Find(rig).Single().To, $"{selected}");
        }

        // A trigger after an object, with older sectors.
        Select(rig, sectorOfDoor);
        rig.Selection.SelectObject(other);
        Assert.AreEqual(0, Find(rig).Count, "The object has no trigger.");
        rig.Selection.SelectObject(ofLamp);
        Assert.AreEqual(lamp.WorldPosition, Find(rig).Single().To);

        // A trigger whose own sectors are selected first stays a selected trigger.
        Trigger(room, new RectangleInt2(1, 1, 1, 1), lamp);
        Select(rig, sectorOfDoor);
        Assert.AreEqual(2, Find(rig).Count);
        rig.Selection.SelectObject(ofDoor);
        Assert.AreEqual(door.WorldPosition, Find(rig).Single().To);
    }

    [TestMethod]
    public void TheLinksOfTheSectorsFollowATriggerThatIsMovedOrDeleted()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, 4608.0f);
        TriggerInstance trigger = Trigger(room, new RectangleInt2(1, 1, 1, 1), door);

        using var rig = new DocumentsRig(level);
        var links = new SelectedTriggerLinks();

        Select(rig, new RectangleInt2(1, 1, 2, 2));
        IReadOnlyList<TriggerLink> found = links.Get(rig.Document, rig.Selection);
        Assert.AreEqual(1536.0f, found.Single().From.X);
        Assert.AreSame(found, links.Get(rig.Document, rig.Selection), "Nothing is searched while nothing changes.");

        room.RemoveObject(level, trigger);
        Trigger(room, new RectangleInt2(2, 2, 2, 2), door);
        rig.Document.MarkChanged();
        Assert.AreEqual(2560.0f, links.Get(rig.Document, rig.Selection).Single().From.X);

        room.RemoveObject(level, room.Triggers.Single());
        rig.Document.MarkChanged();
        Assert.AreEqual(0, links.Get(rig.Document, rig.Selection).Count);
    }

    [TestMethod]
    public void OnlyTheTriggersOfTheSelectedVersionOfAFlippedRoomCount()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        Room flipped = level.Rooms[1] = new Room(level, 20, 20, Vector3.One, "Flipped") { WorldPos = room.WorldPos };
        (room.AlternateRoom, flipped.AlternateBaseRoom, room.AlternateGroup, flipped.AlternateGroup) = (flipped, room, 1, 1);

        MoveableInstance door = Place(room, 4608.0f);
        MoveableInstance lamp = Place(flipped, 6656.0f);
        Trigger(room, new RectangleInt2(1, 1, 1, 1), door);
        Trigger(flipped, new RectangleInt2(1, 1, 1, 1), lamp);

        using var rig = new DocumentsRig(level);

        foreach ((Room shown, MoveableInstance target) in new[] { (room, door), (flipped, lamp) })
        {
            rig.Selection.SelectRooms([shown]);
            Assert.AreEqual(0, Find(rig).Count, "Another room has no selected sectors.");

            Select(rig, new RectangleInt2(1, 1, 1, 1));
            Assert.AreEqual(target.WorldPosition, Find(rig).Single().To);
        }
    }

    private static IReadOnlyList<TriggerLink> Find(DocumentsRig rig)
        => new SelectedTriggerLinks().Get(rig.Document, rig.Selection);

    private static void Select(DocumentsRig rig, RectangleInt2 sectors)
        => rig.Selection.SelectSectors(new SectorSelection { Region = sectors });

    private static MoveableInstance Place(Room room, float x)
    {
        var instance = new MoveableInstance { Position = new Vector3(x, 0.0f, 4608.0f) };
        room.AddObject(room.Level, instance);
        return instance;
    }

    private static TriggerInstance Trigger(Room room, RectangleInt2 area, ITriggerParameter target)
    {
        var trigger = new TriggerInstance(area) { Target = target };
        room.AddObject(room.Level, trigger);
        return trigger;
    }
}
