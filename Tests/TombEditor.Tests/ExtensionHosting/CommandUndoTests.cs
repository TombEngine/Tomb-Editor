using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Tests.Surfaces;
using TombEditor.Undo;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The undo steps while a command of an extension runs: the user works and undoes as without it, and the edits of one run are one step as long as nothing comes between them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CommandUndoTests
{
    [TestMethod]
    public void TheWorkOfTheUser_IsUndoneAtOnce_AndACommandThatChangesNothingLeavesNoStep()
        => Run(static work =>
        {
            work.RenameByHand("Hand 1");
            work.RenameByHand("Hand 2");
            work.Undo.Undo();
            Assert.AreEqual("Hand 1", work.Room.Name);

            work.EndCommand();
            work.Undo.Undo();
            Assert.AreEqual(work.NameBefore, work.Room.Name);
            Assert.IsFalse(work.Undo.UndoPossible);
        });

    [TestMethod]
    public void TheEditsOfOneRun_AreOneStepWithTheTitleOfTheCommand()
        => Run(static work =>
        {
            work.Edit("One");
            Assert.AreEqual("Tidy the rooms", work.Undo.Bridge.NextUndoDescription);
            work.Edit("Two");
            work.EndCommand();
            work.Edit("Three", isInCommand: false);

            CollectionAssert.AreEqual(new[] { "Tidy the rooms", "Rename" }, work.LoggedSteps());
            work.Undo.Undo();
            Assert.AreEqual("Two", work.Room.Name);
            work.Undo.Undo();
            Assert.AreEqual(work.NameBefore, work.Room.Name);
            Assert.IsFalse(work.Undo.UndoPossible);

            work.Undo.Redo();
            Assert.AreEqual("Two", work.Room.Name);
        });

    [TestMethod]
    public void AfterWorkByHand_TheNextEditStartsAnotherStepWithTheSameTitle()
        => Run(static work =>
        {
            work.Edit("One");
            work.RenameByHand("Hand");
            work.Edit("Two");
            work.Edit("Three");

            work.Undo.Undo();
            Assert.AreEqual("Hand", work.Room.Name);
            work.Undo.Undo();
            Assert.AreEqual("One", work.Room.Name);
            Assert.AreEqual("Tidy the rooms", work.Undo.Bridge.NextUndoDescription);
            work.Undo.Undo();
            Assert.AreEqual(work.NameBefore, work.Room.Name);
        });

    [TestMethod]
    public void AfterAnUndoAndARedo_TheNextEditStartsAnotherStep()
        => Run(static work =>
        {
            work.Edit("One");
            work.Undo.Undo();
            work.Undo.Redo();
            work.Edit("Two");

            work.Undo.Undo();
            Assert.AreEqual("One", work.Room.Name);
        });

    [TestMethod]
    public void AfterASave_TheNextEditStartsAnotherStep()
        => Run(static work =>
        {
            work.Edit("One");
            work.Rig.Workspace.Get<LevelHistoryLog>().Add(LevelHistoryKind.Saved, "Level.prj2");
            work.Edit("Two");

            CollectionAssert.AreEqual(new[] { "Tidy the rooms", "Level.prj2", "Tidy the rooms" }, work.LoggedSteps());
            work.Undo.Undo();
            Assert.AreEqual("One", work.Room.Name);
        });

    [TestMethod]
    public void AnotherLevel_GetsOnlyTheStepsThatAreMadeInIt()
        => Run(static work =>
        {
            work.Edit("One");
            work.Rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
            Assert.IsFalse(work.Undo.UndoPossible);

            work.Edit("Two");
            work.EndCommand();
            work.Undo.Undo();
            Assert.IsFalse(work.Undo.UndoPossible);
        });

    // An extension that hears of the change answers with an edit of its own, while the command goes on.
    [TestMethod]
    public void AnEditInANotice_IsNoPartOfTheRun()
        => Run(static work =>
        {
            var notices = work.Rig.Provider.GetRequiredService<ExtensionNotices>();

            work.Do(() =>
            {
                work.Edit("One", isInCommand: false);
                notices.Raise<Action>(() => work.Edit("Answer", isInCommand: false), static handler => handler());
            });

            Assert.AreEqual("Rename", work.Undo.Bridge.NextUndoDescription);
            work.Undo.Undo();
            Assert.AreEqual("One", work.Room.Name);
        });

    private static void Run(Action<Work> body)
        => StaUiThread.Run(() =>
        {
            var command = new LongCommand("Tidy the rooms...", SurfaceRig.Pump);
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), AppContext.BaseDirectory, [command.Command], []);

            using SurfaceRig rig = SurfaceRig.Create(configure: services => services.AddSingleton(new ExtensionCommands([extension])));

            var work = new Work(rig, command);

            body(work);
            work.EndCommand();
        });

    private sealed class Work
    {
        private readonly LongCommand _command;
        private readonly Task<CommandRunResult> _run;

        public Work(SurfaceRig rig, LongCommand command)
        {
            Rig = rig;
            NameBefore = Room.Name;
            _command = command;
            _run = rig.Host.RunAsync(new CommandRunRequest("extension.Test.A.Long"));
        }

        public SurfaceRig Rig { get; }

        public string NameBefore { get; }

        public Room Room => Rig.Workspace.Level.Rooms[0];

        public EditorUndoManager Undo => Rig.Workspace.Undo;

        public void Do(Action work)
            => _command.Do(work);

        public void RenameByHand(string name)
            => Rig.Workspace.Get<RoomNames>().Rename(Room, name);

        public void Edit(string name, bool isInCommand = true)
        {
            LevelEditOutcome? outcome = null;

            if (isInCommand)
                Do(Apply);
            else
                Apply();

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome?.Kind, outcome?.Reason);

            void Apply()
                => outcome = Rig.Provider.GetRequiredService<ILevelEdits>().ApplyAsync(new("Rename", [new ChangeRoom(Rig.Provider.GetRequiredService<LevelIds>().GetId(Room)) { Name = name }])).Result;
        }

        public string[] LoggedSteps()
            => [.. Rig.Workspace.Get<LevelHistoryLog>().GetEntries().Select(static entry => entry.Title)];

        public void EndCommand()
        {
            if (_run.IsCompleted)
                return;

            _command.End(_run);
            Assert.AreEqual(CommandRunOutcome.Completed, _run.Result.Outcome, _run.Result.Exception?.ToString());
        }
    }
}
