using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.LevelFiles;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.Extensions;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What extensions keep in the file of the level: an edit changes it in one step with everything else, each extension sees only its own, and it belongs to the file and not to the rooms.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class OwnLevelDataTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    private static readonly ExtensionData s_first = ExtensionData.FromText(1, "first");
    private static readonly ExtensionData s_second = ExtensionData.FromText(2, "second");

    [TestMethod]
    public void AnEditChangesTheDataAndTheLevelInOneStep()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        string before = rig.Save();
        int notices = 0;

        rig.Extension.Changed += () => notices++;
        Assert.IsNull(own.Read());

        LevelEditOutcome outcome = rig.Apply(new ChangeOwnData(s_first), new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 7 });

        Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
        Assert.AreEqual(s_first, own.Read()?.Data);
        Assert.AreEqual("first", own.Read()?.Data.ReadText());
        Assert.IsTrue(rig.Workspace.Document.HasUnsavedChanges);
        Assert.AreNotEqual(0, notices);

        string after = rig.Save();
        notices = 0;

        rig.Workspace.Undo.Undo();
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible, "It was one step.");
        Assert.AreEqual(before, rig.Save());
        Assert.IsNull(own.Read());
        Assert.AreNotEqual(0, notices);
        notices = 0;

        rig.Workspace.Undo.Redo();
        Assert.AreEqual(after, rig.Save());
        Assert.AreEqual(s_first, own.Read()?.Data);
        Assert.AreNotEqual(0, notices);
    }

    [TestMethod]
    public void DataAloneIsAStepWithAName_AndCanBeRemoved()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        string before = rig.Save();

        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(new ChangeOwnData(s_first)).Kind);
        Assert.AreEqual("Tidy up", rig.Workspace.Undo.Bridge.NextUndoDescription);

        rig.Workspace.Document.MarkSaved();
        Assert.AreEqual(LevelEditOutcomeKind.Unchanged, rig.Apply(new ChangeOwnData(ExtensionData.FromText(1, "first"))).Kind);
        Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);

        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(new ChangeOwnData(s_second)).Kind);
        Assert.IsTrue(rig.Workspace.Document.HasUnsavedChanges);
        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(new ChangeOwnData(null)).Kind);
        Assert.IsNull(own.Read());
        Assert.AreEqual(before, rig.Save(), "Nothing is left of the data.");
        Assert.AreEqual(LevelEditOutcomeKind.Unchanged, rig.Apply(new ChangeOwnData(null)).Kind);

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(s_second, own.Read()?.Data);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(s_first, own.Read()?.Data);

        // No data and data of no bytes are not the same.
        rig.Apply(new ChangeOwnData(new ExtensionData(5, default)));
        Assert.AreEqual((5, 0), (own.Read()?.Data.Version, own.Read()?.Data.Bytes.Length));
    }

    [TestMethod]
    public void TwoExtensionsHaveTheirOwnData()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData notes = rig.Services.GetForExtension<IOwnLevelData>("Notes");
        IOwnLevelData stairs = rig.Services.GetForExtension<IOwnLevelData>("Stairs");

        Apply("Notes", s_first);
        Apply("Stairs", s_second);
        Assert.AreEqual((s_first, s_second), (notes.Read()?.Data, stairs.Read()?.Data));
        CollectionAssert.AreEqual(new[] { "Notes", "Stairs" }, rig.Level.ExtensionParts.Parts.Select(static part => part.Name).ToArray());

        Apply("Notes", null);
        Assert.AreEqual((null, s_second), (notes.Read()?.Data, stairs.Read()?.Data));

        rig.Workspace.Undo.Undo();
        rig.Workspace.Undo.Undo();
        Assert.AreEqual((s_first, null), (notes.Read()?.Data, stairs.Read()?.Data));

        void Apply(string extension, ExtensionData? data)
            => Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Services.GetForExtension<ILevelEdits>(extension).ApplyAsync(new LevelEdit("Keep", [new ChangeOwnData(data)])).Result.Kind);
    }

    [TestMethod]
    public void ARefusedEditLeavesTheData()
    {
        using var rig = new LevelEditRig();

        rig.Apply(new ChangeOwnData(s_first));

        string before = rig.Save();

        AssertRefused("The edit changes the data of the extension twice.", new ChangeOwnData(s_second), new ChangeOwnData(s_first));
        AssertRefused("The level does not have this object any more.", new ChangeOwnData(s_second), new DeleteObject(new ObjectId(-1)));

        rig.User.IsDragging = true;
        Assert.AreEqual(LevelEditOutcomeKind.Refused, rig.Apply(new ChangeOwnData(s_second)).Kind);
        Assert.AreEqual(before, rig.Save());

        void AssertRefused(string reason, params LevelChange[] changes)
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((LevelEditOutcomeKind.Refused, reason), (outcome.Kind, outcome.Reason));
            Assert.AreEqual(before, rig.Save());
        }
    }

    [TestMethod]
    public void AnotherLevelHasItsOwnData_AndIsSafeFromALateEdit()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        int opened = 0;

        rig.Apply(new ChangeOwnData(s_first));

        long read = rig.Extension.Revision;
        Level first = rig.Level;

        rig.Extension.Opened += () => opened++;
        ActivatorUtilities.CreateInstance<LevelFileServices>(rig.Services, new RecordedRecentLevelFiles()).Install(Level.CreateSimpleLevel(TRVersion.Game.TR4), Path.Combine(Path.GetTempPath(), "Other.prj2"));

        Assert.AreEqual(1, opened);
        Assert.IsNull(own.Read());
        Assert.AreEqual("The level has changed since it was read.", rig.Apply(new LevelEdit("Late", [new ChangeOwnData(s_second)]) { ExpectedRevision = read }).Reason);
        Assert.IsNull(own.Read());

        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(new ChangeOwnData(s_second)).Kind);
        Assert.AreEqual(s_second, own.Read()?.Data);
        Assert.AreEqual("first", OwnTextOf(first));
    }

    [TestMethod]
    public void WhatHappensToTheRoomsDoesNotTouchTheData()
    {
        using var rig = new LevelEditRig();

        rig.Apply(new ChangeOwnData(s_first));

        ExtensionParts parts = rig.Level.ExtensionParts;

        rig.Workspace.Get<LevelClipboard>().AddRooms(rig.Workspace.Get<LevelClipboard>().CopyRooms(Vector2.Zero), new VectorInt2(40, 0));

        Room copy = rig.Level.ExistingRooms[^1];
        RoomId id = rig.IdOf(copy);

        foreach (LevelChange change in new LevelChange[]
        {
            new ResizeRoom(id, new SectorArea(0, 0, copy.NumXSectors + 1, copy.NumZSectors + 1)) { WithPortals = true, WithTriggers = true },
            new MoveRoom(id, copy.WorldPos + new Vector3(4096, 256, 0)) { WithPortals = true },
            new DeleteRoom(id) { WithPortals = true, WithTriggers = true }
        })
        {
            LevelEditOutcome outcome = rig.Apply(change);

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
            Assert.AreSame(parts, rig.Level.ExtensionParts);
        }
    }

    [TestMethod]
    public void RoomsAndObjectsInTheClipboardTakeNoDataAlong()
    {
        byte[] rooms;
        byte[] instance;

        using (var rig = new LevelEditRig())
        {
            rig.Apply(new ChangeOwnData(ExtensionData.FromText(1, "stays behind")));
            rig.Workspace.Selection.SelectObject(rig.Memo);
            rooms = ClipboardHelper.ToBytes(rig.Workspace.Get<LevelClipboard>().CopyRooms(Vector2.Zero));
            instance = ClipboardHelper.ToBytes(rig.Workspace.Get<LevelClipboard>().Copy(rig.Memo));
        }

        Assert.AreEqual(-1, rooms.AsSpan().IndexOf("stays behind"u8));
        Assert.AreEqual(-1, instance.AsSpan().IndexOf("stays behind"u8));

        using var target = new LevelEditRig();

        target.Apply(new ChangeOwnData(s_first));
        target.Workspace.Get<LevelClipboard>().AddRooms(ClipboardHelper.FromBytes<RoomClipboardData>(rooms)!, new VectorInt2(40, 0));
        Assert.AreEqual(s_first, target.Services.GetForExtension<IOwnLevelData>().Read()?.Data);
    }

    [TestMethod]
    public void TheDataNamesRoomsAndObjects_AlsoAfterTheLevelWasOpenedAgain()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        RoomId hall = rig.IdOf(rig.Hall);
        ObjectId wolf = rig.IdOf(rig.Wolf);
        ObjectId tree = rig.IdOf(rig.Tree);
        ObjectId trigger = rig.IdOf(rig.Hall.Triggers.Single());
        var change = new ChangeOwnData(s_first) { Rooms = [hall, null], Objects = [tree, wolf, trigger] };

        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(change).Kind);
        Assert.AreEqual(new OwnLevelData(s_first) { Rooms = [hall, null], Objects = [tree, wolf, trigger] }, own.Read());
        Assert.AreEqual(LevelEditOutcomeKind.Unchanged, rig.Apply(change).Kind);

        rig.Apply(new DeleteObject(wolf));
        Assert.IsNull(own.Read()?.Objects[1]);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(wolf, own.Read()?.Objects[1]);

        // The same data with other objects is a change.
        Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(change with { Objects = [wolf] }).Kind);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(3, own.Read()?.Objects.Count);

        Level again = Load(rig.Save());

        ActivatorUtilities.CreateInstance<LevelFileServices>(rig.Services, new RecordedRecentLevelFiles()).Install(again, Path.Combine(Path.GetTempPath(), "Again.prj2"));

        OwnLevelData read = own.Read()!;
        LevelContent content = rig.Extension.Read()!;

        Assert.AreNotEqual(hall, read.Rooms[0]);
        Assert.AreEqual(rig.Hall.Name, content.Rooms.Single(room => room.Id == read.Rooms[0]).Name);
        Assert.IsNull(read.Rooms[1]);
        CollectionAssert.AreEqual(
            new[] { LevelObjectKind.Static, LevelObjectKind.Moveable, LevelObjectKind.Trigger },
            read.Objects.Select(id => content.Objects.Single(instance => instance.Id == id).Kind).ToArray());
    }

    [TestMethod]
    public void AnEditCanNameWhatItAdds_AndNothingUnknown()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        string before = rig.Save();
        ObjectId added = ObjectId.CreateNew();
        RoomId room = RoomId.CreateNew();

        // The data can stand before what it names.
        LevelEditOutcome outcome = rig.Apply(
            new ChangeOwnData(s_first) { Rooms = [room], Objects = [added] },
            new AddRoom(rig.Hall.WorldPos + new Vector3(61440, 0, 0), 6, 6, 2048) { Id = room },
            new AddObject(LevelObjectKind.Memo, rig.IdOf(rig.Hall), rig.Hall.WorldPos + new Vector3(2048)) { Id = added });

        Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
        Assert.AreEqual(new OwnLevelData(s_first) { Rooms = [room], Objects = [added] }, own.Read());
        Assert.IsNotNull(Load(rig.Save()).ExtensionParts.Parts.Single().Objects.Single().Find<MemoInstance>(static _ => true));

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());

        Assert.AreEqual("The level does not have this room any more.", rig.Apply(new ChangeOwnData(s_first) { Rooms = [new RoomId(-1)] }).Reason);
        Assert.AreEqual("The level does not have this object any more.", rig.Apply(new ChangeOwnData(s_first) { Objects = [new ObjectId(-1)] }).Reason);
        Assert.IsNull(own.Read());
    }

    [TestMethod]
    public void TheDataFollowsATurnedRoomAndACutTrigger_AndTheirUndo()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        TriggerInstance trigger = rig.Hall.Triggers.Single();

        rig.Apply(new ChangeOwnData(s_first) { Rooms = [rig.IdOf(rig.Hall)], Objects = [rig.IdOf(trigger)] });

        OwnLevelData before = own.Read()!;

        // By hand the room is another instance then, which has an id of its own.
        rig.Workspace.Get<RoomTransforms>().Transform([rig.Hall], new RectTransformation { QuadrantRotation = 1 }, static _ => true);
        Assert.AreEqual(before.Objects[0], own.Read()?.Objects[0]);
        Assert.AreEqual(rig.IdOf(trigger.Room), own.Read()?.Rooms[0]);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, own.Read());

        // The data of the same edit follows too.
        var smaller = new SectorArea(0, 0, rig.Hall.NumXSectors, rig.Hall.NumZSectors - 1);

        foreach (LevelChange[] changes in new LevelChange[][]
        {
            [new ResizeRoom(before.Rooms[0]!.Value, smaller) { WithPortals = true, WithTriggers = true }],
            [new ResizeRoom(before.Rooms[0]!.Value, smaller) { WithPortals = true, WithTriggers = true }, new ChangeOwnData(s_second) { Objects = [before.Objects[0]] }]
        })
        {
            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, outcome.Reason);
            Assert.AreNotSame(trigger, rig.Hall.Triggers.Single());
            Assert.AreEqual(before.Objects[0], own.Read()?.Objects[0]);
            Assert.IsNotNull(Load(rig.Save()).ExtensionParts.Parts.Single().Objects.Single().Find<TriggerInstance>(static _ => true));
            rig.Workspace.Undo.Undo();
            Assert.AreEqual(before, own.Read());
        }
    }

    [TestMethod]
    [Timeout(60000)]
    public void TheDataOfAStrokeJoinsItsStep_AndACancelledStrokeTakesItBack()
    {
        using var rig = new LevelEditRig();
        IOwnLevelData own = rig.Services.GetForExtension<IOwnLevelData>();
        var work = new GuidedStroke(rig);

        Assert.AreEqual(LevelEditOutcomeKind.Applied, work.Apply(new ChangeOwnData(s_first)).Kind);
        Assert.AreEqual(LevelEditOutcomeKind.Applied, work.Apply(new ChangeOwnData(s_second), new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 7 }).Kind);
        work.Strokes.Release(work.Stroke);
        work.End();

        Assert.AreEqual(s_second, own.Read()?.Data);

        string after = rig.Save();
        var cancelled = new GuidedStroke(rig);

        cancelled.Apply(new ChangeOwnData(null));
        Assert.IsNull(own.Read());
        cancelled.Strokes.Cancel(cancelled.Stroke);
        cancelled.End();
        Assert.AreEqual(after, rig.Save());

        rig.Workspace.Undo.Undo();
        Assert.IsNull(own.Read(), "The first stroke is one step.");
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void ASavedLevelHasTheDataAgain()
    {
        using var rig = new LevelEditRig();

        rig.Apply(new ChangeOwnData(s_first));

        Assert.AreEqual("first", OwnTextOf(Load(rig.Save())));
    }

    private static Level Load(string bytes)
    {
        using var file = new MemoryStream(Convert.FromHexString(bytes));

        return Prj2Loader.LoadFromPrj2("level.prj2", file, null, default, new Prj2Loader.Settings());
    }

    private static string? OwnTextOf(Level level)
        => level.ExtensionParts.Find("TEST.Test") is { } part ? new ExtensionData(part.Version, part.Content).ReadText() : null;
}
