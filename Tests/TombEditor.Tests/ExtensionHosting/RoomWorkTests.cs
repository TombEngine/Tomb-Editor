using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using static TombEditor.Tests.ExtensionHosting.RoomEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An extension turns, mirrors, merges and splits rooms as the menu does, and the view of the user stays as it is.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomWorkTests
{
    private static readonly RectTransformation s_clockwise = new() { QuadrantRotation = -1 };

    private static readonly Dictionary<string, (Func<RoomEditRig, LevelChange> Edit, Action<RoomEditRig> ByHand)> s_pairs = new()
    {
        ["turn clockwise"] = (
            static rig => new TurnRooms([rig.IdOf(rig.Hall), rig.IdOf(rig.Next)], RoomTurn.Clockwise),
            static rig => Turn(rig, s_clockwise, rig.Hall, rig.Next)),
        ["turn a room without its portals"] = (
            static rig => new TurnRooms([rig.IdOf(rig.Next)], RoomTurn.Counterclockwise) { WithPortals = true },
            static rig => Turn(rig, new RectTransformation { QuadrantRotation = 1 }, rig.Next)),
        ["mirror along X with a flip room"] = (
            static rig => new TurnRooms([rig.IdOf(rig.Loft), rig.IdOf(rig.Flipped)], RoomTurn.MirrorX),
            static rig => Turn(rig, new RectTransformation { MirrorX = true }, rig.Loft, rig.Attic)),
        ["mirror along Z"] = (
            static rig => new TurnRooms([rig.IdOf(rig.Hall), rig.IdOf(rig.Next)], RoomTurn.MirrorZ),
            static rig => Turn(rig, new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, rig.Hall, rig.Next)),
        ["merge"] = (
            static rig => new MergeRooms([rig.IdOf(rig.Hall), rig.IdOf(rig.Next)]) { AllowOversized = true },
            static rig => Merge(rig, rig.Hall, rig.Next)),
        ["merge with a flip room"] = (
            static rig => new MergeRooms([rig.IdOf(rig.Next), rig.IdOf(rig.Flipped)]) { AllowOversized = true, AllowOverlap = true },
            static rig => Merge(rig, rig.Next, rig.Attic)),
        ["cut off"] = (
            static rig => new SplitRoom(rig.IdOf(rig.Hall), new SectorArea(1, 1, 18, 7)),
            static rig => Split(rig, rig.Hall, new RectangleInt2(1, 1, 18, 7))),
        ["split within a room"] = (
            static rig => new SplitRoom(rig.IdOf(rig.Hall), new SectorArea(2, 2, 5, 4)),
            static rig => Split(rig, rig.Hall, new RectangleInt2(2, 2, 6, 5))),
        ["split a room with a flip room"] = (
            static rig => new SplitRoom(rig.IdOf(rig.Flipped), new SectorArea(0, 0, 8, 4)),
            static rig => Split(rig, rig.Attic, new RectangleInt2(0, 0, 7, 3)))
    };

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEditIsTheSameAsTheWorkByHand(TRVersion.Game version)
        => Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, s_pairs.SelectMany(pair => CompareWithWorkByHand(pair.Key, version, rig => [pair.Value.Edit(rig)], pair.Value.ByHand))));

    [TestMethod]
    public void WhatIsNotPossible_ChangesNothingAndHasAReason()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId attic = rig.IdOf(rig.Attic);
        RoomId loft = rig.IdOf(rig.Loft);
        Room far = rig.Level.Rooms[10] = new Room(rig.Level, 5, 5, Vector3.One, "Far") { Position = rig.Hall.Position + new VectorInt3(40, 0, 0) };
        string before = rig.Save();

        (LevelChange[] Changes, string Reason)[] edits =
        [
            ([new TurnRooms([], RoomTurn.MirrorX)], "There is no room to turn."),
            ([new TurnRooms([hall], (RoomTurn)9)], "RoomTurn"),
            ([new TurnRooms([hall], RoomTurn.Clockwise)], "The rooms have portals to other rooms, and the edit does not say that they go."),
            ([new TurnRooms([loft, RoomId.CreateNew()], RoomTurn.Clockwise)], "The level does not have this room any more."),
            ([new MergeRooms([attic, rig.IdOf(rig.Flipped)])], "A merge needs at least two rooms."),
            ([new MergeRooms([attic, loft])], "The rooms overlap: Attic, Loft."),
            ([new MergeRooms([hall, rig.IdOf(far)])], "A room is from 3 to 32 sectors long and wide, or up to 255 with AllowOversized."),
            ([new SplitRoom(hall, new SectorArea(0, 0, 1, 1))], "With the walls around them, the sectors are less than 3 long or wide."),
            ([new SplitRoom(hall, new SectorArea(18, 1, 3, 1))], "The room has 20 by 20 sectors, and this one is outside of it."),
            ([new SplitRoom(hall, new SectorArea(2, 2, 2, 2)), new ChangeRoom(hall) { Name = "Big" }], "Rooms are turned, mirrored, merged and split by an edit of its own.")
        ];

        foreach ((LevelChange[] changes, string reason) in edits)
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 0), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), reason);
            StringAssert.Contains(outcome.Reason, reason);
        }

        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Undo.UndoPossible);
        Assert.IsFalse(rig.Base.Workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AFullLevel_TakesNoSplit()
    {
        using var rig = new RoomEditRig(TRVersion.Game.TR4);
        int places = Math.Min(rig.Level.Settings.Engine.LimitOf(Limit.RoomMaxCount), Level.MaxNumberOfRooms);

        // One is left, and the flip room of the attic needs another one.
        for (int i = 0; rig.Level.ExistingRooms.Count < places - 1; i++)
            rig.Level.Rooms[i] ??= new Room(rig.Level, 3, 3, Vector3.One);

        LevelEditOutcome refused = rig.Apply(new SplitRoom(rig.IdOf(rig.Attic), new SectorArea(1, 1, 6, 3)));

        Assert.AreEqual((OutcomeKind.Refused, $"The level can have {places} rooms, and the edit needs more places than are free."), (refused.Kind, refused.Reason));
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new SplitRoom(rig.IdOf(rig.Hall), new SectorArea(1, 1, 18, 7))).Kind);
    }

    [TestMethod]
    public void ATurn_KeepsWhatIsSelected_AndTheCamera()
    {
        using var rig = new RoomEditRig();
        ISelectionService selection = rig.Base.Workspace.Selection;
        List<string> camera = WatchCamera(rig);

        selection.SelectRooms([rig.Hall, rig.Attic]);
        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(1, 2, 3, 2) });
        selection.SelectObject(rig.Base.Tree);

        LevelEditOutcome outcome = rig.Apply(new TurnRooms([rig.IdOf(rig.Hall), rig.IdOf(rig.Next)], RoomTurn.Clockwise));
        Room turned = rig.Level.Rooms[0];

        CollectionAssert.AreEqual(new[] { rig.IdOf(turned), rig.IdOf(rig.Level.Rooms[2]) }, outcome.AddedRooms.ToArray());
        Assert.AreNotSame(rig.Hall, turned);
        CollectionAssert.AreEqual(new[] { turned, rig.Attic }, selection.Rooms.ToArray());
        Assert.AreSame(rig.Base.Tree, selection.Object);

        // The second to fourth sector from the west in the third row is the third column from the south, seen after the turn.
        RectangleInt2 sectors = s_clockwise.TransformRect(new RectangleInt2(1, 2, 3, 2), new VectorInt2(20, 20));

        Assert.IsTrue(selection.Sectors.Region == sectors, selection.Sectors.Region.ToString());
        Assert.AreEqual(0, camera.Count, string.Join(", ", camera));
        Assert.AreEqual(0, outcome.AlsoDeleted.Count);

        rig.Apply(new TurnRooms([rig.IdOf(rig.Attic)], RoomTurn.MirrorX) { WithPortals = true });
        Assert.AreEqual(turned, selection.Room, "Work on another room leaves the first selected one.");
        Assert.IsTrue(selection.Sectors.Region == sectors);
        Assert.AreEqual(rig.Level.Rooms[1], selection.Rooms[1]);
        Assert.AreEqual(0, camera.Count, string.Join(", ", camera));
    }

    [TestMethod]
    public void WithPortals_NamesThePortalsThatWent()
    {
        using var rig = new RoomEditRig();
        ObjectId[] portals = [rig.IdOf(rig.Door), rig.IdOf(rig.Next.Portals.Single())];
        LevelEditOutcome outcome = rig.Apply(new TurnRooms([rig.IdOf(rig.Next)], RoomTurn.MirrorZ) { WithPortals = true });

        CollectionAssert.AreEquivalent(portals, outcome.AlsoDeleted.ToArray());
    }

    [TestMethod]
    public void AMergeAndASplit_KeepTheSelectedSectorsOnTheirPlace_AndTheIdsOfTheObjects()
    {
        using var rig = new RoomEditRig();
        ISelectionService selection = rig.Base.Workspace.Selection;
        List<string> camera = WatchCamera(rig);
        ObjectId[] objects = [.. rig.Hall.Objects.Concat(rig.Next.Objects).Select(rig.IdOf)];
        RoomId hall = rig.IdOf(rig.Hall);

        selection.SelectRooms([rig.Next, rig.Loft]);
        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(2, 3, 4, 4) });

        VectorInt2 place = new VectorInt2(2, 3) + rig.Next.SectorPos;
        LevelEditOutcome merged = rig.Apply(new MergeRooms([hall, rig.IdOf(rig.Next)]) { AllowOversized = true });

        CollectionAssert.AreEqual(new[] { rig.Hall, rig.Loft }, selection.Rooms.ToArray());
        Assert.AreEqual(place, selection.Sectors.Region.Bounds.Start + rig.Hall.SectorPos);
        CollectionAssert.IsSubsetOf(objects, rig.Hall.Objects.Select(rig.IdOf).ToArray());
        Assert.AreEqual(0, merged.AddedRooms.Count);

        // The part at the west end goes, so the numbers of the sectors change.
        LevelEditOutcome split = rig.Apply(new SplitRoom(hall, new SectorArea(1, 1, 4, rig.Hall.NumZSectors - 2)));
        Room made = rig.Level.ExistingRooms.Single(room => rig.IdOf(room) == split.AddedRooms.Single());

        CollectionAssert.AreEqual(new[] { rig.Hall, rig.Loft }, selection.Rooms.ToArray());
        Assert.AreEqual(place, selection.Sectors.Region.Bounds.Start + rig.Hall.SectorPos);
        Assert.AreEqual(rig.Hall, made.Portals.Single(portal => portal.AdjoiningRoom == rig.Hall).AdjoiningRoom);
        CollectionAssert.IsSubsetOf(objects, rig.Hall.Objects.Concat(made.Objects).Select(rig.IdOf).ToArray());
        Assert.AreEqual(0, camera.Count, string.Join(", ", camera));
        Assert.AreEqual(2, rig.Base.Edits.ReadUndoStepsAsync().Result.Count(static step => step.IsOwn));
    }

    // The flip room needs everything of the next room too, and gets copies.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheObjectsOfARoomWithoutAFlipRoom_AreTheOnesOfTheMergedRoom_AndTheFlipRoomHasCopies(bool byHand)
    {
        using var rig = new RoomEditRig();
        ISelectionService selection = rig.Base.Workspace.Selection;
        IOwnLevelData own = rig.Base.Services.GetForExtension<IOwnLevelData>();
        var statue = new StaticInstance { WadObjectId = rig.Base.Tree.WadObjectId, LuaName = "statue" };

        PositionBasedObjectInstance[] objects =
            [new LightInstance(LightType.Point), statue, new MemoInstance { Text = "Here" }, new BoxVolumeInstance(), new SphereVolumeInstance(), new ImportedGeometryInstance(), new SinkInstance()];

        foreach (PositionBasedObjectInstance instance in objects)
        {
            instance.Position = new Vector3(1536, 512, 1536);
            rig.Next.AddObject(rig.Level, instance);
        }

        TriggerInstance inHall = new(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Object, Target = statue };
        TriggerInstance inNext = new(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Object, Target = statue };

        rig.Hall.AddObject(rig.Level, inHall);
        rig.Next.AddObject(rig.Level, inNext);

        ObjectId[] ids = [.. objects.Append<ObjectInstance>(inNext).Select(rig.IdOf)];
        int before = rig.Attic.Objects.Count(), flippedBefore = rig.Flipped.Objects.Count(), inNextRoom = rig.Next.Objects.Count();
        int onlyOnce = rig.Next.Objects.Count(static instance => !instance.CopyToAlternateRooms);

        rig.Apply(new ChangeOwnData(ExtensionData.FromText(1, "x")) { Objects = [.. ids] });
        selection.SelectRooms([rig.Next]);
        selection.SelectObject(objects[0]);

        string start = rig.Show();

        if (byHand)
            Merge(rig, rig.Next, rig.Attic);
        else
            Assert.AreEqual(OutcomeKind.Done, rig.Apply(new MergeRooms([rig.IdOf(rig.Next), rig.IdOf(rig.Attic)]) { AllowOverlap = true, AllowOversized = true }).Kind);

        string merged = rig.Show();

        AssertMerged();
        rig.Undo.Undo();
        SectorEditRig.AssertSame(start, rig.Show(), "undone");
        rig.Undo.Redo();
        SectorEditRig.AssertSame(merged, rig.Show(), "redone");
        AssertMerged();

        void AssertMerged()
        {
            foreach (PositionBasedObjectInstance instance in objects)
                Assert.AreSame(rig.Attic, instance.Room, instance.ToString());

            Assert.AreSame(objects[0], selection.Object);
            Assert.AreEqual("statue", statue.LuaName);
            Assert.AreSame(statue, inHall.Target);
            Assert.AreEqual((before + inNextRoom, flippedBefore + inNextRoom - onlyOnce), (rig.Attic.Objects.Count(), rig.Flipped.Objects.Count()));

            ObjectId?[] kept = [.. own.Read()!.Objects];
            HashSet<ObjectId> inAttic = [.. rig.Attic.AnyObjects.Select(rig.IdOf)];

            Assert.AreEqual(ids.Length, kept.Length);
            Assert.IsTrue(kept.All(id => inAttic.Contains(id!.Value)), "own data");

            if (!byHand)
                CollectionAssert.AreEqual(ids, kept.Select(static id => id!.Value).ToArray());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OneSideOfAFlipPair_StandsForBoth_SoItsPortalsToTheOtherRoomsStay(bool isFlipped)
    {
        using var rig = new RoomEditRig();
        Room side = isFlipped ? rig.Flipped : rig.Attic;

        IReadOnlyList<Room> turned = rig.Base.Workspace.Get<RoomTransforms>().Transform([rig.Loft, side], s_clockwise, static _ => throw new AssertFailedException("No portal leads to another room."))!;
        Room loft = rig.Level.Rooms[3];
        Room attic = rig.Level.Rooms[1];

        Assert.AreEqual(3, turned.Count);
        Assert.AreEqual(attic, loft.Portals.Single().AdjoiningRoom);
        CollectionAssert.AreEqual(new[] { loft, loft }, attic.Versions.Select(static version => version.Portals.Single().AdjoiningRoom).ToArray());
    }

    // A portal of the hall that several parts of the split room meet keeps its id once.
    [TestMethod]
    public void ACutPortal_KeepsItsId_AndEveryIdIsThereOnce()
    {
        using var rig = new RoomEditRig();
        RectangleInt2 door = rig.Door.Area;

        LevelEditOutcome outcome = rig.Apply(new SplitRoom(rig.IdOf(rig.Hall), new SectorArea(1, 1, 18, door.Y0)));
        LevelContent content = rig.Base.Extension.Read()!;

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual(content.Objects.Count, content.Objects.Select(static item => item.Id).Distinct().Count());

        HashSet<ObjectId> gone = [.. outcome.AlsoDeleted];

        Assert.IsFalse(content.Objects.Any(item => gone.Contains(item.Id)));
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeRoom(outcome.AddedRooms[0]) { Name = "Part" }).Kind);
    }

    private static List<string> WatchCamera(RoomEditRig rig)
    {
        var view = new RecordingCameraView();

        ((CameraRequests)rig.Base.Services.GetRequiredService<ICameraRequests>()).Attach(view);

        return view.Requests;
    }

    private static void Turn(RoomEditRig rig, RectTransformation transformation, params Room[] rooms)
        => WorkByHand(rig, () => rig.Base.Workspace.Get<RoomTransforms>().Transform(rooms, transformation, static _ => true));

    private static void Merge(RoomEditRig rig, params Room[] rooms)
        => WorkByHand(rig, () => rig.Base.Workspace.Get<RoomMerging>().Merge(rooms, static _ => true, static (_, _) => true));

    private static void Split(RoomEditRig rig, Room room, RectangleInt2 sectors)
        => WorkByHand(rig, () => rig.Base.Workspace.Get<RoomSplitting>().Split(room, sectors));

    // A save holds the selected room.
    private static void WorkByHand(RoomEditRig rig, Action work)
    {
        work();
        rig.Base.Workspace.Get<RoomNavigation>().SelectRooms([rig.Level.Rooms[0]]);
    }
}
