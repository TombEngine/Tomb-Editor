using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.Memo;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Undo;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.ColorPicker;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The undo steps while a command of an extension runs: the user works and undoes as without it, and the edits of one run are one step as long as nothing comes between them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CommandUndoTests
{
    private const string Other = "extension.test.b.name";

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

    // Each step has the title of the command that made it. An object that another extension shares works in the run of its caller.
    [TestMethod]
    public void ACommandThatRunsOneOfAnotherExtension_LeavesAStepOfEachInTheirOrder()
        => Run(static work =>
        {
            work.Edit("One");
            work.Do(() =>
            {
                Assert.AreEqual(OutcomeKind.Done, new SharedNames(work).NameAsync("Shared").Result.Kind);

                Task<CommandOutcome> other = work.Rig.Provider.GetRequiredService<IProgramCommands>().RunAsync(Other);

                Assert.IsTrue(other.IsCompletedSuccessfully);
                Assert.AreEqual("Done: ", other.Result.Answer);
            });
            work.Edit("Two");

            CollectionAssert.AreEqual(new[] { "Tidy the rooms", "Name the room", "Tidy the rooms" }, work.LoggedSteps());
            work.Undo.Undo();
            Assert.AreEqual("Of the other", work.Room.Name);
            work.Undo.Undo();
            Assert.AreEqual("Shared", work.Room.Name);
            work.Undo.Undo();
            Assert.AreEqual(work.NameBefore, work.Room.Name);
        });

    [TestMethod]
    public void TwoExtensionsThatChangeOneSector_LeaveAStepEach()
        => Run(static work =>
        {
            RoomId room = work.Rig.Provider.GetRequiredService<LevelIds>().GetId(work.Room);
            work.CreateChange = name => new ChangeSector(room, 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(name.Length) } };

            work.Edit("One");
            work.Edit("Three");
            work.EndCommand();

            Task<CommandRunResult> other = work.Rig.Host.RunAsync(new CommandRunRequest(Other));
            Assert.AreEqual((true, CommandRunOutcome.Completed), (other.IsCompleted, other.Result.Outcome));

            CollectionAssert.AreEqual(new[] { "Tidy the rooms", "Name the room" }, work.LoggedSteps());
            Assert.AreEqual("Of the other".Length, work.Room.Sectors[3, 3].Floor.Max);
            work.Undo.Undo();
            Assert.AreEqual("Three".Length, work.Room.Sectors[3, 3].Floor.Max);
            work.Undo.Undo();
            Assert.AreEqual(0, work.Room.Sectors[3, 3].Floor.Max);
            Assert.IsFalse(work.Undo.UndoPossible);
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheWorkBeforeABuild_CannotChangeTheLevelThroughAnotherExtension()
        => Run(static work =>
        {
            var commands = work.Rig.Provider.GetRequiredService<IProgramCommands>();
            var builds = work.Rig.Provider.GetRequiredService<LevelBuilds>();
            var answers = new List<string?>();

            builds.For("A").AddStep(async _ =>
            {
                LevelEditOutcome shared = await new SharedNames(work).NameAsync("Shared");

                answers.Add($"{shared.Kind}: {shared.Reason}");
                answers.Add((await commands.RunAsync(Other)).Answer);
                answers.Add((await commands.RunAsync("AddNewRoom")).Kind.ToString());
            });

            Task build = Task.Run(() => builds.RunSteps("Level.ten", isPreview: false, new Mock<IProgressReporter>().Object, CancellationToken.None));

            while (!build.IsCompleted)
                SurfaceRig.Pump();

            build.GetAwaiter().GetResult();

            const string Refusal = "Refused: The level cannot be changed by the work before a build.";
            CollectionAssert.AreEqual(new[] { Refusal, Refusal, "Unavailable" }, answers);
            Assert.AreEqual(work.NameBefore, work.Room.Name);

            work.Edit("One");
            Assert.AreEqual("One", work.Room.Name);
        });

    // The compiler works on the level while the window of the build is open, and what comes in then would be in the undo step of the build.
    [TestMethod]
    [Timeout(60000)]
    public void WhileACommandOfTheEditorGoesOn_NoOtherOneRunsForAnExtension()
        => Run(static work =>
        {
            Level level = work.Rig.Workspace.Level;
            int rooms = level.ExistingRooms.Count;

            using (work.Undo.Bridge.BeginRun("Build level"))
                Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Another command is still running: Build level" }, RunCommand());

            Assert.AreEqual(rooms, level.ExistingRooms.Count);
            Assert.IsFalse(work.Undo.Bridge.CanUndo);

            Assert.AreEqual(CommandOutcomeKind.Done, RunCommand().Kind);
            Assert.AreEqual(rooms + 1, level.ExistingRooms.Count);

            CommandOutcome RunCommand()
                => work.RunForAnExtension("AddNewRoom");
        });

    // A double click opens the window of an object without a command. An undo of the extension could take the object out of the level under it.
    [TestMethod]
    [Timeout(60000)]
    public void WhileTheWindowOfAnObjectIsOpen_NoCommandOfTheEditorRunsForAnExtension()
        => Run(static work =>
        {
            work.RenameByHand("Hand");
            var memo = new MemoInstance();
            work.Room.AddObject(work.Rig.Workspace.Level, memo);

            AssertUndoWaitsForTheWindow<MemoWindow>(work, () => work.Rig.Workspace.Get<ObjectWindowEditing>().Edit<MemoWindowViewModel>(memo, null));
            Assert.AreEqual(work.NameBefore, work.Room.Name);
        });

    // The color picker belongs to no level. A color for a light that is gone would throw.
    [TestMethod]
    [Timeout(60000)]
    [DataRow(true)]
    [DataRow(false)]
    public void WhileTheColorPickerOfAnObjectIsOpen_NoCommandOfTheEditorRunsForAnExtension(bool isLight)
        => Run(work =>
        {
            PositionBasedObjectInstance colored = isLight ? new LightInstance(LightType.Point) : new StaticInstance { WadObjectId = new WadStaticId(0) };
            work.Room.AddObject(work.Rig.Workspace.Level, colored);
            work.Rig.Workspace.Undo.PushObjectCreated(colored);
            work.Rig.Workspace.Get<ISelectionService>().SelectObject(colored);

            AssertUndoWaitsForTheWindow<ColorPickerWindow>(work, () => work.Rig.Workspace.Get<ObjectWindows>().Edit(colored, null));
            Assert.IsNull(colored.Room);
        });

    // Undoes for an extension while the window is open, which changes nothing, and after it.
    private static void AssertUndoWaitsForTheWindow<TView>(Work work, Action open)
        where TView : DependencyObject
    {
        using var scope = new DialogServiceScope();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(work.Rig.Provider.GetRequiredService<DialogHost>())
            .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
            .AddSingleton(scope.Messages)
            .BuildServiceProvider();

        ServiceLocator.Configure(provider);

        CommandOutcome? outcome = null;

        // The window blocks the code that opens it.
        _ = Dispatcher.CurrentDispatcher.BeginInvoke(() =>
        {
            try
            {
                outcome = work.RunForAnExtension("Undo");
            }
            finally
            {
                Application.Current.Windows.OfType<Window>().Single(static window => ShownView.Find<TView>(window).Any()).Close();
            }
        }, DispatcherPriority.ApplicationIdle);
        open();

        Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Close the window that is open over the main window first." }, outcome);
        Assert.AreEqual(CommandOutcomeKind.Done, work.RunForAnExtension("Undo").Kind);
    }

    // An extension that hears of the change answers with an edit of its own, while the command goes on.
    [TestMethod]
    public void AnEditInANotice_IsNoPartOfTheRun()
        => Run(static work =>
        {
            var notices = work.Rig.Provider.GetRequiredService<ExtensionNotices>();

            work.Do(() =>
            {
                work.Edit("One", isInCommand: false);
                notices.Raise(AnswerAsync, true);
            });

            Assert.AreEqual("Rename", work.Undo.Bridge.NextUndoDescription);
            work.Undo.Undo();
            Assert.AreEqual("One", work.Room.Name);

            Task AnswerAsync(bool notice)
            {
                work.Edit("Answer", isInCommand: false);

                return Task.CompletedTask;
            }
        });

    [TestMethod]
    public void ACommandOfTheEditorThatAnExtensionRuns_IsAStepOfTheExtension()
        => Run(static work =>
        {
            work.EndCommand();
            work.RunAsExtension("AddNewRoom");
            Assert.AreEqual(new UndoStep("Add new room", true), work.ReadSteps().Single());

            int rooms = work.Rig.Workspace.Level.ExistingRooms.Count;

            Assert.AreEqual(OutcomeKind.Done, work.Edits.UndoOwnAsync().Result.Kind);
            Assert.AreEqual(rooms - 1, work.Rig.Workspace.Level.ExistingRooms.Count);

            // The same command by the hand of the user is not.
            Assert.AreEqual(CommandOutcomeKind.Done, work.RunForAnExtension("AddNewRoom").Kind);
            Assert.AreEqual(new UndoStep("Add new room", false), work.ReadSteps().Single());
        });

    [TestMethod]
    public void AGroup_TakesTheCommandsOfTheEditorIntoItsStep()
        => Run(static work =>
        {
            work.EndCommand();

            int rooms = work.Rig.Workspace.Level.ExistingRooms.Count;

            RunGroup("Build a hall", () =>
            {
                work.RunAsExtension("AddNewRoom");
                work.Edit("One", isInCommand: false);
                work.RunAsExtension("AddNewRoom");
            });

            Assert.AreEqual(new UndoStep("Build a hall", true), work.ReadSteps().Single());

            LevelHistoryEntry entry = work.ReadHistory().Single();

            Assert.AreEqual(("Build a hall", 3), (entry.Title, entry.Rooms.Count), "The entry names the rooms of all its parts.");
            CollectionAssert.Contains(entry.Rooms.Select(static room => room.Name).ToArray(), "One");

            work.Undo.Undo();
            Assert.AreEqual((rooms, work.NameBefore), (work.Rig.Workspace.Level.ExistingRooms.Count, work.Room.Name));
            Assert.IsFalse(work.Undo.UndoPossible);
            work.Undo.Redo();
            Assert.AreEqual((rooms + 2, "One"), (work.Rig.Workspace.Level.ExistingRooms.Count, work.Room.Name));

            // Work of the user between two parts keeps them apart.
            RunGroup("Build a yard", () =>
            {
                work.RunAsExtension("AddNewRoom");
                work.RenameByHand("Hand");
                work.RunAsExtension("AddNewRoom");
            });
            CollectionAssert.AreEqual(new[] { true, false, true, true }, work.ReadSteps().Select(static step => step.IsOwn).ToArray());

            void RunGroup(string title, Action body)
            {
                Task group = work.Edits.RunGroupAsync(title, () =>
                {
                    body();

                    return Task.CompletedTask;
                });

                while (!group.IsCompleted)
                    SurfaceRig.Pump();

                group.GetAwaiter().GetResult();
            }
        });

    [TestMethod]
    public void ACommandOfAnExtension_TakesTheCommandsOfTheEditorIntoItsStep()
        => Run(static work =>
        {
            int rooms = work.Rig.Workspace.Level.ExistingRooms.Count;

            work.Do(() =>
            {
                work.RunAsExtension("AddNewRoom");
                work.Edit("One", isInCommand: false);
            });
            work.EndCommand();

            CollectionAssert.AreEqual(new[] { "Tidy the rooms" }, work.LoggedSteps());
            work.Undo.Undo();
            Assert.AreEqual((rooms, work.NameBefore), (work.Rig.Workspace.Level.ExistingRooms.Count, work.Room.Name));
        });

    [TestMethod]
    public void TheHistoryNamesTheRoomsAsTheyWereAtTheTime()
        => Run(static work =>
        {
            work.RenameByHand("Hand 1");
            work.RenameByHand("Hand 2");
            work.Undo.Undo();

            RoomId id = work.Rig.Provider.GetRequiredService<LevelIds>().GetId(work.Room);

            CollectionAssert.AreEqual(
                new[] { (LevelHistoryKind.Changed, "Hand 1"), (LevelHistoryKind.Changed, "Hand 2"), (LevelHistoryKind.Undone, "Hand 1") },
                work.ReadHistory().Select(static entry => (entry.Kind, entry.Rooms.Single().Name)).ToArray());
            Assert.IsTrue(work.ReadHistory().All(entry => entry.Rooms.Single().Id == id));
        });

    /// <summary>An object that an extension shares, which changes the level when another extension calls it.</summary>
    private sealed class SharedNames(Work work)
    {
        public Task<LevelEditOutcome> NameAsync(string name)
            => work.ApplyAsync(name);
    }

    private static void Run(Action<Work> body)
        => StaUiThread.Run(() =>
        {
            var command = new LongCommand("Tidy the rooms...", SurfaceRig.Pump);
            Work? work = null;
            var name = new ExtensionCommand("Name", "Name the room...", async run =>
            {
                LevelEditOutcome outcome = await work!.ApplyAsync("Of the other");

                run.Answer = $"{outcome.Kind}: {outcome.Reason}";
            });
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), AppContext.BaseDirectory, [command.Command], []);
            var other = new RunningExtension(new("Test.B", "B", "1.0", "Someone", string.Empty, "B.dll"), AppContext.BaseDirectory, [name], []);

            using SurfaceRig rig = SurfaceRig.Create(configure: services => services.AddSingleton(new ExtensionCommands([extension, other])).AddSingleton<IColorPickerService>(new ColorPickerService()));

            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            work = new Work(rig, command);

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
            _run = rig.Host.RunAsync(new CommandRunRequest("extension.test.a.long"));
        }

        public SurfaceRig Rig { get; }

        public string NameBefore { get; }

        /// <summary>Makes the change of an edit from its name; a room gets it as its name when the test sets none.</summary>
        public Func<string, LevelChange>? CreateChange { get; set; }

        public Room Room => Rig.Workspace.Level.Rooms[0];

        public EditorUndoManager Undo => Rig.Workspace.Undo;

        public void Do(Action work)
            => _command.Do(work);

        /// <summary>Runs a command of the editor as an extension does, from another thread.</summary>
        public CommandOutcome RunForAnExtension(string id)
        {
            var commands = Rig.Provider.GetRequiredService<IProgramCommands>();
            Task<CommandOutcome> run = Task.Run(() => commands.RunAsync(id));

            while (!run.IsCompleted)
                SurfaceRig.Pump();

            return run.GetAwaiter().GetResult();
        }

        public ILevelEdits Edits => Rig.Provider.GetForExtension<ILevelEdits>();

        /// <summary>Runs a command of the editor as the extension that has <see cref="Edits"/> does.</summary>
        public void RunAsExtension(string id)
        {
            var runs = Rig.Provider.GetRequiredService<ExtensionRuns>();
            var commands = Rig.Provider.GetRequiredService<IProgramCommands>();
            Task<CommandOutcome> run = Task.Run(() => runs.RunProgramCommandAsync(ExtensionServiceAccess.Describe("Test").Id, () => commands.RunAsync(id)));

            while (!run.IsCompleted)
                SurfaceRig.Pump();

            CommandOutcome outcome = run.GetAwaiter().GetResult();

            Assert.AreEqual(CommandOutcomeKind.Done, outcome.Kind, outcome.Reason);
        }

        public UndoStep[] ReadSteps()
            => [.. Edits.ReadUndoStepsAsync().Result];

        public IReadOnlyList<LevelHistoryEntry> ReadHistory()
            => Rig.Provider.GetRequiredService<ILevelHistory>().Entries;

        public void RenameByHand(string name)
            => Rig.Workspace.Get<RoomNames>().Rename(Room, name);

        public void Edit(string name, bool isInCommand = true)
        {
            LevelEditOutcome? outcome = null;

            if (isInCommand)
                Do(Apply);
            else
                Apply();

            Assert.AreEqual(OutcomeKind.Done, outcome?.Kind, outcome?.Reason);

            void Apply()
                => outcome = ApplyAsync(name).Result;
        }

        public Task<LevelEditOutcome> ApplyAsync(string name)
            => Rig.Provider.GetForExtension<ILevelEdits>().ApplyAsync(new("Rename", [CreateChange?.Invoke(name) ?? new ChangeRoom(Rig.Provider.GetRequiredService<LevelIds>().GetId(Room)) { Name = name }]));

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
