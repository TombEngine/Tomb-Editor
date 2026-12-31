using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Numerics;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The edits that extensions make to the open level: all or nothing, one step for each, and none while something else works with the level.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelEditsTests
{
    // The notices of the change tell the extension that it is its own.
    [TestMethod]
    public void AllThatAnEditChanges_IsByItsExtension_AndAnUndoIsNot()
    {
        using var rig = new LevelEditRig();
        var notices = rig.Services.GetRequiredService<ExtensionNotices>();
        var authors = new List<string?>();

        rig.Services.GetRequiredService<IMessenger>().Register<LevelChangedMessage>(this, (_, _) => authors.Add(notices.Author));

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeRoom(rig.IdOf(rig.Hall)) { Name = "Hall" }, new DeleteObject(rig.IdOf(rig.Lamp))).Kind);
        Assert.AreEqual("test.test", authors.Distinct().Single());

        authors.Clear();
        rig.Workspace.Undo.Undo();
        Assert.IsNull(authors.Distinct().Single());
    }

    [TestMethod]
    public void OneWrongChange_AndNothingIsDone()
    {
        (string Name, Func<LevelEditRig, LevelChange> Change, string Reason)[] wrong =
        [
            ("object gone", static _ => new DeleteObject(new ObjectId(-1)), "The level does not have this object any more."),
            ("object twice", static rig => new DeleteObject(rig.IdOf(rig.Memo)), "The object is named by two changes."),
            ("trigger", static rig => new DeleteObject(rig.IdOf(rig.Hall.Triggers.Single())), "Portals and triggers have changes of their own."),
            ("room gone", static _ => new ChangeRoom(new RoomId(-1)), "The level does not have this room any more."),
            ("room twice", static rig => new ChangeRoom(rig.IdOf(rig.Hall)), "The room is named by two changes."),
            ("room without a name", static rig => new ChangeRoom(rig.IdOf(rig.Attic)) { Name = " " }, "A room needs a name."),
            ("tag of two words", static rig => new ChangeRoom(rig.IdOf(rig.Attic)) { Tags = ["very dark"] }, "A tag of a room is one word: 'very dark'."),
            ("place", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { Position = new Vector3(0, float.NaN, 0) }, "A place or an angle is not a number."),
            ("angle", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { RotationY = float.PositiveInfinity }, "A place or an angle is not a number."),
            ("no angle", static rig => new ChangeObject(rig.IdOf(rig.Camera)) { RotationY = 1 }, "The object cannot be turned around this axis in the engine of the level."),
            ("tilt of a moveable", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { RotationX = 1 }, "The object cannot be turned around this axis in the engine of the level."),
            ("tilt", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { RotationX = 91 }, "The tilt has to be from -90 to 90 degrees."),
            ("no scale", static rig => new ChangeObject(rig.IdOf(rig.Tree)) { Scale = 2 }, "The object has no scale in the engine of the level."),
            ("no size", static rig => new ChangeObject(rig.IdOf(rig.Tree)) { Size = Vector3.One }, "The object has no size of its own."),
            ("no color", static rig => new ChangeObject(rig.IdOf(rig.Camera)) { Color = Vector3.One }, "The object cannot have a color of its own in this level."),
            ("color", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { Color = new Vector3(1, 1, 2.1f) }, "Red, green and blue have to be from 0 to 2."),
            ("no slot", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { Slot = Tree }, "The object shows nothing from a wad that can be changed here."),
            ("slot of another kind", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { Slot = Tree }, "The slot is for another kind of object."),
            ("slot missing", static rig => new ChangeObject(rig.IdOf(rig.Tree)) { Slot = new WadSlot(WadObjectKind.Static, 99) }, "No wad of the level has something in slot 99."),
            ("no OCB", static rig => new ChangeObject(rig.IdOf(rig.Lamp)) { Ocb = 1 }, "The object has no OCB in the engine of the level."),
            ("OCB", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 40000 }, "The OCB has to be from -32768 to 32767."),
            ("no Lua name", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { LuaName = "x" }, "The object has no Lua name in the engine of the level."),
            ("no text", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { Text = "x" }, "Only a memo has a text."),
            ("no sound", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { Sound = 1 }, "Only a sound source has a sound."),
            ("sound", static rig => new ChangeObject(rig.IdOf(rig.Sound)) { Sound = -5 }, "The number of a sound cannot be below 0."),
            ("moveable in a flipped room", static rig => new ChangeObject(rig.IdOf(rig.Wolf)) { Room = rig.IdOf(rig.Attic) }, "A flipped room cannot have moveables."),
            ("new moveable in a flipped room", static rig => new AddObject(LevelObjectKind.Moveable, rig.IdOf(rig.Attic), default) { Slot = Wolf }, "A flipped room cannot have moveables."),
            ("new trigger", static rig => new AddObject(LevelObjectKind.Trigger, rig.IdOf(rig.Hall), default), "Objects of this kind cannot be added here."),
            ("new volume", static rig => new AddObject(LevelObjectKind.Volume, rig.IdOf(rig.Hall), default), "The engine of the level has no volumes."),
            ("type of a light", static rig => new AddObject(LevelObjectKind.Light, rig.IdOf(rig.Hall), default) { Type = "2" }, "There is no type '2' for this kind of object."),
            ("type of a camera", static rig => new AddObject(LevelObjectKind.Camera, rig.IdOf(rig.Hall), default) { Type = "Point" }, "There is no type 'Point' for this kind of object."),
            ("new object without a slot", static rig => new AddObject(LevelObjectKind.Static, rig.IdOf(rig.Hall), default), "A moveable, a static mesh and a sprite need a slot."),
            ("new object with a missing slot", static rig => new AddObject(LevelObjectKind.Static, rig.IdOf(rig.Hall), default) { Slot = new WadSlot(WadObjectKind.Static, 0) }, "No wad of the level has something in slot 0.")
        ];

        using var rig = new LevelEditRig();
        rig.Hall.AlternateRoom = rig.Attic;
        rig.Attic.AlternateBaseRoom = rig.Hall;
        rig.Hall.AlternateGroup = rig.Attic.AlternateGroup = 1;

        string before = rig.Save();
        long revision = rig.Extension.Revision;

        foreach ((string name, Func<LevelEditRig, LevelChange> change, string reason) in wrong)
        {
            LevelEditOutcome outcome = rig.Apply(new ChangeObject(rig.IdOf(rig.Memo)) { Text = "Changed" }, new ChangeRoom(rig.IdOf(rig.Hall)) { Name = "Changed" }, change(rig));

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, reason, 2, revision), (outcome.Kind, outcome.Refusal, outcome.Reason, outcome.RefusedChange, outcome.Revision), name);
            Assert.AreEqual(before, rig.Save(), name);
        }

        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void TheLimitsOfAScaleAndASize()
    {
        using var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        RoomId hall = rig.IdOf(rig.Hall);

        AssertReason("The scale has to be from 0.015625 to 128.", new ChangeObject(rig.IdOf(rig.Tree)) { Scale = 0 });
        AssertReason("The scale has to be from 0.015625 to 128.", new ChangeObject(rig.IdOf(rig.Tree)) { Scale = float.NaN });
        AssertReason("The scale has to be from 1 to 128.", new AddObject(LevelObjectKind.Volume, hall, default) { Type = "Sphere", Scale = 0.5f });
        AssertReason("Each edge has to be from 32 to 65535 units long.", new AddObject(LevelObjectKind.Volume, hall, default) { Size = new Vector3(64, 64, 16) });
        AssertReason("There is no type 'Undefined' for this kind of object.", new AddObject(LevelObjectKind.Volume, hall, default) { Type = "Undefined" });

        void AssertReason(string reason, LevelChange change)
            => Assert.AreEqual(reason, rig.Apply(change).Reason);
    }

    [TestMethod]
    public void AScaleAndATilt_AreNoChangeAsLongAsTheyStay()
    {
        using var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        ObjectId tree = rig.IdOf(rig.Tree);
        ObjectId wolf = rig.IdOf(rig.Wolf);

        rig.Tree.Scale = 2.0f;
        rig.Wolf.RotationX = 10.0f;
        rig.Wolf.Roll = 20.0f;

        // The trial that the rig makes before each says the same.
        AssertKind(OutcomeKind.Unchanged, new ChangeObject(tree) { RotationY = rig.Tree.RotationY });
        AssertKind(OutcomeKind.Unchanged, new ChangeObject(wolf) { RotationY = rig.Wolf.RotationY, Ocb = rig.Wolf.Ocb });
        AssertKind(OutcomeKind.Unchanged, new ChangeObject(tree) { Scale = 2.0f });
        AssertKind(OutcomeKind.Unchanged, new ChangeObject(wolf) { RotationX = 10.0f, Roll = 20.0f });
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);

        AssertKind(OutcomeKind.Done, new ChangeObject(tree) { Scale = 3.0f });
        AssertKind(OutcomeKind.Done, new ChangeObject(wolf) { RotationX = 11.0f });
        AssertKind(OutcomeKind.Done, new ChangeObject(wolf) { Roll = 21.0f });

        void AssertKind(OutcomeKind kind, LevelChange change)
            => Assert.AreEqual(kind, rig.Apply(change).Kind, change.ToString());
    }

    [TestMethod]
    public void AFailureOnTheWay_TakesAllOfItBack()
    {
        using var rig = new LevelEditRig();
        string before = rig.Save();
        var messenger = rig.Services.GetRequiredService<IMessenger>();
        bool isBroken = true;

        // A view that fails at the last change of the edit.
        messenger.Register<RoomPropertiesChangedMessage>(this, (_, _) =>
        {
            if (!isBroken)
                return;

            isBroken = false;
            throw new InvalidOperationException("The view is broken.");
        });

        LevelChange[] changes =
        [
            new DeleteObject(rig.IdOf(rig.Wolf)),
            new ChangeObject(rig.IdOf(rig.Lamp)) { Color = Vector3.Zero, RotationY = 5 },
            new AddObject(LevelObjectKind.Memo, rig.IdOf(rig.Hall), default),
            new ChangeRoom(rig.IdOf(rig.Attic)) { Name = "Loft" }
        ];

        LevelEditOutcome outcome = rig.Apply(changes);

        Assert.AreEqual((RefusalKind.Failed, "The change failed: The view is broken.", null), (outcome.Refusal, outcome.Reason, outcome.RefusedChange));
        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.IsFalse(rig.Workspace.Undo.RedoPossible);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(changes).Kind, "The next edit is a step again.");
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void WhenAFailureCannotBeTakenBack_TheOlderStepsGoToo()
    {
        using var rig = new LevelEditRig();
        ObjectId wolf = rig.IdOf(rig.Wolf);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeObject(wolf) { Ocb = 1 }).Kind);
        rig.Services.GetRequiredService<IMessenger>().Register<ObjectChangedMessage>(this, static (_, _) => throw new InvalidOperationException("The view is broken."));

        Assert.AreEqual(OutcomeKind.Refused, rig.Apply(new ChangeObject(wolf) { Ocb = 2 }).Kind);
        Assert.AreEqual(1, rig.Wolf.Ocb);
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible, "They may not fit the level any more.");
    }

    [TestMethod]
    public void WhatTheLevelHasAlready_IsNoStep()
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            using var rig = new LevelEditRig(version);
            LevelContent content = rig.Extension.Read()!;

            LevelChange[] changes =
            [
                .. content.Objects.Where(static instance => instance.Position is not null).Select(static instance => new ChangeObject(instance.Id)
                {
                    Room = instance.Room, Position = instance.Position, RotationY = instance.RotationY, RotationX = instance.RotationX, Roll = instance.Roll, Scale = instance.Scale, Size = instance.Size,
                    Color = instance.Color, Slot = instance.Slot, Ocb = instance.Ocb, LuaName = instance.LuaName ?? string.Empty, Text = instance.Text, Sound = instance.Sound
                }),
                .. content.Rooms.Select(static room => new ChangeRoom(room.Id) { Name = room.Name, Tags = room.Tags })
            ];

            LevelEditOutcome outcome = rig.Apply(changes);

            Assert.AreEqual((OutcomeKind.Unchanged, content.Revision, null, null), (outcome.Kind, outcome.Revision, outcome.Reason, outcome.Refusal));
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
            Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply().Kind, "An edit without changes.");
            Assert.AreEqual(OutcomeKind.Unchanged, rig.Apply(new ChangeObject(rig.IdOf(rig.Lamp)) { RotationY = 360 }).Kind, "A full turn.");
        }
    }

    [TestMethod]
    public void EditsFollowEachOther_AsLongAsTheyKnowTheLevel()
    {
        using var rig = new LevelEditRig();
        long read = rig.Extension.Read()!.Revision;

        LevelEditOutcome first = rig.Apply(new LevelEdit("First", [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 1 }]) { ExpectedRevision = read });
        Assert.AreEqual(OutcomeKind.Done, first.Kind);

        LevelEditOutcome late = rig.Apply(new LevelEdit("Late", [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 2 }]) { ExpectedRevision = read });
        Assert.AreEqual((RefusalKind.Changed, "The level has changed since it was read.", null), (late.Refusal, late.Reason, late.RefusedChange));
        Assert.AreEqual(1, rig.Wolf.Ocb);

        LevelEditOutcome second = rig.Apply(new LevelEdit("Second", [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 2 }]) { ExpectedRevision = first.Revision });
        Assert.AreEqual(OutcomeKind.Done, second.Kind);

        Assert.AreEqual("Second", rig.Workspace.Undo.Bridge.NextUndoDescription);
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(("First", (short)1), (rig.Workspace.Undo.Bridge.NextUndoDescription, rig.Wolf.Ocb));
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(0, rig.Wolf.Ocb);
    }

    [TestMethod]
    public void WhileSomethingElseWorksWithTheLevel_AnEditIsRefused()
    {
        using var rig = new LevelEditRig();
        LevelChange change = new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 1 };

        rig.User.IsDragging = true;
        AssertBusy("Something is being dragged right now.");

        rig.User.IsWindowOpen = true;
        AssertBusy("Close the window that is open over the main window first.");

        rig.User.IsDragging = rig.User.IsWindowOpen = false;

        using (rig.Workspace.Undo.BlockUndo("The settings are open."))
            AssertBusy("The settings are open.");

        Assert.AreEqual(0, rig.Wolf.Ocb);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(change).Kind);

        LevelEditOutcome? inside = null;
        rig.Services.GetRequiredService<IMessenger>().Register<ObjectChangedMessage>(this, (_, _) => inside = rig.Apply(new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 9 }));
        rig.Workspace.Undo.Undo();
        Assert.AreEqual((RefusalKind.Busy, "A step is being undone or redone right now."), (inside?.Refusal, inside?.Reason));
        Assert.AreEqual(0, rig.Wolf.Ocb);

        void AssertBusy(string reason)
        {
            LevelEditOutcome refused = rig.Apply(change);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Busy, reason), (refused.Kind, refused.Refusal, refused.Reason));
        }
    }

    [TestMethod]
    public void AUserWhoDoesNothing_IsNotBusy()
    {
        var user = new UserActivity();

        Assert.AreEqual((false, false), (user.IsWindowOpen, user.IsDragging));
    }

    [TestMethod]
    public void WithoutALevel_AnEditIsRefused()
    {
        var sessions = new Moq.Mock<ILevelSessionHost>();
        using var rig = new LevelEditRig();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), sessions.Object);

        LevelEditOutcome refused = edits.ApplyAsync(new LevelEdit("Tidy up", [])).Result;

        Assert.AreEqual((RefusalKind.NothingOpen, "No level is open."), (refused.Refusal, refused.Reason));
    }

    [TestMethod]
    public void InACommand_AnEditJoinsTheStepOfTheCommand()
    {
        using var rig = new LevelEditRig();
        string before = rig.Save();

        using (rig.Workspace.Undo.BeginNamedStep("Clear the room"))
        {
            Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 3 }).Kind);
            Assert.AreEqual(OutcomeKind.Done, rig.Apply(new DeleteObject(rig.IdOf(rig.Wolf))).Kind);
        }

        Assert.AreEqual("Clear the room", rig.Workspace.Undo.Bridge.NextUndoDescription);
        rig.Workspace.Undo.Undo();
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void TheOriginOfASelectedGroup_FollowsItsRoot()
    {
        using var rig = new LevelEditRig();
        rig.Workspace.Selection.SelectObjects([rig.Wolf, rig.Tree]);
        var group = (ObjectGroup)rig.Workspace.Selection.Object!;
        Vector3 before = group.Position;

        rig.Apply(new ChangeObject(rig.IdOf(rig.Wolf)) { Position = rig.Wolf.WorldPosition + new Vector3(512, 0, 0) });
        Assert.AreEqual(before + new Vector3(512, 0, 0), group.Position);

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, group.Position);
    }

    [TestMethod]
    public void AChangeThatFailsHalfway_LeavesTheLevelAsItWas()
    {
        using var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        var failing = new FailingStatic { WadObjectId = new WadStaticId(LevelEditRig.TreeSlot) };

        rig.Hall.AddObject(rig.Level, failing);

        string before = rig.Save();
        var plan = new LevelEditPlan();

        plan.Changes.Add(new(rig.Wolf, new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 7 }, null, null));
        plan.Changes.Add(new(failing, new ChangeObject(rig.IdOf(failing)) { RotationY = 90, Scale = FailingStatic.WrongScale }, null, null));

        Assert.ThrowsException<NotSupportedException>(() => rig.Services.GetRequiredService<ICurrent<LevelEditSteps>>().Value.Run("Tidy up", plan));

        Assert.AreEqual(before, rig.Save());
        Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
    }

    // The step goes on after the user ended the build, when the window of the build is closed.
    [TestMethod]
    [Timeout(60000)]
    public async Task TheStepOfABuild_CannotChangeTheLevel_AlsoAfterTheBuildEnded()
    {
        using var rig = new LevelEditRig();
        using var cancellation = new CancellationTokenSource();
        var builds = rig.Services.GetRequiredService<LevelBuilds>();
        var goOn = new TaskCompletionSource();
        var outcomes = new TaskCompletionSource<LevelEditOutcome[]>();
        var edit = new LevelEdit("Tidy up", [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 1 }]);

        builds.For("Late").AddStep(async _ =>
        {
            LevelEditOutcome during = await rig.Edits.ApplyAsync(edit);

            cancellation.Cancel();
            await goOn.Task;
            outcomes.SetResult([during, await rig.Edits.ApplyAsync(edit)]);
        });

        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => Task.Run(() => builds.RunSteps("Level.ten", isPreview: false, new Mock<IProgressReporter>().Object, cancellation.Token)));
        goOn.SetResult();

        foreach (LevelEditOutcome outcome in await outcomes.Task)
            Assert.AreEqual((OutcomeKind.Refused, "The level cannot be changed by the work before a build."), (outcome.Kind, outcome.Reason));

        Assert.AreEqual(0, rig.Wolf.Ocb);
        Assert.AreEqual(OutcomeKind.Done, rig.Apply(edit).Kind);
    }

    [TestMethod]
    public void NamesChangeTogether()
    {
        using var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        string before = rig.Save();
        ObjectId wolf = rig.IdOf(rig.Wolf);
        ObjectId tree = rig.IdOf(rig.Tree);

        Assert.AreEqual(OutcomeKind.Done, rig.Apply(new ChangeObject(wolf) { LuaName = "tree" }, new ChangeObject(tree) { LuaName = "wolf" }).Kind);
        Assert.AreEqual(("tree", "wolf"), (rig.Wolf.LuaName, rig.Tree.LuaName));
        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());

        LevelEditOutcome taken = rig.Apply(new ChangeObject(rig.IdOf(rig.Camera)) { LuaName = "eye" }, new ChangeObject(wolf) { LuaName = "tree" });
        Assert.AreEqual(("The Lua name 'tree' is used by another object.", 1), (taken.Reason, taken.RefusedChange));

        // The name of a deleted object is free, and a new object does not get a name that a later one brings along.
        string generated = "camera_" + (rig.Level.GetAllLuaNames().Count + 1);
        AddObject camera = new(LevelObjectKind.Camera, rig.IdOf(rig.Hall), default);
        LevelEditOutcome added = rig.Apply(new DeleteObject(tree), camera, camera with { LuaName = "tree" }, camera with { LuaName = generated });

        Assert.AreEqual(OutcomeKind.Done, added.Kind, added.Reason);

        Dictionary<ObjectId, string?> names = rig.Extension.Read()!.Objects.ToDictionary(static instance => instance.Id, static instance => instance.LuaName);
        CollectionAssert.AreEqual(new[] { "tree", generated }, added.Added.Skip(1).Select(id => names[id]).ToArray());
        StringAssert.StartsWith(names[added.Added[0]], "camera_");
        Assert.AreEqual(names.Values.OfType<string>().Count(), names.Values.OfType<string>().Distinct().Count());

        rig.Workspace.Undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    public void EachRoomIsLitOnce_AndTheSelectionStays()
    {
        using var rig = new LevelEditRig();
        List<Room> lit = [];
        List<object> changed = [];

        rig.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        rig.Workspace.Selection.SelectObject(rig.Memo);
        rig.Services.GetRequiredService<IMessenger>().Register<RoomsRelitMessage>(this, (_, message) => lit.AddRange(message.Rooms));
        rig.Services.GetRequiredService<IMessenger>().Register<RoomListChangedMessage>(this, (_, message) => changed.Add(message));

        AddObject light = new(LevelObjectKind.Light, rig.IdOf(rig.Hall), rig.Hall.WorldPos + new Vector3(2048));
        LevelEditOutcome outcome = rig.Apply(
            light, light, light with { Color = new Vector3(2, 0, 0) },
            new ChangeObject(rig.IdOf(rig.Lamp)) { Room = rig.IdOf(rig.Attic), Color = Vector3.Zero },
            new ChangeRoom(rig.IdOf(rig.Hall)) { Name = "A" }, new ChangeRoom(rig.IdOf(rig.Attic)) { Name = "B" });

        Assert.AreEqual(3, outcome.Added.Count, outcome.Reason);
        CollectionAssert.AreEquivalent(new[] { rig.Hall, rig.Attic }, lit);
        Assert.AreEqual(1, changed.Count);
        Assert.AreSame(rig.Memo, rig.Workspace.Selection.Object);
    }

    [TestMethod]
    public void AnEditOfAnotherThread_WaitsForTheUiThread()
    {
        using var rig = new LevelEditRig();
        var thread = new WaitingDispatcher();
        var edits = ActivatorUtilities.CreateInstance<LevelEdits>(rig.Services, ExtensionServiceAccess.Describe("Test"), thread);
        var edit = new LevelEdit("Tidy up", [new ChangeObject(rig.IdOf(rig.Wolf)) { Ocb = 1 }]);
        using var canceled = new CancellationTokenSource();

        Task<LevelEditOutcome> waiting = edits.ApplyAsync(edit);
        Assert.IsFalse(waiting.IsCompleted);
        thread.Run();
        Assert.AreEqual((OutcomeKind.Done, (short)1), (waiting.Result.Kind, rig.Wolf.Ocb));

        canceled.Cancel();
        Assert.IsTrue(edits.ApplyAsync(edit, canceled.Token).IsCanceled);
        Assert.ThrowsException<ArgumentException>(() => { _ = edits.ApplyAsync(edit with { Title = " " }); });
    }

    private static WadSlot Wolf => new(WadObjectKind.Moveable, LevelEditRig.WolfSlot);

    private static WadSlot Tree => new(WadObjectKind.Static, LevelEditRig.TreeSlot);

    private sealed class FailingStatic : StaticInstance, IScaleable
    {
        public const float WrongScale = 13;

        float IScaleable.Scale
        {
            get => Scale;
            set => Scale = value == WrongScale ? throw new NotSupportedException() : value;
        }
    }
}
