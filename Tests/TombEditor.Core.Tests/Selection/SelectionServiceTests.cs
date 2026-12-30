using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Composition;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Selection;

/// <summary>
/// The selection of a level session: the room it starts with, what it holds, what it announces on the messenger, the sectors that a change of the rooms clears in the same step,
/// the objects that leave the level, and what it does once its session ended.
/// </summary>
[TestClass]
public sealed class SelectionServiceTests
{
    private static readonly SectorSelection s_area = Area(1, 1, 3, 2);
    private static readonly SectorSelection s_otherArea = Area(4, 4, 4, 6);

    [TestMethod]
    public void ASessionStartsWithTheRoomThatTheLevelKeptAsLastSelected_AndNothingElse()
    {
        using var rig = new Rig(rooms: 3, lastSelected: 2);

        CollectionAssert.AreEqual(new[] { rig.Level.Rooms[2] }, rig.Selection.Rooms.ToArray());
        Assert.AreSame(rig.Level.Rooms[2], rig.Selection.Room);
        Assert.IsNull(rig.Selection.Object);
        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
        Assert.AreEqual(LastSelectionType.None, rig.Selection.LastKind);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    [DataRow(-1)]
    public void ASessionStartsWithTheFirstRoom_WhenTheLastSelectedRoomIsGone(int lastSelected)
    {
        using var rig = new Rig(rooms: 3, lastSelected: lastSelected, removeRoom: 1);

        Assert.AreSame(rig.Level.Rooms[0], rig.Selection.Room);
    }

    [TestMethod]
    public void AnotherRoomClearsTheSectorsInTheSameStep_AndAnnouncesTheRoomsFirst()
    {
        using var rig = new Rig(rooms: 2);
        Room first = rig.Level.Rooms[0];
        Room second = rig.Level.Rooms[1];
        var seen = new List<string>();

        rig.Selection.SelectSectors(s_area);
        rig.Messenger.Register<List<string>, RoomSelectionChangedMessage>(seen, (log, message) =>
            log.Add($"rooms {message.Previous.Count}->{message.Current.Count} sectors {(rig.Selection.Sectors == SectorSelection.None ? "none" : "kept")}"));
        rig.Messenger.Register<List<string>, SectorSelectionChangedMessage>(seen, static (log, message) => log.Add($"sectors {message.Previous.Valid}->{message.Current.Valid}"));

        rig.Selection.SelectRooms([second, first]);

        CollectionAssert.AreEqual(new[] { "rooms 1->2 sectors none", "sectors True->False" }, seen);
        CollectionAssert.AreEqual(new[] { second, first }, rig.Selection.Rooms.ToArray());
        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind, "Clearing the sectors with the rooms leaves the last selection as it was.");
    }

    [TestMethod]
    public void TheSameRoomsAgainSendNothing_ButTheSameRoomsInAnotherOrderAreAnotherSelection()
    {
        using var rig = new Rig(rooms: 2);
        Room first = rig.Level.Rooms[0];
        Room second = rig.Level.Rooms[1];
        List<RoomSelectionChangedMessage> changes = rig.Record<RoomSelectionChangedMessage>();
        List<SectorSelectionChangedMessage> sectors = rig.Record<SectorSelectionChangedMessage>();

        rig.Selection.SelectRooms([first]);
        rig.Selection.SelectRooms([first, second]);
        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectRooms([first, second]);
        rig.Selection.SelectRooms([second, first]);

        Assert.AreEqual(2, changes.Count);
        CollectionAssert.AreEqual(new[] { first }, changes[0].Previous.ToArray());
        CollectionAssert.AreEqual(new[] { first, second }, changes[0].Current.ToArray());
        CollectionAssert.AreEqual(new[] { second, first }, changes[1].Current.ToArray());
        Assert.AreEqual(2, sectors.Count, "The sectors were selected once and cleared once, by the change of the order.");
        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
    }

    [TestMethod]
    public void ARoomListMustHoldRooms_EachOnce()
    {
        using var rig = new Rig(rooms: 2);
        Room first = rig.Level.Rooms[0];

        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([first, null!]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectRooms([first, first]));
        Assert.AreSame(first, rig.Selection.Room);
    }

    [TestMethod]
    public void TheStartRoomIsTheOneThatTheLevelSettingsKeepWhenItIsSelected()
    {
        using var rig = new Rig(rooms: 3);

        rig.Level.Settings.LastSelectedRoom = 2;
        rig.Selection.SelectStartRoom();

        Assert.AreSame(rig.Level.Rooms[2], rig.Selection.Room);

        rig.Level.Rooms[2] = null;
        rig.Selection.SelectStartRoom();

        Assert.AreSame(rig.Level.Rooms[0], rig.Selection.Room);
    }

    [TestMethod]
    public void TheRoomSelectedBeforeIsKeptByItsPlaceInTheLevel_AndTheLevelKeepsTheSelectedRoomToOpenWith()
    {
        using var rig = new Rig(rooms: 3, lastSelected: 7);
        Room first = rig.Level.Rooms[0];
        Room second = rig.Level.Rooms[1];
        Room third = rig.Level.Rooms[2];

        Assert.AreEqual(0, rig.Level.Settings.LastSelectedRoom, "A level whose kept room is gone opens with its first room and keeps that one.");
        Assert.AreSame(first, rig.Selection.PreviousRoom, "Before another room is selected, the first place of the level counts.");

        rig.Selection.SelectRooms([second]);
        rig.Selection.SelectRooms([third, second]);

        Assert.AreSame(second, rig.Selection.PreviousRoom);
        Assert.AreEqual(2, rig.Level.Settings.LastSelectedRoom);

        rig.Level.Rooms[1] = null;

        Assert.IsNull(rig.Selection.PreviousRoom, "The place of the room selected before is empty now.");
    }

    [TestMethod]
    public void EveryChangeOfTheObjectIsAnnouncedOnce_AndASpatialObjectBecomesTheLastSelectionEveryTime()
    {
        using var rig = new Rig();
        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();
        SinkInstance sink = rig.AddSink();

        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectObject(sink);
        rig.Selection.SelectSectors(s_area);

        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind);

        rig.Selection.SelectObject(sink);

        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind, "Selecting the same object again makes it the target of the next raise.");
        Assert.AreEqual(s_area, rig.Selection.Sectors, "Selecting an object leaves the sectors selected.");

        rig.Selection.SelectObject(null);

        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, sink), new ObjectSelectionChangedMessage(sink, null) }, changes);
        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind, "Selecting no object leaves the last selection as it was.");
    }

    [TestMethod]
    public void ATriggerAfterTheSectorsIsTheLastSelection()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1));
        sink.Room.AddObject(sink.Room.Level, trigger);

        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectObject(trigger);
        Assert.AreEqual(LastSelectionType.ObjectAfterSector, rig.Selection.LastKind);

        rig.Selection.SelectSectors(s_area);
        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind);

        rig.Selection.SelectObject(sink);
        rig.Selection.SelectObject(trigger);
        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind, "The sectors were not the last selection before the trigger.");
    }

    [TestMethod]
    public void AChangeOfTheLastSelectionAloneIsAnnouncedOnce()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        List<LastSelectionKindChangedMessage> changes = rig.Record<LastSelectionKindChangedMessage>();

        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectObject(sink);
        Assert.AreEqual(0, changes.Count, "The sectors and the object have messages of their own.");

        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectObject(sink);
        rig.Selection.NoteObjectSelected();
        CollectionAssert.AreEqual(new LastSelectionKindChangedMessage[] { new(LastSelectionType.Sector), new(LastSelectionType.SpatialObject) }, changes);
    }

    [TestMethod]
    public void AnObjectOutsideOfARoomCannotBeSelected()
    {
        using var rig = new Rig();

        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectObject(new SinkInstance()));
        Assert.IsNull(rig.Selection.Object);
    }

    [TestMethod]
    public void AnObjectOfAnotherLevelCannotBeSelected_AndTheSelectionStays()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        var stranger = new SinkInstance();
        Level otherLevel = Level.CreateSimpleLevel();

        otherLevel.Rooms[0].AddObject(otherLevel, stranger);
        rig.Selection.SelectObject(sink);

        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectObject(stranger));
        Assert.AreSame(sink, rig.Selection.Object);
    }

    [TestMethod]
    public void ARemovedObjectIsDeselected_AndOtherRemovalsLeaveTheSelection()
    {
        using var rig = new Rig();
        SinkInstance selected = rig.AddSink();
        SinkInstance other = rig.AddSink();

        rig.Selection.SelectObject(selected);
        rig.Selection.Forget(other);

        Assert.AreSame(selected, rig.Selection.Object);

        rig.Selection.Forget(selected);

        Assert.IsNull(rig.Selection.Object);
    }

    [TestMethod]
    public void ARemovedObjectLeavesTheSelectedGroup_AndTheLastMemberIsSelectedAsItself()
    {
        using var rig = new Rig();
        MoveableInstance first = rig.AddMoveable();
        MoveableInstance second = rig.AddMoveable();
        SinkInstance sink = rig.AddSink();
        var group = new ObjectGroup([first, second, sink]);
        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();

        rig.Selection.SelectObject(group);
        rig.Selection.SelectSectors(s_area);
        rig.Selection.Forget(first);

        Assert.AreSame(group, rig.Selection.Object);
        CollectionAssert.AreEquivalent(new PositionBasedObjectInstance[] { second, sink }, group.ToArray());

        rig.Selection.Forget(sink);

        Assert.AreSame(second, rig.Selection.Object, "One object is selected as itself, not as a group of one.");
        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind, "Nothing was picked, so the sectors stay the target of the next raise.");

        rig.Selection.Forget(second);

        Assert.IsNull(rig.Selection.Object);
        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, group), new(group, second), new(second, null) }, changes);
    }

    [TestMethod]
    public void WhatTakesThePlaceOfASelectedObject_IsSelected_BesideTheOthers()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        GhostBlockInstance[] ghosts = [rig.AddGhostBlock(2), rig.AddGhostBlock(3), rig.AddGhostBlock(4)];

        rig.Selection.SelectObjects([sink, ghosts[0]]);
        rig.Selection.SelectSectors(s_area);
        rig.Selection.Replace(ghosts[1], ghosts[2]);
        rig.Selection.Replace(ghosts[0], ghosts[1]);

        CollectionAssert.AreEqual(new ObjectInstance[] { sink, ghosts[1] }, rig.Selection.Objects.ToArray());
        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind, "Nothing was picked.");

        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();

        rig.Selection.SelectObject(ghosts[1]);
        rig.Selection.Replace(ghosts[1], ghosts[2]);

        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(sink, ghosts[1]), new(ghosts[1], ghosts[2]) }, changes);
    }

    [TestMethod]
    public void TheLastMemberOfAGroupKeepsTheObjectsBesideIt()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        SinkInstance second = rig.AddSink();
        GhostBlockInstance ghost = rig.AddGhostBlock(2);

        rig.Selection.SelectObjects([first, second, ghost]);
        rig.Selection.Forget(first);

        CollectionAssert.AreEqual(new ObjectInstance[] { second, ghost }, rig.Selection.Objects.ToArray());
    }

    [TestMethod]
    public void AMemberThatLeftItsRoomBeforeItsRemovalIsAnnouncedIsNotSelected()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        SinkInstance second = rig.AddSink();
        var group = new ObjectGroup([first, second]);
        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();

        rig.Selection.SelectObject(group);
        first.Room!.RemoveObject(rig.Level, first);
        second.Room!.RemoveObject(rig.Level, second);
        rig.Selection.Forget(first);
        rig.Selection.Forget(second);

        Assert.IsNull(rig.Selection.Object);
        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, group), new(group, null) }, changes);
    }

    [TestMethod]
    public void SeveralObjectsAreOneGroupWithTheFirstAsItsRoot_OneAloneIsItself_AndNoneDeselects()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        MoveableInstance second = rig.AddMoveable();
        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();

        rig.Selection.SelectObjects([second, first]);

        var group = (ObjectGroup)rig.Selection.Object!;
        Assert.AreSame(second, group.RootObject);
        CollectionAssert.AreEquivalent(new PositionBasedObjectInstance[] { first, second }, group.ToArray());
        CollectionAssert.AreEqual(new ObjectInstance[] { group }, rig.Selection.Objects.ToArray(), "A group is one entry.");
        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind);

        rig.Selection.SelectObjects([first, second]);

        Assert.AreSame(group, rig.Selection.Object, "The same objects again are no other selection.");
        Assert.AreEqual(1, changes.Count);

        rig.Selection.SelectObjects([first]);

        Assert.AreSame(first, rig.Selection.Object);

        rig.Selection.SelectObjects([]);

        Assert.IsNull(rig.Selection.Object);
        Assert.AreEqual(0, rig.Selection.Objects.Count);
        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, group), new(group, first), new(first, null) }, changes);
    }

    [TestMethod]
    public void ObjectsThatNoGroupHoldsAreSelectedBesideTheOthers()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        SinkInstance second = rig.AddSink();
        GhostBlockInstance ghost = rig.AddGhostBlock(2);
        GhostBlockInstance otherGhost = rig.AddGhostBlock(3);
        List<ObjectSelectionChangedMessage> changes = rig.Record<ObjectSelectionChangedMessage>();

        rig.Selection.SelectObjects([ghost, first, second]);

        ObjectInstance? group = rig.Selection.Object;
        Assert.IsInstanceOfType(group, typeof(ObjectGroup));
        CollectionAssert.AreEqual(new[] { group, ghost }, rig.Selection.Objects.ToArray());
        CollectionAssert.AreEquivalent(new ObjectInstance[] { first, second, ghost }, rig.Selection.GetSingleObjects().ToArray());

        rig.Selection.SelectObjects([first, second]);

        Assert.AreSame(group, rig.Selection.Object);
        Assert.AreEqual(1, rig.Selection.Objects.Count);
        Assert.AreEqual(new ObjectSelectionChangedMessage(group, group), changes[^1], "The objects beside the group are a part of the selection.");

        rig.Selection.SelectObjects([otherGhost, ghost]);

        Assert.AreSame(otherGhost, rig.Selection.Object);
        CollectionAssert.AreEqual(new ObjectInstance[] { otherGhost, ghost }, rig.Selection.Objects.ToArray());

        rig.Selection.SelectObject(otherGhost);

        CollectionAssert.AreEqual(new ObjectInstance[] { otherGhost }, rig.Selection.Objects.ToArray(), "Selecting one object selects nothing else.");
        Assert.AreEqual(4, changes.Count);
    }

    [TestMethod]
    public void ARemovedObjectLeavesSeveralSelectedOnes_AndTheOthersStaySelected()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();
        GhostBlockInstance ghost = rig.AddGhostBlock(2);
        GhostBlockInstance otherGhost = rig.AddGhostBlock(3);

        rig.Selection.SelectObjects([sink, ghost, otherGhost]);
        rig.Selection.Forget(ghost);

        CollectionAssert.AreEqual(new ObjectInstance[] { sink, otherGhost }, rig.Selection.Objects.ToArray());

        rig.Selection.Forget(sink);

        CollectionAssert.AreEqual(new ObjectInstance[] { otherGhost }, rig.Selection.Objects.ToArray());

        rig.Selection.Forget(otherGhost);

        Assert.IsNull(rig.Selection.Object);
    }

    [TestMethod]
    public void AGroupOrAnObjectOutsideOfARoomCannotBeOneOfSeveralObjects()
    {
        using var rig = new Rig();
        SinkInstance sink = rig.AddSink();

        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectObjects([sink, new SinkInstance()]));
        Assert.ThrowsException<ArgumentException>(() => rig.Selection.SelectObjects([new ObjectGroup(sink)]));
        Assert.IsNull(rig.Selection.Object);
    }

    [TestMethod]
    public void TheHighlightHoldsEverythingThatIsSelected()
    {
        using var rig = new Rig();
        SinkInstance first = rig.AddSink();
        SinkInstance second = rig.AddSink();
        SinkInstance other = rig.AddSink();
        GhostBlockInstance ghost = rig.AddGhostBlock(2);

        rig.Selection.SelectObjects([first, second, ghost]);

        HighlightedObjects highlight = HighlightedObjects.CreateCombined(rig.Selection.Objects);

        Assert.IsTrue(highlight.Contains(first) && highlight.Contains(second) && highlight.Contains(ghost));
        Assert.IsFalse(highlight.Contains(other));
    }

    [TestMethod]
    public void EveryChangeOfTheSectorsIsAnnouncedOnce_WithTheSelectionBeforeAndAfter()
    {
        using var rig = new Rig();
        List<SectorSelectionChangedMessage> selections = rig.Record<SectorSelectionChangedMessage>();

        rig.Selection.SelectSectors(s_area);
        rig.Selection.SelectSectors(s_otherArea);
        rig.Selection.ClearSectors();

        CollectionAssert.AreEqual(
            new[] { new SectorSelectionChangedMessage(SectorSelection.None, s_area), new SectorSelectionChangedMessage(s_area, s_otherArea), new SectorSelectionChangedMessage(s_otherArea, SectorSelection.None) },
            selections);
        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
    }

    [TestMethod]
    public void TheSameSectorsAgainSendNothing_ButMakeTheSectorsTheLastSelection()
    {
        using var rig = new Rig();
        List<SectorSelectionChangedMessage> selections = rig.Record<SectorSelectionChangedMessage>();

        rig.Selection.SelectSectors(s_area);
        rig.Selection.NoteObjectSelected();

        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind);
        Assert.AreEqual(s_area, rig.Selection.Sectors, "Picking an object leaves the sectors selected.");

        rig.Selection.SelectSectors(s_area);

        Assert.AreEqual(1, selections.Count);
        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind);
    }

    [TestMethod]
    public void SelectingNoSectorsKeepsTheLastSelectionAsItWas()
    {
        using var rig = new Rig();

        rig.Selection.ClearSectors();

        Assert.AreEqual(LastSelectionType.None, rig.Selection.LastKind);

        rig.Selection.SelectSectors(s_area);
        rig.Selection.ClearSectors();

        Assert.AreEqual(LastSelectionType.Sector, rig.Selection.LastKind);

        rig.Selection.NoteObjectSelected();
        rig.Selection.SelectSectors(SectorSelection.None);

        Assert.AreEqual(LastSelectionType.SpatialObject, rig.Selection.LastKind);
    }

    [TestMethod]
    public void AHighlightHasAMessageOfItsOwn_AndLeavesTheSelectionAlone()
    {
        using var rig = new Rig();
        List<SectorSelectionChangedMessage> selections = rig.Record<SectorSelectionChangedMessage>();
        List<SectorHighlightChangedMessage> highlights = rig.Record<SectorHighlightChangedMessage>();

        rig.Selection.HighlightSectors(s_area);
        rig.Selection.HighlightSectors(s_area);

        CollectionAssert.AreEqual(new[] { new SectorHighlightChangedMessage(SectorSelection.None, s_area) }, highlights);
        Assert.AreEqual(0, selections.Count);
        Assert.AreEqual(s_area, rig.Selection.HighlightedSectors);
        Assert.AreEqual(SectorSelection.None, rig.Selection.Sectors);
        Assert.AreEqual(LastSelectionType.None, rig.Selection.LastKind);
    }

    [TestMethod]
    public void ARecipientThatSelectsAgain_LeavesTheSelectionAtItsValue()
    {
        using var rig = new Rig();
        List<SectorSelectionChangedMessage> selections = rig.Record<SectorSelectionChangedMessage>();
        var recipient = new object();

        rig.Messenger.Register<object, SectorSelectionChangedMessage>(recipient, (_, message) =>
        {
            if (message.Current == s_area)
                rig.Selection.SelectSectors(s_otherArea);
        });

        rig.Selection.SelectSectors(s_area);

        Assert.AreEqual(s_otherArea, rig.Selection.Sectors);
        CollectionAssert.AreEqual(new[] { new SectorSelectionChangedMessage(SectorSelection.None, s_area), new SectorSelectionChangedMessage(s_area, s_otherArea) }, selections);
    }

    [TestMethod]
    public void TheSelectionOfAnEndedSessionIgnoresChanges_AndSendsNothing()
    {
        using var rig = new Rig(rooms: 2);
        ISelectionService ended = rig.Selection;
        SinkInstance sink = rig.AddSink();

        ended.SelectSectors(s_area);
        rig.Host.Open(Level.CreateSimpleLevel());

        var messages = new List<object>();

        rig.Messenger.Register<List<object>, RoomSelectionChangedMessage>(messages, static (log, message) => log.Add(message));
        rig.Messenger.Register<List<object>, ObjectSelectionChangedMessage>(messages, static (log, message) => log.Add(message));
        rig.Messenger.Register<List<object>, SectorSelectionChangedMessage>(messages, static (log, message) => log.Add(message));
        rig.Messenger.Register<List<object>, SectorHighlightChangedMessage>(messages, static (log, message) => log.Add(message));

        ended.SelectRooms([rig.Level.Rooms[1]]);
        ended.SelectObject(sink);
        ended.SelectObjects([sink]);
        ended.SelectSectors(s_otherArea);
        ended.HighlightSectors(s_otherArea);
        ended.NoteObjectSelected();

        Assert.AreEqual(0, messages.Count);
        Assert.AreSame(rig.Level.Rooms[0], ended.Room);
        Assert.IsNull(ended.Object);
        Assert.AreEqual(s_area, ended.Sectors);
        Assert.AreEqual(SectorSelection.None, ended.HighlightedSectors);
        Assert.AreEqual(LastSelectionType.Sector, ended.LastKind);
    }

    private static SectorSelection Area(int x0, int z0, int x1, int z1)
        => new() { Start = new VectorInt2(x0, z0), End = new VectorInt2(x1, z1) };

    // A level with some rooms, opened in a session of the registrations of the editor (scope validation on).
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;

        public Rig(int rooms = 1, int lastSelected = 0, int removeRoom = -1)
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Level = Level.CreateSimpleLevel();

            for (int i = 1; i < rooms; i++)
                Level.Rooms[i] = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, $"Room {i}");

            if (removeRoom >= 0)
                Level.Rooms[removeRoom] = null;

            Level.Settings.LastSelectedRoom = lastSelected;
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Selection = Host.Open(Level).Services.GetRequiredService<ISelectionService>();
        }

        public Level Level { get; }

        public ILevelSessionHost Host { get; }

        public ISelectionService Selection { get; }

        public IMessenger Messenger
            => _services.GetRequiredService<IMessenger>();

        public SinkInstance AddSink()
            => Add(new SinkInstance());

        public MoveableInstance AddMoveable()
            => Add(new MoveableInstance());

        public GhostBlockInstance AddGhostBlock(int x)
            => Add(new GhostBlockInstance { SectorPosition = new VectorInt2(x, 2) });

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            Messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public void Dispose()
            => _services.Dispose();

        private TObject Add<TObject>(TObject instance) where TObject : ObjectInstance
        {
            Level.Rooms[0].AddObject(Level, instance);

            return instance;
        }
    }
}
