using System.Collections.Immutable;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using AddedFinding = TombEditor.Extensions.LevelFinding;
using ProgramFinding = TombLib.LevelData.Analysis.Checks.LevelFinding;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The run of all checks that an extension starts, and what it hears and reads of the problems.
/// </summary>
[TestClass]
public sealed class LevelCheckAccessTests
{
    [TestMethod]
    public void AnExtensionRunsTheChecks_AndGetsWhatTheyFound()
    {
        using var rig = new LevelChecksRig();
        rig.First.Add(CreateCheck("a"));
        Assert.IsNull(rig.WaitFor(rig.Second.ReadResultAsync()), "The level was not checked yet.");

        // An extension can call from any thread.
        LevelCheckOutcome outcome = rig.WaitFor(Task.Run(() => rig.Second.RunAsync()));

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Refusal));
        Assert.AreEqual("test.first/a", outcome.Result!.Items.Single().Check);
    }

    [TestMethod]
    public void TheChecksAreThoseOfARun_WithTheirNamesAndWhatTheyLookFor()
    {
        LevelCheckEntry[] ofProgram = [.. LevelChecks.All.Select(static check => new LevelCheckEntry(check.Id, check.Name, check.Description))];
        Assert.IsTrue(ofProgram.Length > 0);
        using var rig = new LevelChecksRig(before: new FixedChecks(ofProgram));
        rig.First.Add(CreateCheck("a") with { Description = "Looks for a." });

        // An extension can call from any thread.
        IReadOnlyList<LevelCheckInfo> checks = rig.WaitFor(Task.Run(() => rig.Second.ReadChecksAsync()))!;

        CollectionAssert.AreEqual(rig.Problems.Checks.Select(static check => check.Id).ToArray(), checks.Select(static check => check.Id).ToArray());
        CollectionAssert.AreEqual(LevelChecks.All.Select(static check => check.Name.ToString()).ToArray(), checks.SkipLast(1).Select(static check => check.Title).ToArray());
        Assert.IsTrue(checks.SkipLast(1).All(static check => check.Extension is null && !string.IsNullOrWhiteSpace(check.Description)));
        Assert.AreEqual(new LevelCheckInfo("test.first/a", "First: Title") { Description = "Looks for a.", Extension = "test.first" }, checks[^1]);

        // Another extension adds one later, without words about it.
        rig.Second.Add(CreateCheck("b"));
        checks = rig.WaitFor(rig.First.ReadChecksAsync())!;
        Assert.AreEqual(new LevelCheckInfo("test.second/b", "Second: Title") { Extension = "test.second" }, checks[^1]);

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        LevelProblem problem = rig.WaitFor(rig.First.ReadResultAsync())!.Items.First(static problem => problem.Extension == "test.second");
        Assert.AreEqual((checks[^1].Id, checks[^1].Title), (problem.Check, problem.CheckTitle));
    }

    [TestMethod]
    public void ReadingTheChecksCanBeCancelled_AndAnotherLevelHasTheSameOnes()
    {
        using var rig = new LevelChecksRig();
        rig.First.Add(CreateCheck("a"));
        Task<IReadOnlyList<LevelCheckInfo>?> read = Task.Run(() => rig.Second.ReadChecksAsync());
        Task<IReadOnlyList<LevelCheckInfo>?> cancelled = Task.Run(() => rig.Second.ReadChecksAsync(new CancellationToken(canceled: true)));

        rig.Open(Level.CreateSimpleLevel());

        Assert.AreEqual("test.first/a", rig.WaitFor(read)!.Single().Id);
        rig.PumpUntil(() => cancelled.IsCompleted);
        Assert.IsTrue(cancelled.IsCanceled);
    }

    [TestMethod]
    public void EachRunToTheEndIsHeardOf_AndAStoppedOneIsNot()
    {
        using var rig = new LevelChecksRig();
        var heard = new List<LevelCheckNotice>();
        Task goesOn = Task.CompletedTask;
        LevelCheck check = CreateCheck("a");
        rig.First.Add(check with
        {
            FindAsync = async run =>
            {
                await goesOn;

                return await check.FindAsync(run);
            }
        });

        rig.Second.Checked += notice =>
        {
            heard.Add(notice);

            return Task.CompletedTask;
        };

        rig.Second.Checked += static _ => throw new InvalidOperationException("Another extension fails.");

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        rig.PumpUntil(() => heard.Count == 1);
        Assert.AreEqual((rig.Info.Revision, false, 1), (heard[0].Result.Revision, heard[0].Result.IsOutdated, heard[0].Result.Items.Count));

        // What the user ignores, and an edit, tell of no run.
        long revision = rig.Info.Revision;
        rig.Problems.SetIgnored(new IgnoredFindingsState(rig.Room.Level.Settings.IgnoredFindings.Add("test.first/a/code", "We know."), new Dictionary<Room, ImmutableSortedDictionary<string, string>>()));
        LevelProblem ignored = rig.WaitFor(rig.Second.ReadResultAsync())!.Items.Single();
        Assert.AreEqual((true, "We know."), (ignored.IsIgnored, ignored.Note));

        rig.Document.MarkChanged();
        LevelCheckResult old = rig.WaitFor(rig.Second.ReadResultAsync())!;
        Assert.AreEqual((revision, true), (old.Revision, old.IsOutdated));

        // The check waits, or it could be done before the stop.
        var end = new TaskCompletionSource();
        goesOn = end.Task;
        Task<LevelCheckEnd> stopped = rig.Problems.CheckAsync();
        rig.Problems.Stop();
        Assert.AreEqual(LevelCheckEnd.Stopped, rig.WaitFor(stopped));
        end.SetResult();
        rig.Pump();
        Assert.AreEqual(1, heard.Count);
    }

    [TestMethod]
    public void ACheckCannotStartTheChecks()
    {
        using var rig = new LevelChecksRig();
        LevelCheckOutcome? inner = null;

        rig.First.Add(new LevelCheck("a", "A", async run =>
        {
            inner = await rig.First.RunAsync(run.CancellationToken);

            return [];
        }));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Busy), (inner!.Kind, inner.Refusal));
        Assert.AreEqual("The level cannot be checked by a check itself or by the work before a build.", inner.Reason);
    }

    [TestMethod]
    public void TheWorkBeforeABuildCannotStartTheChecks_AndTheReasonNamesIt()
    {
        using var rig = new LevelChecksRig();
        using ExtensionRun step = rig.Runs.BeginReadOnly("Work before a build");

        LevelCheckOutcome outcome = rig.WaitFor(rig.First.RunAsync());

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Busy), (outcome.Kind, outcome.Refusal));
        StringAssert.Contains(outcome.Reason, "the work before a build");
        Assert.IsNull(rig.Problems.Findings);
    }

    [TestMethod]
    [DataRow("user", RefusalKind.Declined)]
    [DataRow("edit", RefusalKind.Changed)]
    [DataRow("level", RefusalKind.NothingOpen)]
    [DataRow("other run", RefusalKind.Busy)]
    public void ARunThatDoesNotEndTellsWhy_AndHasNoProblems(string what, RefusalKind refusal)
    {
        using var rig = new LevelChecksRig();
        var found = new TaskCompletionSource<IReadOnlyList<AddedFinding>>();
        rig.First.Add(new LevelCheck("slow", "Slow", _ => found.Task));

        if (what == "other run")
            _ = rig.Problems.CheckAsync();

        Task<LevelCheckOutcome> run = rig.Second.RunAsync();
        rig.PumpUntil(() => rig.Problems.Running is not null);

        if (what == "user")
            rig.Problems.Stop();
        else if (what == "edit")
            rig.Document.MarkChanged();
        else if (what == "level")
            rig.Open(Level.CreateSimpleLevel());

        LevelCheckOutcome outcome = rig.WaitFor(run);
        Assert.AreEqual((OutcomeKind.Refused, refusal, null), (outcome.Kind, outcome.Refusal, outcome.Result));
        Assert.IsNotNull(outcome.Reason);

        if (what == "other run")
            Assert.IsNotNull(rig.Problems.Running, "The run of the user goes on.");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheTokenStopsOnlyTheRunOfTheExtension(bool isOwn)
    {
        using var rig = new LevelChecksRig();
        using var cancellation = new CancellationTokenSource();
        var found = new TaskCompletionSource<IReadOnlyList<AddedFinding>>();
        rig.First.Add(new LevelCheck("slow", "Slow", _ => found.Task));

        if (!isOwn)
            _ = rig.Problems.CheckAsync();

        Task<LevelCheckOutcome> run = rig.Second.RunAsync(cancellation.Token);
        rig.PumpUntil(() => rig.Problems.Running is not null);

        if (!isOwn)
            rig.WaitFor(run);

        cancellation.Cancel();
        rig.Pump();

        if (isOwn)
            Assert.ThrowsException<OperationCanceledException>(() => rig.WaitFor(run));

        Assert.AreEqual(isOwn, rig.Problems.Running is null);
    }

    private static LevelCheck CreateCheck(string name)
        => new(name, "Title", static _ => Task.FromResult<IReadOnlyList<AddedFinding>>([new AddedFinding("code", MessageKind.Warning, "Text")]));

    // They find nothing.
    private sealed class FixedChecks(IReadOnlyList<LevelCheckEntry> checks) : ILevelCheckSource
    {
        public IReadOnlyList<LevelCheckEntry> Checks => checks;

        public Task<IReadOnlyList<ProgramFinding>> RunAsync(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProgramFinding>>([]);
    }
}
