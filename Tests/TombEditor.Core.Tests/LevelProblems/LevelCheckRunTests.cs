using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Immutable;
using TestSupport;
using TombEditor.Documents;
using TombEditor.LevelProblems;
using TombEditor.Selection;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Tests.LevelProblems;

/// <summary>
/// A run of the level checks while the user goes on: it tells how far it is, a change of the level, the user, the caller and the end of the level stop it, and only a run that came to its end over an unchanged level
/// changes the list. The test thread is the UI thread here, and the checks end when the test says so.
/// </summary>
[TestClass]
public sealed class LevelCheckRunTests
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void ARunTellsWhichCheckGoesOn_HowFarItIs_AndForHowLong()
    {
        using var rig = new RunRig();
        Assert.IsNull(rig.Problems.Running);
        Assert.IsNull(rig.Problems.LastEnd);

        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();

        Assert.AreEqual(1, rig.Announced.Count);
        Assert.AreEqual(new LevelCheckState(rig.Checks.Checks[0], 1, 3, null, TimeSpan.Zero), rig.Problems.Running);

        rig.Checks.Last.Progress.Report("half of it");
        rig.Clock.Now = TimeSpan.FromSeconds(42);
        Assert.AreEqual(new LevelCheckState(rig.Checks.Checks[0], 1, 3, "half of it", TimeSpan.FromSeconds(42)), rig.Problems.Running);

        HeldChecks.Call first = rig.Checks.Last;
        first.Find("a");
        rig.WaitForCall(2);
        first.Progress.Report("too late");
        Assert.AreEqual(new LevelCheckState(rig.Checks.Checks[1], 2, 3, null, TimeSpan.FromSeconds(42)), rig.Problems.Running);

        rig.Checks.Last.Find("b");
        rig.WaitForCall(3);
        Assert.IsNull(rig.Problems.Findings, "What the first checks found is not shown before the last one has ended.");
        Assert.AreEqual(1, rig.Announced.Count);

        rig.Checks.Last.Find("c");
        Assert.AreEqual(LevelCheckEnd.Done, rig.WaitFor(run));

        Assert.IsNull(rig.Problems.Running);
        Assert.AreEqual(LevelCheckEnd.Done, rig.Problems.LastEnd);
        Assert.AreEqual("a b c", rig.Found);
        Assert.AreEqual(2, rig.Announced.Count);
    }

    [TestMethod]
    public void AChangeOfTheLevelStopsTheRunAtOnce_AndTheOldFindingsStayAsOldOnes()
    {
        using var rig = new RunRig();
        rig.CheckAll("old");
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
        rig.Announced.Clear();

        rig.Document.Announce(new RoomGeometryChangedMessage(rig.Room));

        // Nobody waits for the check, which goes on in this test.
        Assert.IsTrue(rig.Checks.Last.Token.IsCancellationRequested);
        Assert.IsNull(rig.Problems.Running);
        Assert.AreEqual(LevelCheckEnd.Changed, rig.Problems.LastEnd);
        Assert.AreEqual("old old old", rig.Found);
        Assert.IsTrue(rig.Problems.IsOutdated);
        Assert.AreEqual(1, rig.Announced.Count);
        Assert.AreEqual(LevelCheckEnd.Changed, rig.WaitFor(run));

        rig.Checks.Last.Find("half of a run");
        rig.Pump();
        Assert.AreEqual("old old old", rig.Found);
        Assert.AreEqual(1, rig.Announced.Count);
    }

    // The check reads a level that is half changed, and its end comes to the UI thread before or after the edit there.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatACheckFindsOrThrowsWhileTheLevelIsChanged_IsNeverTold(bool throws)
    {
        using var rig = new RunRig();
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();

        // The check has ended, and the UI thread is still busy with the edit, which sends its message at its end.
        if (throws)
            rig.Checks.Last.Throw(new InvalidOperationException("Collection was modified."));
        else
            rig.Checks.Last.Find("nonsense");

        rig.Document.MarkChanged();

        Assert.AreEqual(LevelCheckEnd.Changed, rig.WaitFor(run));
        Assert.IsNull(rig.Problems.Findings);
        Assert.AreEqual(1, rig.Checks.Calls.Count, "No other check is started.");
    }

    [TestMethod]
    public void ACheckThatThrowsOverAnUnchangedLevelIsAWarning_AndTheOthersGoOn()
    {
        using var rig = new RunRig();
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();

        rig.Checks.Last.Throw(new InvalidOperationException("Broken."));
        rig.WaitForCall(2);
        rig.Checks.Last.Throw(new OperationCanceledException("Nobody stopped it."));
        rig.WaitForCall(3);
        rig.Checks.Last.Find("c");

        Assert.AreEqual(LevelCheckEnd.Done, rig.WaitFor(run));
        CollectionAssert.AreEqual(new[] { "CheckFailed.first", "CheckFailed.second", null }, rig.Problems.Findings!.Select(static finding => finding.Id).ToArray());
        StringAssert.Contains(rig.Problems.Findings![0].Message.ToString(), "Broken.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheUserAndTheCallerStopARun_AndTheListStaysAsUpToDateAsItWas(bool byCaller)
    {
        using var rig = new RunRig();
        rig.CheckAll("old");
        rig.Announced.Clear();
        using var caller = new CancellationTokenSource();
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync(caller.Token);

        if (byCaller)
            caller.Cancel();
        else
            rig.Problems.Stop();

        Assert.AreEqual(LevelCheckEnd.Stopped, rig.WaitFor(run));
        Assert.AreEqual(LevelCheckEnd.Stopped, rig.Problems.LastEnd);
        Assert.IsTrue(rig.Checks.Last.Token.IsCancellationRequested);
        Assert.IsNull(rig.Problems.Running);
        Assert.AreEqual("old old old", rig.Found);
        Assert.IsFalse(rig.Problems.IsOutdated);
        Assert.AreEqual(2, rig.Announced.Count);

        rig.Problems.Stop();
        Assert.AreEqual(2, rig.Announced.Count, "Nothing runs any more.");
        Assert.AreEqual(LevelCheckEnd.Stopped, rig.WaitFor(rig.Problems.CheckAsync(new CancellationToken(canceled: true))));
    }

    [TestMethod]
    public void ASecondStartIsBusy_AndARunAfterAStopDoesNotWaitForTheOldChecks()
    {
        using var rig = new RunRig();
        Task<LevelCheckEnd> stopped = rig.Problems.CheckAsync();
        Assert.AreEqual(LevelCheckEnd.Busy, rig.WaitFor(rig.Problems.CheckAsync()));
        Assert.AreEqual(1, rig.Checks.Calls.Count);
        Assert.IsNotNull(rig.Problems.Running, "The first run goes on.");

        rig.Problems.Stop();
        rig.WaitFor(stopped);
        HeldChecks.Call old = rig.Checks.Last;

        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
        Assert.IsNull(rig.Problems.LastEnd, "The note of the last run goes.");
        old.Progress.Report("old");
        old.Find("old");
        rig.Pump();
        Assert.AreEqual((1, (string?)null), (rig.Problems.Running!.Number, rig.Problems.Running.Progress));

        rig.EndAll(run, "new", callsBefore: 1);
        Assert.AreEqual("new new new", rig.Found);
    }

    [TestMethod]
    public void AnotherLevelEndsTheRunOfTheClosedOne_WhichSaysNothingMore()
    {
        using var rig = new RunRig();
        ILevelProblemList closed = rig.Problems;
        Task<LevelCheckEnd> run = closed.CheckAsync();
        rig.Announced.Clear();

        rig.Open(Level.CreateSimpleLevel());

        Assert.IsTrue(rig.Checks.Last.Token.IsCancellationRequested);
        Assert.AreEqual(LevelCheckEnd.NothingOpen, rig.WaitFor(run));
        Assert.IsNull(closed.Findings);
        Assert.AreEqual(0, rig.Announced.Count);
        Assert.IsNull(rig.Problems.Running);

        rig.EndAll(rig.Problems.CheckAsync(), "new", callsBefore: 1);
        Assert.AreEqual("new new new", rig.Found);
    }

    [TestMethod]
    public void WhatIsNoChangeOfTheLevelDoesNotStopTheRun()
    {
        using var rig = new RunRig();
        rig.Document.MarkChanged();
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();

        rig.Selection.SelectRooms([rig.Other]);
        rig.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 2) });
        rig.Messenger.Send(new CameraResetMessage(false, rig.Room));
        rig.Document.MarkSaved();
        rig.Document.MarkSaved();
        rig.Pump();

        Assert.IsNotNull(rig.Problems.Running);
        rig.EndAll(run, "found", callsBefore: 0);
        Assert.IsFalse(rig.Problems.IsOutdated);
    }

    [TestMethod]
    public void AMessageThatIsIgnoredDuringTheRunDoesNotStopIt_AndStaysIgnoredInWhatItFinds()
    {
        using var rig = new RunRig();
        var format = new FindingFormat("Test.Message", "Something is wrong.");
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None.Add(format.Key, "on purpose"), new Dictionary<Room, ImmutableSortedDictionary<string, string>>()));

        Assert.IsTrue(rig.Document.HasUnsavedChanges);
        rig.EndAll(run, "found", callsBefore: 0);
        Assert.IsFalse(rig.Problems.IsOutdated);

        LevelFinding found = rig.Problems.Findings![0] with { Message = format };
        Assert.AreEqual(new IgnoredFinding(InRoom: false, "on purpose"), rig.Problems.FindIgnored(found));
    }

    [TestMethod]
    public void AListWithoutChecksEndsAtOnce()
    {
        using var rig = new RunRig([]);

        Assert.AreEqual(LevelCheckEnd.Done, rig.WaitFor(rig.Problems.CheckAsync()));
        Assert.AreEqual(0, rig.Problems.Findings!.Count);
    }

    [TestMethod]
    public void TheChecksOfSeveralSourcesRunOneAfterTheOther()
    {
        var more = new HeldChecks("fourth");
        using var rig = new RunRig(["first"], services => services.AddSingleton<ILevelCheckSource>(more));
        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
        Assert.AreEqual((1, 2), (rig.Problems.Running!.Number, rig.Problems.Running.Count));
        Assert.AreEqual(0, more.Calls.Count);

        rig.Checks.Last.Find("a");
        rig.PumpUntil(() => more.Calls.Count == 1);
        more.Last.Find("d");
        rig.WaitFor(run);

        Assert.AreEqual("a d", rig.Found);
    }

    // The services of the editor with the held checks in place of those of the program, and with what comes back to the UI thread run when the test waits for it.
    private sealed class RunRig : IDisposable
    {
        private readonly QueuedSynchronizationContext _context = new();
        private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
        private readonly LevelProblemsRig _rig;

        public RunRig(string[]? checks = null, Action<IServiceCollection>? configure = null)
        {
            Checks = new HeldChecks(checks ?? ["first", "second", "third"]);
            SynchronizationContext.SetSynchronizationContext(_context);

            _rig = new LevelProblemsRig(services =>
            {
                services.RemoveAll<ILevelCheckSource>();
                services.AddSingleton<ILevelCheckSource>(Checks).AddSingleton<TimeProvider>(Clock).AddSingleton<IUiDispatcher>(new SynchronizationContextDispatcher());
                configure?.Invoke(services);
            });
        }

        public HeldChecks Checks { get; }

        public HeldClock Clock { get; } = new();

        public ILevelProblemList Problems => _rig.Problems;

        public ILevelDocument Document => _rig.Document;

        public ISelectionService Selection => _rig.Selection;

        public IMessenger Messenger => _rig.Messenger;

        public Room Room => _rig.Room;

        public Room Other => _rig.Other;

        public List<LevelProblemsChangedMessage> Announced => _rig.Announced;

        public string Found => string.Join(' ', Problems.Findings!.Select(static finding => finding.Message.ToString()));

        public void Open(Level level)
            => _rig.Open(level);

        public void Pump()
            => _ = _context.RunPending(TimeSpan.Zero);

        public void PumpUntil(Func<bool> isReached)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();

            while (!isReached())
            {
                Assert.IsTrue(watch.Elapsed < s_patience, "It never comes.");
                _ = _context.RunPending(TimeSpan.FromMilliseconds(10));
            }
        }

        public T WaitFor<T>(Task<T> task)
        {
            PumpUntil(() => task.IsCompleted);

            return task.Result;
        }

        public void WaitForCall(int number)
            => PumpUntil(() => Checks.Calls.Count == number);

        // Ends each check of a run with the same text; so many checks were started before the run.
        public void EndAll(Task<LevelCheckEnd> run, string text, int callsBefore)
        {
            for (int i = 1; i <= Checks.Checks.Count; i++)
            {
                WaitForCall(callsBefore + i);
                Checks.Last.Find(text);
            }

            Assert.AreEqual(LevelCheckEnd.Done, WaitFor(run));
        }

        public void CheckAll(string text)
        {
            int before = Checks.Calls.Count;
            EndAll(Problems.CheckAsync(), text, before);
        }

        public void Dispose()
        {
            _rig.Dispose();
            SynchronizationContext.SetSynchronizationContext(_previousContext);
        }
    }
}
