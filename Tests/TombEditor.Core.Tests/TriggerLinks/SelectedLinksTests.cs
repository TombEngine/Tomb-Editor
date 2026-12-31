using System.Numerics;
using TombEditor.Documents;
using TombLib;
using TombLib.LevelData;
using static TombEditor.Tests.TriggerLinks.LinkIndexTests;
using static TombEditor.Tests.TriggerLinks.LinkRig;

namespace TombEditor.Tests.TriggerLinks;

/// <summary>Whose links the user sees: those of the objects, or those of the triggers on the sectors.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SelectedLinksTests
{
    private static readonly RectangleInt2 s_sector = new(1, 1, 1, 1);

    [TestMethod]
    public void AGroupHasTheLinksOfItsObjects_AndTwoTriggersOfTheSameSectorsHaveOne()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance first = Place(room, new MoveableInstance());
        MoveableInstance second = Place(room, new MoveableInstance(), x: 7000.0f);
        TriggerInstance ofFirst = Trigger(room, s_sector, first);
        TriggerInstance ofSecond = Trigger(room, s_sector, second);

        Trigger(room, s_sector, first);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(first), (ofFirst, first));
        AssertLinks(rig.Find(first, second), (ofFirst, first), (ofSecond, second));
    }

    [TestMethod]
    public void EveryTriggerOnTheSelectedSectorsHasItsLinksOnce()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance());
        MoveableInstance lamp = Place(room, new MoveableInstance(), x: 6656.0f);
        TriggerInstance wide = Trigger(room, new RectangleInt2(1, 1, 3, 3), door);
        TriggerInstance small = Trigger(room, new RectangleInt2(2, 2, 2, 2), lamp);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(new RectangleInt2(3, 3, 5, 5)), (wide, door));
        AssertLinks(rig.Find(new RectangleInt2(1, 1, 1, 3)), (wide, door));
        AssertLinks(rig.Find(new RectangleInt2(2, 2, 2, 2)), (wide, door), (small, lamp));
        AssertLinks(rig.Find(new RectangleInt2(5, 5, 6, 6)));
        AssertLinks(rig.Find(new RectangleInt2(0, 0, 40, 40)), (wide, door), (small, lamp));

        rig.Selection.ClearSectors();
        AssertLinks(rig.Links);
    }

    [TestMethod]
    public void WhatWasSelectedLastDecides()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        MoveableInstance door = Place(room, new MoveableInstance());
        MoveableInstance lamp = Place(room, new MoveableInstance(), x: 6656.0f);
        MoveableInstance other = Place(room, new MoveableInstance(), x: 8704.0f);
        TriggerInstance ofDoor = Trigger(room, s_sector, door);
        TriggerInstance ofLamp = Trigger(room, new RectangleInt2(5, 5, 5, 5), lamp);
        TriggerInstance onDoor = Trigger(room, s_sector, other);

        onDoor.Target = null;

        using var rig = new LinkRig(level);

        foreach (ObjectInstance selected in new ObjectInstance[] { lamp, ofLamp })
        {
            // The object after the sectors, and the same sectors again while the object stays selected.
            AssertLinks(rig.Find(s_sector), (ofDoor, door));
            AssertLinks(rig.Find(selected), (ofLamp, lamp));
            AssertLinks(rig.Find(s_sector), (ofDoor, door));
            Assert.AreSame(selected, rig.Selection.Object);

            // The same object again, and then its end.
            AssertLinks(rig.Find(selected), (ofLamp, lamp));
            AssertLinks(rig.Find(), (ofDoor, door));

            AssertLinks(rig.Find(selected), (ofLamp, lamp));
            rig.Selection.Forget(selected);
            AssertLinks(rig.Links, (ofDoor, door));

            // Without sectors the object is what is left.
            AssertLinks(rig.Find(selected), (ofLamp, lamp));
            AssertLinks(rig.Find(s_sector), (ofDoor, door));
            rig.Selection.ClearSectors();
            AssertLinks(rig.Links, (ofLamp, lamp));
        }

        AssertLinks(rig.Find(s_sector), (ofDoor, door));
        AssertLinks(rig.Find(other));

        // A trigger whose own sectors are selected first stays a selected trigger.
        onDoor.Target = lamp;
        rig.Document.AnnounceObjectChange(onDoor, ObjectChangeType.Change);
        AssertLinks(rig.Find(s_sector), (ofDoor, door), (onDoor, lamp));
        AssertLinks(rig.Find(ofDoor), (ofDoor, door));
    }

    [TestMethod]
    public void OnlyTheTriggersOfTheSelectedVersionOfAFlippedRoomCount()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        Room flipped = level.Rooms[1] = new Room(level, 20, 20, Vector3.One, "Flipped") { WorldPos = room.WorldPos };
        (room.AlternateRoom, flipped.AlternateBaseRoom, room.AlternateGroup, flipped.AlternateGroup) = (flipped, room, 1, 1);

        MoveableInstance door = Place(room, new MoveableInstance());
        MoveableInstance lamp = Place(flipped, new MoveableInstance(), x: 6656.0f);
        TriggerInstance ofDoor = Trigger(room, s_sector, door);
        TriggerInstance ofLamp = Trigger(flipped, s_sector, lamp);

        using var rig = new LinkRig(level);

        foreach ((Room shown, TriggerInstance trigger, MoveableInstance target) in new[] { (room, ofDoor, door), (flipped, ofLamp, lamp) })
        {
            rig.Selection.SelectRooms([shown]);
            AssertLinks(rig.Links);
            AssertLinks(rig.Find(s_sector), (trigger, target));
        }
    }
}
