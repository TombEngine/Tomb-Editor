using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Features.LevelProblems;
using TombEditor.LevelProblems;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using AddedFinding = TombEditor.Extensions.LevelFinding;

namespace TombEditor.Tests.LevelProblems;

/// <summary>"Check level" in the main window, over a check that goes on until the test ends it: how an extension hears of the end, and what the user can do meanwhile.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelCheckCommandTests
{
    [TestMethod]
    public void AnExtensionWaitsForTheEnd_AndHearsWhetherAllChecksRan()
        => Run(static (rig, checks) =>
        {
            Task<CommandOutcome> done = Start(rig, checks, 1);
            Assert.IsFalse(done.IsCompleted, "The checks go on.");

            Task<CommandOutcome> second = Commands(rig).RunAsync("CheckLevel");
            CommandOutcome busy = LevelCheckRuns.Await(second);
            Assert.AreEqual(CommandOutcomeKind.Unavailable, busy.Kind);
            Assert.AreEqual("The level is being checked already.", busy.Reason);

            checks.Last.Find("Found.");
            Assert.AreEqual(CommandOutcomeKind.Done, LevelCheckRuns.Await(done).Kind);
            Assert.AreEqual(1, rig.Workspace.Get<ILevelProblemList>().Findings!.Count, "The findings are there when the extension goes on.");

            Task<CommandOutcome> stopped = Start(rig, checks, 2);
            Panel(rig).StopCheckCommand.Execute(null);
            Assert.AreEqual(CommandOutcomeKind.Cancelled, LevelCheckRuns.Await(stopped).Kind);

            Task<CommandOutcome> changed = Start(rig, checks, 3);
            Rename(rig, "Hall 2");
            CommandOutcome outcome = LevelCheckRuns.Await(changed);
            Assert.AreEqual(CommandOutcomeKind.Unavailable, outcome.Kind);
            StringAssert.Contains(outcome.Reason, "the level changed");

            Task<CommandOutcome> closed = Start(rig, checks, 4);
            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));
            Assert.AreEqual("The level was closed.", LevelCheckRuns.Await(closed).Reason);
        });

    [TestMethod]
    public void ACheckOfAnExtensionRunsWithTheCommand_AndItsProblemIsInThePanel()
        => StaUiThread.Run(() =>
        {
            using SurfaceRig rig = SurfaceRig.Create();
            using var shown = new ShownContent(rig.Window, 1600, 1000);
            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();

            var level = rig.Provider.GetForExtension<IOpenLevel>("Rules");
            var checks = rig.Provider.GetForExtension<ILevelChecks>("Rules");
            var heard = new List<LevelCheckNotice>();

            checks.Checked += notice =>
            {
                heard.Add(notice);

                return Task.CompletedTask;
            };

            checks.Add(new LevelCheck("room-names", "Names of rooms", async run =>
            {
                LevelContent content = (await level.ReadAsync(run.CancellationToken))!;

                return [.. content.Rooms.Take(1).Select(static room => new AddedFinding("bad-name", MessageKind.Warning, $"The room \"{room.Name}\" has a bad name.") { Place = new FindingPlace(room.Id) })];
            }));

            LevelCheckOutcome outcome = LevelCheckRuns.Await(checks.RunAsync());
            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
            Assert.AreEqual("test.rules", outcome.Result!.Items.Single(static problem => problem.Finding.Code == "bad-name").Extension);
            UiPump.WaitUntil(() => heard.Count == 1, "the notice");
            SurfaceRig.Pump();

            LevelProblemsViewModel panel = Panel(rig);
            LevelProblemRow row = panel.Rows.Single(static row => row.CheckName == "Rules: Names of rooms");
            Assert.AreEqual(rig.Workspace.Level.ExistingRooms.First().ToString(), row.Room);
            StringAssert.StartsWith(panel.Checks.Single(static check => check.Id == "test.rules/room-names").Label, "Rules: Names of rooms (1)");

            Rename(rig, "Hall 2");
            Assert.IsTrue(LevelCheckRuns.Await(checks.ReadResultAsync())!.IsOutdated);
            Assert.AreEqual(1, heard.Count);
        });

    [TestMethod]
    public void AnUndoAndARedoStopTheCheck_LikeEveryEdit()
        => Run(static (rig, checks) =>
        {
            LevelProblemsViewModel panel = Panel(rig);

            Rename(rig, "Hall 2");
            AssertStops(rig.Workspace.Undo.Undo);
            AssertStops(rig.Workspace.Undo.Redo);

            void AssertStops(Action edit)
            {
                Task<CommandOutcome> run = Start(rig, checks, checks.Calls.Count + 1);
                Assert.IsTrue(panel.IsChecking);

                edit();
                Assert.IsTrue(checks.Last.Token.IsCancellationRequested);
                _ = LevelCheckRuns.Await(run);
                SurfaceRig.Pump();

                Assert.IsFalse(panel.IsChecking);
                StringAssert.StartsWith(panel.AgeNote, "The check was stopped because the level changed.");
            }
        });

    [TestMethod]
    public void AClosedPanelLetsTheCheckGoOn_AndShowsItAgainWhenItIsOpened()
        => Run(static (rig, checks) =>
        {
            LayoutAnchorable tab = rig.Window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static panel => panel.ContentId == "levelProblems");
            Task<CommandOutcome> run = Start(rig, checks, 1);

            tab.Hide();
            SurfaceRig.Pump();
            Assert.IsFalse(checks.Last.Token.IsCancellationRequested);
            Assert.IsNotNull(rig.Workspace.Get<ILevelProblemList>().Running);

            // Choosing the command again brings the panel back and leaves the run alone.
            CommandHandler.GetCommand("CheckLevel").Execute(new CommandArgs(null, rig.Workspace.Get<LevelSession>()));
            SurfaceRig.Pump();
            Assert.IsTrue(tab.IsVisible && Panel(rig).IsChecking);
            Assert.AreEqual(1, checks.Calls.Count);

            tab.Hide();
            checks.Last.Find("Found.");
            Assert.AreEqual(CommandOutcomeKind.Done, LevelCheckRuns.Await(run).Kind);
            SurfaceRig.Pump();
            Assert.AreEqual(1, Panel(rig).Rows.Count);
        });

    // The end of the program, which nothing may hold up.
    [TestMethod]
    public void TheProgramEndsWhileACheckRuns()
    {
        var checks = new HeldChecks("one");

        StaUiThread.Run(() =>
        {
            Task<LevelCheckEnd> run;
            LevelProblemsViewModel panel;

            using (SurfaceRig rig = Create(checks))
            {
                run = rig.Workspace.Get<ILevelProblemList>().CheckAsync();
                panel = Panel(rig);
                UiPump.WaitUntil(() => checks.Calls.Count == 1, "the check");
                SurfaceRig.Pump();
                Assert.IsTrue(panel.IsChecking);
            }

            Assert.IsTrue(checks.Last.Token.IsCancellationRequested);
            Assert.AreEqual(LevelCheckEnd.NothingOpen, LevelCheckRuns.Await(run));

            // Nothing tells the panel, which asks by itself.
            UiPump.WaitUntil(() => !panel.IsChecking, "the end of the line");
        });
    }

    private static Task<CommandOutcome> Start(SurfaceRig rig, HeldChecks checks, int calls)
    {
        Task<CommandOutcome> run = Commands(rig).RunAsync("CheckLevel");

        UiPump.WaitUntil(() => checks.Calls.Count == calls, "the check");
        SurfaceRig.Pump();

        return run;
    }

    private static void Rename(SurfaceRig rig, string name)
        => rig.Workspace.Get<RoomNames>().Rename(rig.Workspace.Room, name);

    private static LevelProblemsViewModel Panel(SurfaceRig rig)
        => (LevelProblemsViewModel)rig.Window.levelProblemsView.DataContext;

    private static IProgramCommands Commands(SurfaceRig rig)
        => rig.Provider.GetRequiredService<IProgramCommands>();

    private static SurfaceRig Create(HeldChecks checks)
        => SurfaceRig.Create(configure: services =>
        {
            services.RemoveAll<ILevelCheckSource>();
            services.AddSingleton<ILevelCheckSource>(checks);
        });

    private static void Run(Action<SurfaceRig, HeldChecks> body)
        => StaUiThread.Run(() =>
        {
            var checks = new HeldChecks("one");

            using SurfaceRig rig = Create(checks);
            using var shown = new ShownContent(rig.Window, 1600, 1000);

            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            body(rig, checks);
        });
}
