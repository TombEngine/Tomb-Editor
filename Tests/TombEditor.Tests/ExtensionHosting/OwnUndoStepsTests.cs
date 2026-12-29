using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Undo;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The steps that an extension makes outside a command: several edits as one, the list that tells its own from the others, and the undo of its newest one.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class OwnUndoStepsTests
{
    [TestMethod]
    public void AGroup_IsOneStepAcrossItsWaits_AndUndoAndRedoAreExact()
        => Run(static work =>
        {
            string before = work.Rig.Save();

            Task group = work.BeginGroup("Import the list");
            work.Do(() => work.Name("One"));
            work.Do(() => work.Apply(new ChangeSector(work.Hall, 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(256) } }));
            Assert.AreEqual("One", work.Rig.Hall.Name, "The level has each edit at once.");
            work.Do(() => work.Apply(new AddObject(LevelObjectKind.Memo, work.Hall, work.Rig.Hall.WorldPos)));
            work.End();
            Assert.IsTrue(group.IsCompletedSuccessfully);

            string after = work.Rig.Save();

            CollectionAssert.AreEqual(new[] { new UndoStep("Import the list", true) }, work.ReadSteps());
            work.Undo.Undo();
            Assert.AreEqual(before, work.Rig.Save());
            work.Undo.Redo();
            Assert.AreEqual(after, work.Rig.Save());

            // What comes after the group is no part of it.
            work.Name("Two");
            Assert.AreEqual("Tidy up", work.Undo.Bridge.NextUndoDescription);
        });

    [TestMethod]
    public void WhileAGroupWaits_TheUserWorksAndUndoes_AndTheNextEditStartsAnotherStep()
        => Run(static work =>
        {
            _ = work.BeginGroup("Import the list");
            work.Do(() => work.Name("One"));
            work.RenameByHand("Hand");
            work.Do(() => work.Name("Two"));
            work.Do(() => work.Name("Three"));

            UndoStep[] steps = [new("Import the list", true), new(work.ReadSteps()[1].Title, false), new("Import the list", true)];

            CollectionAssert.AreEqual(steps, work.ReadSteps());
            work.Undo.Undo();
            Assert.AreEqual("Hand", work.Rig.Hall.Name);
            work.Do(() => work.Name("Four"));
            work.Undo.Undo();
            work.Undo.Undo();
            Assert.AreEqual("One", work.Rig.Hall.Name);
            work.End();
        });

    [TestMethod]
    public void AGroupThatFails_LeavesAClosedStep_WhichTheExtensionCanTakeBack()
        => Run(static work =>
        {
            string before = work.Rig.Save();
            Task group = work.BeginGroup("Import the list");

            work.Do(() => work.Name("One"));
            work.Do(() => work.Name("Two"));
            work.Do(static () => throw new InvalidDataException("Line 3"));
            Assert.IsInstanceOfType(group.Exception?.InnerException, typeof(InvalidDataException));
            Assert.AreEqual("Two", work.Rig.Hall.Name);

            work.Name("Three");
            Assert.AreEqual(2, work.ReadSteps().Length);
            Assert.AreEqual(OutcomeKind.Done, work.UndoOwn().Kind);
            Assert.AreEqual(OutcomeKind.Done, work.UndoOwn().Kind);
            Assert.AreEqual(before, work.Rig.Save());
            Assert.IsFalse(work.Undo.UndoPossible);
        });

    [TestMethod]
    public void AGroup_DoesNotGoOnInAnotherLevel()
        => Run(static work =>
        {
            RoomId old = work.Hall;
            LevelEditOutcome? late = null;
            LevelEditOutcome? check = null;
            LevelEditOutcome? undo = null;

            _ = work.BeginGroup("Import the list");
            work.Do(() => work.Name("One"));
            work.Rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

            Room next = work.Rig.Workspace.Level.Rooms[0];
            string before = work.Rig.Save();

            work.Do(() =>
            {
                late = work.Rename(work.Rig.IdOf(next), "Late");
                check = work.Edits.CheckAsync(new LevelEdit("Late", [])).Result;
                undo = work.UndoOwn();
            });
            work.End();

            foreach (LevelEditOutcome? outcome in new[] { late, check, undo })
                Assert.AreEqual((RefusalKind.NothingOpen, "The level that these changes belong to is not open any more."), (outcome!.Refusal, outcome.Reason));

            Assert.AreEqual(before, work.Rig.Save());
            Assert.AreEqual(0, work.ReadSteps().Length);
            Assert.AreEqual(OutcomeKind.Done, work.Rename(work.Rig.IdOf(next), "Later").Kind, "After the group the extension changes the open level again.");
        });

    [TestMethod]
    public void AGroupInAGroupOrACommand_BelongsToItsStep()
        => Run(static work =>
        {
            Nest(() => work.Edits.RunGroupAsync("Outer", InnerAsync).GetAwaiter().GetResult());
            Assert.AreEqual(new UndoStep("Outer", true), work.ReadSteps().Single());

            var runs = work.Rig.Services.GetRequiredService<ExtensionRuns>();

            Nest(() =>
            {
                using ExtensionRun run = runs.BeginCommand("Tidy the rooms...");

                InnerAsync().GetAwaiter().GetResult();
            });
            Assert.AreEqual(new UndoStep("Tidy the rooms", true), work.ReadSteps()[0]);
            Assert.AreEqual(2, work.ReadSteps().Length);
            Assert.IsNull(runs.Current);

            async Task InnerAsync()
            {
                work.Name("One");
                await work.Edits.RunGroupAsync("Inner", () =>
                {
                    work.Name("Two");

                    return Task.CompletedTask;
                });
                work.Name("Three");
            }

            // The mark of a run goes with an async flow, and this method is none.
            static void Nest(Action action)
                => Task.Run(action).GetAwaiter().GetResult();
        });

    [TestMethod]
    public void OnlyTheNewestStep_AndOnlyTheOwnOne_IsUndone()
        => Run(static work =>
        {
            const string Refusal = "The newest undo step was not made by this extension.";
            ILevelEdits other = work.Rig.Services.GetForExtension<ILevelEdits>("Other");
            string nameBefore = work.Rig.Hall.Name;

            Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(work.UndoOwn()), "There is no step.");

            work.RenameByHand("Hand");
            Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(work.UndoOwn()));
            Assert.AreEqual("Hand", work.Rig.Hall.Name);

            work.Name("One");
            Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(other.UndoOwnAsync().Result));
            Assert.IsFalse(other.ReadUndoStepsAsync().Result[0].IsOwn);

            long revision = work.Rig.Extension.Revision;
            LevelEditOutcome stale = work.Edits.UndoOwnAsync(revision - 1).Result;

            Assert.AreEqual((RefusalKind.Changed, "One"), (stale.Refusal, work.Rig.Hall.Name));

            LevelEditOutcome done = work.Edits.UndoOwnAsync(revision).Result;

            Assert.AreEqual((OutcomeKind.Done, work.Rig.Extension.Revision, "Hand"), (done.Kind, done.Revision, work.Rig.Hall.Name));
            Assert.AreNotEqual(revision, done.Revision);
            Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(work.UndoOwn()), "Below it is a step of the user.");

            work.Undo.Redo();
            Assert.AreEqual(OutcomeKind.Done, work.UndoOwn().Kind, "A step that the user did again is still the one of the extension.");

            work.Undo.Undo();
            Assert.AreEqual(nameBefore, work.Rig.Hall.Name);

            work.Name("Two");
            work.Rig.User.IsWindowOpen = true;
            Assert.AreEqual(RefusalKind.Busy, work.UndoOwn().Refusal);
            work.Rig.User.IsWindowOpen = false;

            using (work.Undo.Bridge.BeginRun("Build level"))
                Assert.AreEqual(RefusalKind.Busy, work.UndoOwn().Refusal);

            Assert.AreEqual("Two", work.Rig.Hall.Name);

            static (RefusalKind?, string?) Describe(LevelEditOutcome outcome)
                => (outcome.Refusal, outcome.Reason);
        });

    [TestMethod]
    public void WhatAnotherExtensionChangesInAGroup_BelongsToTheStepOfTheGroup()
        => Run(static work =>
        {
            ILevelEdits other = work.Rig.Services.GetForExtension<ILevelEdits>("Other");

            _ = work.BeginGroup("Import the list");
            work.Do(() => work.Name("One"));
            work.Do(() => Assert.AreEqual(OutcomeKind.Done, other.ApplyAsync(new LevelEdit("Help", [new ChangeRoom(work.Hall) { Name = "Two" }])).Result.Kind));
            work.End();

            CollectionAssert.AreEqual(new[] { new UndoStep("Import the list", true) }, work.ReadSteps());
            Assert.IsFalse(other.ReadUndoStepsAsync().Result.Single().IsOwn);

            // Outside of the group they are two.
            Assert.AreEqual(OutcomeKind.Done, other.ApplyAsync(new LevelEdit("Help", [new ChangeRoom(work.Hall) { Name = "Three" }])).Result.Kind);
            CollectionAssert.AreEqual(new[] { new UndoStep("Help", false), new UndoStep("Import the list", true) }, work.ReadSteps());
        });

    private static void Run(Action<Work> body)
    {
        using var rig = new LevelEditRig();

        body(new Work(rig));
    }

    private sealed class Work(LevelEditRig rig)
    {
        private TaskCompletionSource<Action?> _next = new();

        public LevelEditRig Rig => rig;

        public ILevelEdits Edits { get; } = rig.Edits;

        public EditorUndoManager Undo => rig.Workspace.Undo;

        public RoomId Hall => rig.IdOf(rig.Hall);

        public Task BeginGroup(string title)
            => Edits.RunGroupAsync(title, async () =>
            {
                while (await _next.Task is { } work)
                    work();
            });

        /// <summary>Has the group work, which waits again when this returns.</summary>
        public void Do(Action work)
            => Give(work);

        public void End()
            => Give(null);

        public void Name(string name)
            => Assert.AreEqual(OutcomeKind.Done, Rename(Hall, name).Kind);

        public LevelEditOutcome Rename(RoomId room, string name)
            => Edits.ApplyAsync(new LevelEdit("Tidy up", [new ChangeRoom(room) { Name = name }])).Result;

        public void Apply(LevelChange change)
            => Assert.AreEqual(OutcomeKind.Done, Edits.ApplyAsync(new LevelEdit("Tidy up", [change])).Result.Kind);

        public LevelEditOutcome UndoOwn()
            => Edits.UndoOwnAsync().Result;

        public UndoStep[] ReadSteps()
            => [.. Edits.ReadUndoStepsAsync().Result];

        public void RenameByHand(string name)
            => rig.Workspace.Get<RoomNames>().Rename(rig.Hall, name);

        private void Give(Action? work)
        {
            TaskCompletionSource<Action?> next = _next;

            _next = new();
            next.SetResult(work);
        }
    }
}
