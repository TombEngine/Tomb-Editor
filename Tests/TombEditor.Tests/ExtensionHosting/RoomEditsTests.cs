using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using static TombEditor.Tests.ExtensionHosting.RoomEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What an edit of rooms and portals refuses, what goes with what it does, how it names what is new, and that undo and redo bring back every state.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomEditsTests
{
    private const string NotOnSectors = "A room is on whole sectors of 1024 units, on a whole height, and at most 1048576 units from the origin.";

    [TestMethod]
    public void OneWrongChange_AndNothingIsDone()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId attic = rig.IdOf(rig.Attic);
        RoomId flipped = rig.IdOf(rig.Flipped);
        RoomId next = rig.IdOf(rig.Next);
        RoomId loft = rig.IdOf(rig.Loft);
        RoomId cellar = rig.IdOf(rig.Cellar);
        ObjectId door = rig.IdOf(rig.Door);
        RoomId made = RoomId.CreateNew();
        RoomId other = RoomId.CreateNew();
        var room = new AddRoom(default, 5, 5, 1024);

        (string Name, LevelChange[] Changes, string Reason)[] wrong =
        [
            ("room gone", [new MoveRoom(RoomId.CreateNew(), default)], "The level does not have this room any more."),
            ("id of an old room", [room with { Id = hall }], "An id for something new has to be made for it, and can be used only once."),
            ("id twice", [room with { Id = made }, room with { Id = made }], "An id for something new has to be made for it, and can be used only once."),
            ("between sectors", [room with { Position = new Vector3(512, 0, 0) }], NotOnSectors),
            ("between units", [room with { Position = new Vector3(0, 0.5f, 0) }], NotOnSectors),
            ("no number", [room with { Position = new Vector3(0, float.NaN, 0) }], NotOnSectors),
            ("too far", [new MoveRoom(cellar, new Vector3(0, 0, 1025 * SectorSize))], NotOnSectors),
            ("too narrow", [room with { Width = 2 }], "A room is from 3 to 32 sectors long and wide, or up to 255 with AllowOversized."),
            ("too long", [room with { Length = 33 }], "A room is from 3 to 32 sectors long and wide, or up to 255 with AllowOversized."),
            ("oversized", [room with { Width = 256, AllowOversized = true }], "A room is from 3 to 255 sectors long and wide."),
            ("too narrow for an oversized one", [new ResizeRoom(cellar, new SectorArea(0, 0, 2, 40)) { AllowOversized = true }], "A room is from 3 to 255 sectors long and wide."),
            ("no number of a room", [room with { Number = 1024 }], "The number of a room is from 0 to 1023."),
            ("number below 0", [new CopyRoom(hall) { Number = -1 }], "The number of a room is from 0 to 1023."),
            ("number of a room", [room with { Number = 0 }], "The level or the edit has a room with the number 0 already."),
            ("number of a deleted room", [room with { Number = Array.IndexOf(rig.Level.Rooms, rig.Cellar) }, new DeleteRoom(cellar)], $"The level or the edit has a room with the number {Array.IndexOf(rig.Level.Rooms, rig.Cellar)} already."),
            ("number twice", [room with { Number = 40 }, new CopyRoom(hall) { Number = 40 }], "The level or the edit has a room with the number 40 already."),
            ("no height", [room with { Height = 0 }], "The height of a room is from 1 to 1048576 units."),
            ("no name", [room with { Name = " " }], "A room needs a name."),
            ("copy of a new room", [new CopyRoom(made), room with { Id = made }], "A room that the same edit adds cannot be copied."),
            ("flip room of a flip room", [new AddFlipRoom(flipped, 1)], "The room has a flipped room already, or is one."),
            ("second flip room", [new AddFlipRoom(attic, 1)], "The room has a flipped room already, or is one."),
            ("two flip rooms", [new AddFlipRoom(hall, 1), new AddFlipRoom(hall, 2)], "The room has a flipped room already, or is one."),
            ("number of a flipmap", [new AddFlipRoom(hall, 16)], "The number of a flipmap is from 0 to 9."),
            ("number below", [new ChangeRoom(attic) { FlipMap = -1 }], "The number of a flipmap is from 0 to 9."),
            ("flipmap of a single room", [new ChangeRoom(cellar) { FlipMap = 1 }], "The room has no flipped room."),
            ("no flip room", [new DeleteFlipRoom(hall)], "The room has no flipped room."),
            ("moved and resized", [new MoveRoom(cellar, default), new ResizeRoom(cellar, new SectorArea(0, 0, 5, 5))], "The room is named by two changes."),
            ("moved twice by its flip room", [new MoveRoom(attic, default) { WithPortals = true }, new MoveRoom(flipped, default) { WithPortals = true }], "The room is named by two changes."),
            ("new kind", [new ResizeRoom(cellar, new SectorArea(0, 0, 9, 9)) { Fill = LevelSectorKind.Border }], "The new sectors of a room can be a floor or walls."),
            ("too large", [new ResizeRoom(cellar, new SectorArea(-1, 0, 33, 9))], "A room is from 3 to 32 sectors long and wide, or up to 255 with AllowOversized."),
            ("portal torn", [new MoveRoom(hall, From(rig.Hall, 1, 0, 0))], "The move tears portals apart, and the edit does not name them."),
            ("portal torn by unlike moves", [new MoveRoom(hall, From(rig.Hall, 1, 0, 0)), new MoveRoom(next, From(rig.Next, 2, 0, 0))], "The move tears portals apart, and the edit does not name them."),
            ("portal cut", [new ResizeRoom(hall, new SectorArea(0, 5, 20, 15)) { WithTriggers = true }], "The new size cuts portals, and the edit does not name them."),
            ("trigger cut", [new ResizeRoom(hall, new SectorArea(0, 1, 20, 19))], "The new size cuts triggers, and the edit does not name them."),
            ("trigger of a copy cut", [new CopyRoom(attic) { Id = made }, new ResizeRoom(made, new SectorArea(0, 0, 8, 5))], "The new size cuts triggers, and the edit does not name them."),
            ("trigger of a new flip room cut", [new AddFlipRoom(loft, 1), new DeleteTrigger(rig.IdOf(rig.ToBear)), new ResizeRoom(loft, new SectorArea(0, 0, 8, 6))], "The new size cuts triggers, and the edit does not name them."),
            ("trigger of the flip room of a copy cut", [new CopyRoom(attic) { Id = made }, new AddFlipRoom(made, 1) { Id = other }, new ResizeRoom(other, new SectorArea(0, 0, 8, 5))], "The new size cuts triggers, and the edit does not name them."),
            ("portals of a deleted room", [new DeleteRoom(next)], "Portals lead to the room, and the edit does not name them."),
            ("triggers to a deleted room", [new DeleteRoom(attic) { WithPortals = true }], "Triggers of other rooms point at the room or into it, and the edit does not name them."),
            ("every room", [.. rig.Level.ExistingRooms.Except([rig.Flipped]).Select(each => new DeleteRoom(rig.IdOf(each)) { WithPortals = true, WithTriggers = true })], "A level needs at least one room."),
            ("name of a deleted room", [new DeleteRoom(cellar), new ChangeRoom(cellar) { Name = "Cave" }], "The room is deleted by the same edit."),
            ("object into a deleted room", [new AddObject(LevelObjectKind.Memo, cellar, default), new DeleteRoom(cellar)], "The room is deleted by the same edit."),
            ("object of a deleted room", [new DeleteRoom(attic) { WithPortals = true, WithTriggers = true }, new ChangeObject(rig.IdOf(rig.Bear)) { Ocb = 2 }], "The room is deleted by the same edit."),
            ("new room deleted", [room with { Id = made }, new DeleteRoom(made)], "A room cannot be deleted by the edit that adds it or its flip room."),
            ("no portal", [new DeletePortal(rig.IdOf(rig.Base.Wolf))], "The object is no portal."),
            ("portal twice", [new DeletePortal(door), new ChangePortal(door)], "The object is named by two changes."),
            ("other side of a deleted portal", [new DeletePortal(door), new ChangePortal(rig.IdOf(rig.Next.Portals.Single())) { Opacity = LevelPortalOpacity.SolidFaces }], "The portal goes in the same edit."),
            ("mirror", [new ChangePortal(door) { Effect = LevelPortalEffect.Mirror }], "The engine of the level has no mirrors."),
            ("portal to a flip room", [new AddPortal(loft, PortalSide.Floor, new SectorArea(5, 5, 1, 1), flipped)], "A portal leads to a room, not to its flipped room."),
            ("portal to itself", [new AddPortal(flipped, PortalSide.Floor, new SectorArea(5, 5, 1, 1), attic)], "A portal cannot lead to its own room."),
            ("portal outside", [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 1, 12), cellar)], "The room has 20 by 20 sectors, and this one is outside of it."),
            ("portal of nothing", [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 0, 1), cellar)], "The room has 20 by 20 sectors, and this one is outside of it."),
            ("portal past the last number", [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, int.MaxValue, 1), cellar)], "The room has 20 by 20 sectors, and this one is outside of it."),
            ("portal at no side", [new AddPortal(hall, (PortalSide)99, new SectorArea(9, 9, 1, 1), cellar)], "There is no PortalSide with the number 99."),
            ("portal with no known opacity", [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 1, 1), cellar) { Opacity = (LevelPortalOpacity)99 }], "There is no LevelPortalOpacity with the number 99."),
            ("no known effect", [new ChangePortal(door) { Effect = (LevelPortalEffect)99 }], "There is no LevelPortalEffect with the number 99."),
            ("no known contents of a mirror", [new ChangePortal(door) { Mirrored = MirrorContents.Lights | (MirrorContents)64 }], "There is no MirrorContents with the number 72."),
            ("portal in a corner", [new AddPortal(hall, PortalSide.East, new SectorArea(19, 0, 1, 3), next)], "A portal cannot be on a corner of a room."),
            ("portal away from the room", [new AddPortal(hall, PortalSide.Floor, new SectorArea(5, 9, 3, 3), cellar)], "The rooms do not meet at these sectors on this side."),
            ("portal at another side", [new AddPortal(hall, PortalSide.Ceiling, new SectorArea(9, 9, 1, 1), cellar)], "The rooms do not meet at these sectors on this side."),
            ("portal at a room that moves away", [new MoveRoom(cellar, default), new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 1, 1), cellar)], "The rooms do not meet at these sectors on this side."),
            ("portal on a portal", [new AddPortal(hall, PortalSide.East, new SectorArea(19, 6, 1, 2), next)], "A sector has such a portal already."),
            ("two new portals at a place", [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 2, 2), cellar), new AddPortal(cellar, PortalSide.Ceiling, new SectorArea(3, 3, 1, 1), hall)], "A sector has such a portal already."),
            ("sector outside of the new size", [new ResizeRoom(cellar, new SectorArea(0, 0, 5, 5)), new ChangeSector(cellar, 5, 2)], "The room has 5 by 5 sectors, and this one is outside of it.")
        ];

        rig.Cellar.Properties.Locked = false;

        string before = rig.Save();
        string shown = rig.Show();

        foreach ((string name, LevelChange[] changes, string reason) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply([new ChangeRoom(rig.IdOf(rig.Hall)) { Name = "Changed" }, .. changes]);

            Assert.AreEqual((OutcomeKind.Refused, reason), (outcome.Kind, outcome.Reason), name);
            Assert.IsTrue(outcome.RefusedChange > 0, name);
            Assert.AreEqual(before, rig.Save(), name);
            SectorEditRig.AssertSame(shown, rig.Show(), name);
        }

        rig.Cellar.Properties.Locked = true;
        Assert.AreEqual("The room 'Cellar' is locked.", rig.Apply(new MoveRoom(cellar, default)).Reason);

        Assert.IsFalse(rig.Undo.UndoPossible);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new MoveRoom(cellar, default), new ChangeRoom(cellar) { IsLocked = false }).Kind);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(room with { Id = made }).Kind, "A refused edit used up no id.");
        Assert.AreEqual(OutcomeKind.Refused, rig.Apply(room with { Id = made }).Kind);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void OneEditAddsRooms_AndFillsThem(TRVersion.Game version)
    {
        using var rig = new RoomEditRig(version);
        RoomId lower = RoomId.CreateNew();
        RoomId upper = RoomId.CreateNew();
        RoomId flipped = RoomId.CreateNew();
        ObjectId wolf = ObjectId.CreateNew();
        ObjectId stairs = ObjectId.CreateNew();
        ObjectId way = ObjectId.CreateNew();
        ObjectId back = ObjectId.CreateNew();
        PickedTexture tile = PickedTexture.FromRectangle(rig.Sectors.File, 0, 0, 64, 64);
        Vector3 place = new(40 * SectorSize, 1024, 40 * SectorSize);
        string before = rig.Show();

        LevelEditOutcome outcome = rig.Apply(
            new AddPortal(lower, PortalSide.Ceiling, new SectorArea(2, 2, 3, 2), upper) { Id = way, OppositeId = back, Opacity = LevelPortalOpacity.TraversableFaces },
            new ChangePortal(back) { Opacity = LevelPortalOpacity.SolidFaces },
            new AddObject(LevelObjectKind.Moveable, upper, place + new Vector3(3584, 2048, 2560)) { Id = wolf, Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.WolfSlot) },
            new AddObject(LevelObjectKind.Light, flipped, place + new Vector3(2560, 1024, 2560)) { Id = stairs },
            new ChangeSector(lower, 3, 5) { Floor = new SurfaceChange { Heights = new CornerHeights(512) }, Textures = [new FaceTexture(LevelFace.Floor, tile)] },
            new ChangeSector(upper, 1, 1) { Kind = LevelSectorKind.Wall },
            new AddFlipRoom(lower, 5) { Id = flipped },
            new AddRoom(place, 7, 8, 2048) { Id = lower, Name = "Lower" },
            new AddRoom(place + new Vector3(0, 2048, 0), 7, 8, 1024) { Id = upper });

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        CollectionAssert.AreEqual(new[] { way, wolf, stairs }, outcome.Added.ToArray());
        CollectionAssert.AreEqual(new[] { flipped, lower, upper }, outcome.AddedRooms.ToArray());

        LevelContent content = rig.Base.Extension.Read()!;
        LevelRoom room = content.Rooms.Single(each => each.Id == lower);

        Assert.AreEqual(("Lower", place, 7, 8, 5), (room.Name, room.Position, room.Width, room.Length, room.FlipMap));
        Assert.AreEqual(lower, content.Objects.Single(each => each.Id == back).TargetRoom);
        Assert.AreEqual(new LevelPortal(PortalSide.Ceiling, LevelPortalOpacity.TraversableFaces, LevelPortalEffect.None, (MirrorContents)31), content.Objects.Single(each => each.Id == way).Portal);
        Assert.AreEqual(LevelPortalOpacity.SolidFaces, content.Objects.Single(each => each.Id == back).Portal!.Opacity);
        Assert.AreEqual((upper, place + new Vector3(3584, 2048, 2560)), (content.Objects.Single(each => each.Id == wolf).Room, content.Objects.Single(each => each.Id == wolf).Position));
        Assert.AreEqual(1, content.Objects.Count(each => each.Room == flipped && each.Kind == LevelObjectKind.Portal));
        Assert.AreEqual(512, rig.Base.Extension.ReadSectors(lower)![3, 5].Floor.Heights.NorthWest);
        Assert.AreEqual(0, rig.Base.Extension.ReadSectors(flipped)![3, 5].Floor.Heights.NorthWest, "The flip room is a copy of the room as it was added.");

        string after = rig.Show();

        Assert.AreEqual(Describe(rig.Level), rig.SaveAndLoad());
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone or redone");
        Assert.IsFalse(rig.Undo.UndoPossible);
        rig.Undo.Redo();
        SectorEditRig.AssertSame(after, rig.Show(), "undone or redone");
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new DeleteObject(wolf), new DeleteRoom(lower) { WithPortals = true }).Kind, "The ids name the same rooms after a redo.");
    }

    [TestMethod]
    public void ACopyOfAGroup_CanBeConnectedByTheIdsOfItsObjects()
    {
        using var rig = new RoomEditRig();
        RoomId hall = RoomId.CreateNew();
        RoomId next = RoomId.CreateNew();
        var away = new Vector3(0, 0, 50 * SectorSize);

        LevelEditOutcome outcome = rig.Apply(
            new CopyRoom(rig.IdOf(rig.Hall)) { Id = hall, Position = rig.Hall.WorldPos + away, Name = "Second hall" },
            new CopyRoom(rig.IdOf(rig.Next)) { Id = next, Position = rig.Next.WorldPos + away },
            new AddPortal(hall, PortalSide.East, new SectorArea(19, 4, 1, 3), next));

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));

        LevelContent content = rig.Base.Extension.Read()!;
        ObjectId wolf = outcome.Copied.Single(copy => copy.Source == rig.IdOf(rig.Base.Wolf)).Copy;

        Assert.AreEqual(rig.Hall.AnyObjects.Count() - 1, outcome.Copied.Count, "Everything but the portal.");
        Assert.AreEqual((hall, rig.Base.Wolf.WorldPosition + away, null), (content.Objects.Single(each => each.Id == wolf).Room, content.Objects.Single(each => each.Id == wolf).Position, content.Objects.Single(each => each.Id == wolf).LuaName));
        Assert.AreEqual("Second hall", content.Rooms.Single(room => room.Id == hall).Name);
        Assert.AreEqual(hall, content.Objects.Single(each => each.Kind == LevelObjectKind.Portal && each.Room == next).TargetRoom);
    }

    [TestMethod]
    public void WhatGoesWithAnEdit_IsTold()
    {
        using var rig = new RoomEditRig();
        ObjectId[] inAttic = [.. rig.Attic.AnyObjects.Concat(rig.Flipped.AnyObjects).Select(rig.IdOf)];
        ObjectId ladder = rig.IdOf(rig.Loft.Portals.Single());

        LevelEditOutcome outcome = rig.Apply(
            new DeleteRoom(rig.IdOf(rig.Attic)) { WithPortals = true, WithTriggers = true },
            new ChangeObject(rig.IdOf(rig.Bear)) { Room = rig.IdOf(rig.Hall), Position = new Vector3(2560, 0, 2560) });

        CollectionAssert.AreEquivalent(inAttic.Except([rig.IdOf(rig.Bear)]).Append(ladder).ToArray(), outcome.AlsoDeleted.ToArray());
        Assert.AreEqual((rig.Hall, rig.Bear), (rig.Bear.Room, rig.ToBear.Target), "The bear is saved, and so is its trigger.");
        Assert.IsNotNull(rig.ToBear.Room);

        rig.Undo.Undo();

        // A portal that is cut keeps its id.
        outcome = rig.Apply(new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(0, 4, 20, 16)) { WithPortals = true, WithTriggers = true });
        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual(1, outcome.AlsoDeleted.Count, "The trigger alone.");

        LevelContent content = rig.Base.Extension.Read()!;
        Assert.AreEqual(new SectorArea(19, 1, 1, 2), content.Objects.Single(each => each.Id == rig.IdOf(rig.Door)).Area);
        rig.Undo.Undo();
        Assert.AreEqual(rig.Door.Room, rig.Hall);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASelectedObjectThatIsCut_StaysSelected_AndOneThatGoesDoesNot(bool byHand)
    {
        using var rig = new RoomEditRig();
        ISelectionService selection = rig.Base.Workspace.Selection;
        TriggerInstance lost = rig.Hall.Triggers.Single();
        PortalInstance opposite = rig.Next.Portals.Single();
        ObjectId door = rig.IdOf(rig.Door);

        foreach (PortalInstance portal in new[] { rig.Door, opposite })
        {
            selection.SelectObjects([portal, lost]);
            Resize();

            PortalInstance cut = portal.Room is null ? (portal == opposite ? rig.Next : rig.Hall).Portals.Single() : portal;

            Assert.AreNotSame(portal, cut);
            CollectionAssert.AreEqual(new[] { cut }, selection.Objects.ToArray(), "The trigger is outside of the new size.");

            rig.Undo.Undo();
            Assert.AreSame(portal, selection.Object);

            rig.Undo.Redo();
            Assert.AreSame(cut, selection.Object);
            rig.Undo.Undo();
        }

        selection.SelectObject(rig.Bear);
        Resize();
        Assert.AreSame(rig.Bear, selection.Object);

        void Resize()
        {
            if (byHand)
                rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Hall, new RectangleInt2(0, 4, 19, 19), useFloor: false);
            else
                Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(0, 4, 20, 16)) { WithPortals = true, WithTriggers = true }).Kind);
        }
    }

    [TestMethod]
    public void OneChangeNamesThePortal_ForBothRooms()
    {
        using var rig = new RoomEditRig();
        string before = rig.Show();

        LevelEditOutcome moved = rig.Apply(new MoveRoom(rig.IdOf(rig.Hall), From(rig.Hall, 0, 0, 9)), new MoveRoom(rig.IdOf(rig.Next), From(rig.Next, 5, 0, 0)) { WithPortals = true });
        Assert.AreEqual((OutcomeKind.Done, 2, 0), (moved.Kind, moved.AlsoDeleted.Count, rig.Hall.Portals.Count()));
        rig.Undo.Undo();

        LevelEditOutcome named = rig.Apply(new MoveRoom(rig.IdOf(rig.Hall), From(rig.Hall, 0, 0, 9)), new DeletePortal(rig.IdOf(rig.Door)));
        Assert.AreEqual((OutcomeKind.Done, 1), (named.Kind, named.AlsoDeleted.Count), "The other side was not named.");
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone or redone");

        // The outer wall with the portal moves away from the other room.
        Assert.AreEqual(OutcomeKind.Refused, rig.Apply(new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(0, 0, 22, 20))).Kind);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(0, 0, 22, 20)) { WithPortals = true }).Kind);
        Assert.AreEqual((0, 0), (rig.Hall.Portals.Count(), rig.Next.Portals.Count()));
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone or redone");
    }

    [TestMethod]
    public void PlacesSectorsAndHeights_AreTheOnesAfterTheEdit()
    {
        using var rig = new RoomEditRig();
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId cellar = rig.IdOf(rig.Cellar);
        ObjectId memo = ObjectId.CreateNew();
        ObjectId hatch = ObjectId.CreateNew();
        string before = rig.Show();
        Vector3 wolf = rig.Base.Wolf.WorldPosition;

        // The cellar grows to the south-west, comes up with its ceiling, and gets a portal at a sector that it did not have.
        LevelEditOutcome outcome = rig.Apply(
            new ResizeRoom(cellar, new SectorArea(-3, -3, 11, 11)) { Fill = LevelSectorKind.Floor },
            new ChangeSector(cellar, 1, 1) { Ceiling = new SurfaceChange { Heights = new CornerHeights(Room.DefaultHeight + 1024) } },
            new ChangeSector(hall, 5, 5) { Floor = new SurfaceChange { Heights = new CornerHeights(1024) } },
            new AddPortal(hall, PortalSide.Floor, new SectorArea(5, 5, 1, 1), cellar) { Id = hatch },
            new AddObject(LevelObjectKind.Memo, cellar, From(rig.Cellar, -2, 0, -2)) { Id = memo });

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual((new VectorInt2(11, 11), new VectorInt3(4, -Room.DefaultHeight, 4)), (rig.Cellar.SectorSize, rig.Cellar.Position));
        Assert.AreEqual(1024, rig.Hall.Sectors[5, 5].Floor.XnZn);
        Assert.AreEqual(new RectangleInt2(1, 1, 1, 1), rig.Cellar.Portals.Single().Area);
        Assert.AreEqual(new Vector3(1024, 0, 1024), rig.Cellar.Objects.OfType<MemoInstance>().Single().Position);
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone");

        // A portal makes place for another one, both rooms cut the one between them, and an object of a moved room has a place of its own.
        outcome = rig.Apply(
            new DeletePortal(rig.IdOf(rig.Ladder)),
            new AddPortal(rig.IdOf(rig.Attic), PortalSide.Ceiling, new SectorArea(3, 3, 3, 1), rig.IdOf(rig.Loft)),
            new ResizeRoom(hall, new SectorArea(0, 4, 20, 16)) { WithPortals = true, WithTriggers = true },
            new ResizeRoom(rig.IdOf(rig.Next), new SectorArea(0, 0, 8, 5)) { WithPortals = true },
            new ChangePortal(rig.IdOf(rig.Door)) { Opacity = LevelPortalOpacity.TraversableFaces },
            new ChangeObject(rig.IdOf(rig.Base.Wolf)) { Position = wolf + new Vector3(0, 0, 4096) });

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual((new RectangleInt2(3, 3, 5, 3), 1), (rig.Attic.Portals.Single().Area, rig.Flipped.Portals.Count()));

        PortalInstance door = rig.Hall.Portals.Single();
        Assert.AreEqual((new RectangleInt2(19, 1, 19, 1), PortalOpacity.TraversableFaces, rig.IdOf(rig.Door)), (door.Area, door.Opacity, rig.IdOf(door)));
        Assert.AreEqual((new RectangleInt2(0, 3, 0, 3), PortalOpacity.None), (rig.Next.Portals.Single().Area, rig.Next.Portals.Single().Opacity));
        Assert.AreEqual(wolf + new Vector3(0, 0, 4096), rig.Base.Wolf.WorldPosition);

        string after = rig.Show();
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone");
        rig.Undo.Redo();
        SectorEditRig.AssertSame(after, rig.Show(), "done again");
    }

    [TestMethod]
    public void OnlyTheSettingsOfTheEngine_AreTaken()
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TombEngine })
        {
            using var rig = new RoomEditRig(version);
            RoomId hall = rig.IdOf(rig.Hall);
            string before = rig.Show();

            // What was read is no change, and every room takes the settings of another one.
            LevelContent content = rig.Base.Extension.Read()!;
            Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply([.. content.Rooms.Select(static room => new ChangeRoom(room.Id) { Settings = room.Settings, IsLocked = room.IsLocked })]).Kind);

            (RoomSettings Settings, string Reason)[] wrong =
            [
                (new RoomSettings { AmbientLight = new Vector3(0, 0, 2.5f) }, "Red, green and blue have to be from 0 to 2."),
                (new RoomSettings { AmbientLight = new Vector3(float.NaN) }, "Red, green and blue have to be from 0 to 2."),
                (new RoomSettings { WeatherStrength = 2 }, "Only rain and snow have a strength."),
                (new RoomSettings { Type = (LevelRoomType)77 }, "The engine of the level has no rooms of the type '77'."),
                (new RoomSettings { EffectStrength = 5 }, rig.Level.Settings.Engine.Rooms.HasLightEffect ? "The strength of the effect of a room is from 0 to 4." : "The engine of the level has no such effect for a room."),
                (new RoomSettings { Reverb = 200 }, rig.Level.Settings.Engine.Rooms.HasReverb ? $"The number of a reverb is from 0 to {rig.Level.Settings.Engine.Rooms.ReverbCount(rig.Level.Settings) - 1}." : "The rooms of this engine have no reverb.")
            ];

            foreach ((RoomSettings settings, string reason) in wrong)
                Assert.AreEqual((OutcomeKind.Refused, reason), GetEnd(rig.Apply(new ChangeRoom(hall) { Settings = settings })), $"{version}: {settings}");

            Assert.AreEqual(version is TRVersion.Game.TR1 or TRVersion.Game.TR2, rig.Apply(new ChangeRoom(hall) { Settings = new RoomSettings { AmbientLight = new Vector3(0, 0, 1) } }).Reason == "The engine of the level has only gray light for a room, from 0 to 1.");
            Assert.AreEqual(version == TRVersion.Game.TombEngine, rig.Apply(new ChangeRoom(hall) { Settings = new RoomSettings { Flags = LevelRoomFlags.NoCaustics } }).Kind == OutcomeKind.Done);
            Assert.AreEqual(version == TRVersion.Game.TR1, rig.Apply(new ChangeRoom(hall) { Settings = new RoomSettings { Flags = LevelRoomFlags.Sky } }).Reason == "The engine of the level does not have these room flags: Sky.");

            while (rig.Undo.UndoPossible)
                rig.Undo.Undo();

            SectorEditRig.AssertSame(before, rig.Show(), version.ToString());
        }

        using var wet = new RoomEditRig(TRVersion.Game.TRNG);
        RoomId attic = wet.IdOf(wet.Attic);

        Assert.AreEqual(1, Weather(new RoomSettings { Type = LevelRoomType.Rain }));
        Assert.AreEqual(4, Weather(new RoomSettings { WeatherStrength = 4 }));
        Assert.AreEqual(4, Weather(new RoomSettings { Type = LevelRoomType.Snow }));
        Assert.AreEqual("The strength of rain and snow is from 1 to 4.", wet.Apply(new ChangeRoom(attic) { Settings = new RoomSettings { WeatherStrength = 5 } }).Reason);
        Assert.IsNull(Weather(new RoomSettings { Type = LevelRoomType.Normal }));
        Assert.AreEqual(1, Weather(new RoomSettings { Type = LevelRoomType.Snow }));

        int? Weather(RoomSettings settings)
        {
            Assert.AreEqual((OutcomeKind.Done, null), GetEnd(wet.Apply(new ChangeRoom(attic) { Settings = settings })));
            return wet.Base.Extension.Read()!.Rooms.Single(room => room.Id == attic).Settings.WeatherStrength;
        }

        static (OutcomeKind Kind, string? Reason) GetEnd(LevelEditOutcome outcome)
            => (outcome.Kind, outcome.Reason);
    }

    [TestMethod]
    public void AFailureOnTheWay_TakesAllOfItBack()
    {
        using var rig = new RoomEditRig();
        RoomId made = RoomId.CreateNew();
        bool isBroken = false;

        rig.Base.Services.GetRequiredService<IMessenger>().Register<RoomGeometryChangedMessage>(this, (_, _) =>
        {
            if (!isBroken)
                return;

            isBroken = false;
            throw new InvalidOperationException("The view is broken.");
        });

        LevelChange[] changes =
        [
            new AddRoom(default, 5, 5, 1024) { Id = made },
            new AddFlipRoom(rig.IdOf(rig.Hall), 1),
            new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(0, 4, 20, 16)) { WithPortals = true, WithTriggers = true },
            new DeleteRoom(rig.IdOf(rig.Attic)) { WithPortals = true, WithTriggers = true },
            new AddObject(LevelObjectKind.Memo, made, default),
            new DeleteObject(rig.IdOf(rig.Bear)),
            new ChangeTrigger(rig.IdOf(rig.ToBear)) { Values = new LevelTrigger { Target = rig.IdOf(rig.Base.Wolf) }, Area = new SectorArea(1, 1, 2, 2) },
            new AddTrigger(made, new SectorArea(1, 1, 3, 3), new LevelTrigger { Target = rig.IdOf(rig.Base.Wolf) })
        ];

        string before = rig.Show();
        string saved = rig.Save();

        isBroken = true;

        LevelEditOutcome outcome = rig.Apply(changes);

        Assert.AreEqual((OutcomeKind.Refused, "The change failed: The view is broken."), (outcome.Kind, outcome.Reason));
        SectorEditRig.AssertSame(before, rig.Show(), "undone or redone");
        Assert.AreEqual(saved.Length, rig.Save().Length);
        Assert.IsFalse(rig.Undo.UndoPossible);
        Assert.IsFalse(rig.Undo.RedoPossible);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(changes).Kind, "The id is free again.");
        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone or redone");
    }

    [TestMethod]
    public void MoreRoomsThanTheEngineTakes_AreRefused()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TRNG);
        AddRoom[] rooms = [.. Enumerable.Repeat(new AddRoom(default, 3, 3, 256), 512 - rig.Level.ExistingRooms.Count)];

        LevelEditOutcome outcome = rig.Apply([.. rooms, rooms[0]]);
        Assert.AreEqual((OutcomeKind.Refused, "The level can have 512 rooms, and the edit needs more places than are free.", rooms.Length), (outcome.Kind, outcome.Reason, outcome.RefusedChange));

        // A deleted room makes place in the count.
        outcome = rig.Apply([.. rooms, rooms[0], new DeleteRoom(rig.IdOf(rig.Cellar))]);
        Assert.AreEqual((OutcomeKind.Done, 512), (outcome.Kind, rig.Level.ExistingRooms.Count));
        rig.Undo.Undo();
        Assert.AreEqual(6, rig.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void ARoomGetsTheNumberThatItNames_AndTheOthersTheFreeOnes()
    {
        using var rig = new RoomEditRig();
        string before = rig.Show();
        int free = Array.IndexOf(rig.Level.Rooms, null);

        LevelEditOutcome outcome = rig.Apply(
            new AddRoom(default, 4, 4, 256),
            new CopyRoom(rig.IdOf(rig.Hall)) { Number = free },
            new AddRoom(default, 5, 5, 256) { Number = 700 },
            new AddFlipRoom(rig.IdOf(rig.Cellar), 1),
            new CopyRoom(rig.IdOf(rig.Hall)) { Number = free + 2 });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((rig.Hall.SectorSize, 4, rig.Hall.SectorSize), (rig.Level.Rooms[free].SectorSize, rig.Level.Rooms[free + 1].NumXSectors, rig.Level.Rooms[free + 2].SectorSize));
        Assert.AreSame(rig.Cellar.AlternateRoom, rig.Level.Rooms[free + 3]);
        Assert.AreEqual((5, "Room 700"), (rig.Level.Rooms[700].NumXSectors, rig.Level.Rooms[700].Name));

        LevelContent content = rig.Base.Extension.Read()!;

        Assert.AreEqual(700, content.Rooms.Single(static room => room.Name == "Room 700").Number);
        Assert.AreEqual(content.Rooms.Single(static room => room.Name == "Room 700").Id, content.CompiledRooms[rig.Level.ExistingRooms.Count - 1]);

        string after = rig.Show();

        rig.Undo.Undo();
        SectorEditRig.AssertSame(before, rig.Show(), "undone");
        rig.Undo.Redo();
        SectorEditRig.AssertSame(after, rig.Show(), "redone");
    }

    /// <summary>Edits and work by hand take turns. Then undo and redo go up and down at random, and each state is there again, in a saved level too.</summary>
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TRNG, 2)]
    [DataRow(TRVersion.Game.TombEngine, 3)]
    [DataRow(TRVersion.Game.TombEngine, 4)]
    public void UndoAndRedo_BringBackEveryState(TRVersion.Game version, int seed)
    {
        using var rig = new RoomEditRig(version);
        var random = new Random(seed);
        RoomId tower = RoomId.CreateNew();
        RoomId shaft = RoomId.CreateNew();
        RoomId spare = RoomId.CreateNew();
        ObjectId memo = ObjectId.CreateNew();
        var place = new Vector3(60 * SectorSize, 0, 0);
        Workspace workspace = rig.Base.Workspace;

        rig.Base.ChecksChanges = true;

        Action[] work =
        [
            () => Edit(new AddRoom(place, 8, 8, 2048) { Id = tower }, new AddRoom(place + new Vector3(0, -2048, 0), 8, 8, 2048) { Id = shaft }, new AddPortal(tower, PortalSide.Floor, new SectorArea(2, 2, 3, 3), shaft), new AddObject(LevelObjectKind.Memo, tower, place) { Id = memo }),
            () => workspace.Get<SectorServices>().SetKind(rig.Hall, new RectangleInt2(12, 12, 13, 13), SectorKind.Wall),
            () => Edit(new AddFlipRoom(tower, 9) { Id = spare }, new ChangeSector(tower, 4, 5) { Kind = LevelSectorKind.Wall }),
            () => workspace.Get<RoomServices>().Move([Find(tower), Find(shaft)], new VectorInt3(2, 256, -4)),
            () => Edit(new ResizeRoom(tower, new SectorArea(1, -2, 12, 9)) { WithPortals = true, Fill = LevelSectorKind.Floor }, new DeleteRoom(rig.IdOf(rig.Attic)) { WithPortals = true, WithTriggers = true }, new ChangeObject(rig.IdOf(rig.Bear)) { Room = tower, Position = Find(tower).WorldPos + new Vector3(4608, 0, 4608) }),
            () => workspace.Get<ObjectDeletion>().Delete([rig.Bear]),
            () => workspace.Get<RoomServices>().Duplicate(Find(spare)),
            () => Edit(new MoveRoom(rig.IdOf(rig.Hall), From(rig.Hall, -3, 0, 0)) { WithPortals = true }, new CopyRoom(rig.IdOf(rig.Hall)), new DeleteFlipRoom(tower)),
            () => workspace.Get<RoomDeletion>().Delete([Find(shaft)]),
            () => Edit(new DeleteRoom(tower) { WithPortals = true, WithTriggers = true }, new AddRoom(default, 4, 4, 512))
        ];

        List<string> states = [rig.Show()];

        foreach (Action step in work)
        {
            step();
            states.Add(rig.Show());

            // Now and then a part of the way back and up again, before the next step.
            for (int i = random.Next(3); i > 0; i--)
            {
                rig.Undo.Undo();
                rig.Undo.Redo();
            }

            SectorEditRig.AssertSame(states[^1], rig.Show(), $"after step {states.Count - 1}");
        }

        int now = work.Length;

        for (int i = 0; i < 60; i++)
        {
            bool isUndo = now == work.Length || (now > 0 && random.Next(2) == 0);

            if (isUndo)
                rig.Undo.Undo();
            else
                rig.Undo.Redo();

            now += isUndo ? -1 : 1;
            SectorEditRig.AssertSame(states[now], rig.Show(), $"{(isUndo ? "undo" : "redo")} to {now}");
            Assert.AreEqual(Describe(rig.Level), rig.SaveAndLoad(), $"loaded at {now}");
        }

        void Edit(params LevelChange[] changes)
        {
            LevelEditOutcome outcome = rig.Apply(changes);
            Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        }

        Room Find(RoomId id)
            => rig.Level.ExistingRooms.Single(room => rig.IdOf(room) == id);
    }
}
