using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Tests.Commands;

/// <summary>
/// The batches of the runners that the command host creates: the step of every batch source around all the runs, kept whole or taken back newest history first, under the gate of
/// the batch, and a command that keeps no undo step refused inside a batch although a gate stands in front of its run.
/// </summary>
[TestClass]
public class CommandHostBatchTests
{
    [TestMethod]
    public async Task ABatchRunsInsideTheStepOfEverySource_UnderItsGate_AndIsKept()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, descriptor.Id));
        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.AddBatchUndoSource(title => new Step(steps, "explorer", title));
        host.Register("edit", [Action("edit.format", () => steps.Add("format")), Action("edit.indent", () => steps.Add("indent"))]);

        CommandRunner runner = host.CreateRunner(beginBatch: title => new Step(steps, "gate", title));

        Assert.IsFalse(host.Runner.SupportsBatches, "The runner of the host is created before any source, so the keys and the menus run no batch.");
        Assert.IsTrue(runner.SupportsBatches);

        CommandBatchResult result = await runner.RunBatchAsync(Batch("Tidy", "edit.format", "edit.indent"));

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
        Assert.AreEqual(CommandBatchRevertOutcome.None, result.Revert);
        CollectionAssert.AreEqual(
            new[]
            {
                "open gate Tidy", "open documents Tidy", "open explorer Tidy",
                "open edit.format", "format", "close edit.format", "open edit.indent", "indent", "close edit.indent",
                "close explorer Tidy", "close documents Tidy", "close gate Tidy"
            },
            steps);
    }

    [TestMethod]
    public async Task ARunnerCreatedWithoutABatchSourceRunsNoBatch()
    {
        using var host = new CommandHost();
        int runs = 0;

        host.Register("edit", [Action("edit.format", () => runs++)]);

        CommandRunner runner = host.CreateRunner(beginBatch: static _ => throw new InvalidOperationException("never opened"));
        CommandBatchResult result = await runner.RunBatchAsync(Batch("Tidy", "edit.format"));

        Assert.IsFalse(runner.SupportsBatches, "A tool whose history cannot take a batch back offers none.");
        Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome);
        Assert.AreEqual(0, runs);
    }

    [TestMethod]
    public async Task ABatchThatFails_TakesBackEveryHistoryNewestFirst_AndClosesTheGateLast()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, descriptor.Id));
        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.AddBatchUndoSource(title => new Step(steps, "explorer", title));
        host.Register("edit", [Action("edit.format", () => { }), Action("edit.break", () => throw new InvalidOperationException("broken"))]);

        CommandRunner runner = host.CreateRunner(beginBatch: title => new Step(steps, "gate", title));
        CommandBatchResult result = await runner.RunBatchAsync(Batch("Tidy", "edit.format", "edit.break"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(1, result.FailedRunIndex);
        Assert.AreEqual(CommandBatchRevertOutcome.Reverted, result.Revert, result.Message);
        CollectionAssert.AreEqual(
            new[] { "revert explorer Tidy", "revert documents Tidy", "close explorer Tidy", "close documents Tidy", "close gate Tidy" },
            steps.SkipWhile(static step => !step.StartsWith("revert", StringComparison.Ordinal)).ToArray());
    }

    [TestMethod]
    public async Task AHistoryThatRefusesAfterAnotherTookItsPartBack_FailsTheBatch_AndTheRestStaysToUndo()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, descriptor.Id));
        host.AddBatchUndoSource(title => new Step(steps, "documents", title, refuses: true));
        host.AddBatchUndoSource(title => new Step(steps, "explorer", title));
        host.Register("edit", [Action("edit.format", () => { })]);

        CommandBatchResult result = await host.CreateRunner().RunBatchAsync(Batch("Tidy", "edit.format") with { Preview = true });

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(CommandBatchRevertOutcome.Failed, result.Revert, "One history took its part back and the other did not, so the batch was neither kept nor taken back.");
        StringAssert.Contains(result.Message, "Part of the batch was taken back");
        CollectionAssert.Contains(steps, "close documents Tidy");
    }

    [TestMethod]
    public async Task ASourceThatCannotHoldTheBatchRefusesItWhole_AndTheStepsThatOpenedAreClosed()
    {
        using var host = new CommandHost();
        var steps = new List<string>();
        int runs = 0;

        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.AddBatchUndoSource(static _ => null);
        host.Register("edit", [Action("edit.format", () => runs++)]);

        CommandRunner runner = host.CreateRunner(beginBatch: title => new Step(steps, "gate", title));
        CommandBatchResult result = await runner.RunBatchAsync(Batch("Tidy", "edit.format"));

        Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome);
        Assert.AreEqual(0, runs);
        CollectionAssert.AreEqual(new[] { "open gate Tidy", "open documents Tidy", "close documents Tidy", "close gate Tidy" }, steps);
    }

    [TestMethod]
    public async Task AGateThatRefusesTheBatchRunsNothing()
    {
        using var host = new CommandHost();
        var steps = new List<string>();
        int runs = 0;

        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.Register("edit", [Action("edit.format", () => runs++)]);

        CommandRunner runner = host.CreateRunner(beginBatch: static _ => throw new InvalidOperationException("the user is busy"));
        CommandBatchResult result = await runner.RunBatchAsync(Batch("Tidy", "edit.format"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        StringAssert.Contains(result.Message, "the user is busy");
        Assert.AreEqual(0, runs);
        Assert.AreEqual(0, steps.Count, "No step opens behind a gate that refused.");
    }

    [TestMethod]
    public async Task ACommandThatKeepsNoStepEndsAGatedBatchBeforeItRuns_AndStillRunsUnderItsGateOnItsOwn()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        // The undo command opens no group in the history, as the undo commands of the tools do; the gate stands in front of every run of the agent.
        host.AddUndoGroupSource(descriptor => descriptor.Id == "edit.undo" ? null : new Group(steps, descriptor.Id));
        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.Register("edit", [Action("edit.format", () => steps.Add("format")), Action("edit.undo", () => steps.Add("undo"))]);

        CommandRunner runner = host.CreateRunner(descriptor => new Gate(steps, descriptor.Id));
        CommandBatchResult batch = await runner.RunBatchAsync(Batch("Tidy", "edit.format", "edit.undo"));

        Assert.AreEqual(CommandRunOutcome.Unavailable, batch.Outcome, batch.Message);
        Assert.AreEqual(1, batch.FailedRunIndex);
        Assert.AreEqual(CommandBatchRevertOutcome.Reverted, batch.Revert);
        CollectionAssert.DoesNotContain(steps, "undo", "The undo would escape the step of the batch, so it never runs there.");
        CollectionAssert.Contains(steps, "close gate edit.undo", "The gate of the refused run is closed.");

        steps.Clear();

        CommandRunResult alone = await runner.RunAsync(new CommandRunRequest("edit.undo"));

        Assert.AreEqual(CommandRunOutcome.Completed, alone.Outcome);
        CollectionAssert.AreEqual(new[] { "open gate edit.undo", "undo", "close gate edit.undo" }, steps, "On its own, the undo runs under its gate as before.");
    }

    [TestMethod]
    public async Task ACommandThatCannotBeUndoneIsRefusedInABatch_ThoughAHistoryOpensAGroupForIt_AndRunsInItsGroupOnItsOwn()
    {
        using var host = new CommandHost(new CommandHostOptions { CannotBeUndone = static id => id == "file.save" });
        var steps = new List<string>();

        // A save can fill in a part of the document, so its run opens a group as every run does.
        host.AddUndoGroupSource(descriptor => new Group(steps, descriptor.Id));
        host.AddBatchUndoSource(title => new Step(steps, "documents", title));
        host.Register("edit", [Action("edit.format", () => steps.Add("format")), Action("file.save", () => steps.Add("save"))]);

        CommandRunner runner = host.CreateRunner();
        CommandBatchResult batch = await runner.RunBatchAsync(Batch("Tidy", "edit.format", "file.save"));

        Assert.AreEqual(CommandRunOutcome.Unavailable, batch.Outcome, batch.Message);
        Assert.AreEqual(1, batch.FailedRunIndex);
        Assert.AreEqual(CommandBatchRevertOutcome.Reverted, batch.Revert);
        CollectionAssert.DoesNotContain(steps, "save", "Nothing would take the file back.");

        steps.Clear();

        Assert.AreEqual(CommandRunOutcome.Completed, (await runner.RunAsync(new CommandRunRequest("file.save"))).Outcome);
        CollectionAssert.AreEqual(new[] { "open file.save", "save", "close file.save" }, steps);
    }

    [TestMethod]
    public void ABatchCanHoldAQueryAndEveryActionThatTheTableDoesNotName()
    {
        using var host = new CommandHost(new CommandHostOptions { CannotBeUndone = static id => id is "file.save" or "file.read" });
        using var plain = new CommandHost();

        Assert.IsFalse(host.CanRunInBatch(Action("file.save", static () => { })));
        Assert.IsTrue(host.CanRunInBatch(Action("edit.format", static () => { })));
        Assert.IsTrue(host.CanRunInBatch(CommandDescriptor.Create("file.read", CommandKind.Query, static (_, _) => Task.FromResult("text"))), "A query changes nothing.");
        Assert.IsTrue(plain.CanRunInBatch(Action("file.save", static () => { })), "A host without the table names no command.");
    }

    private static CommandBatchRequest Batch(string title, params string[] ids)
        => new([.. ids.Select(static id => new CommandRunRequest(id))]) { Title = title };

    private static CommandDescriptor Action(string id, Action run)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) =>
        {
            run();

            return Task.CompletedTask;
        });

    private sealed class Group : IDisposable
    {
        private readonly List<string> _steps;
        private readonly string _id;

        public Group(List<string> steps, string id)
        {
            _steps = steps;
            _id = id;

            steps.Add($"open {id}");
        }

        public void Dispose()
            => _steps.Add($"close {_id}");
    }

    private sealed class Gate : IDisposable
    {
        private readonly List<string> _steps;
        private readonly string _id;

        public Gate(List<string> steps, string id)
        {
            _steps = steps;
            _id = id;

            steps.Add($"open gate {id}");
        }

        public void Dispose()
            => _steps.Add($"close gate {_id}");
    }

    private sealed class Step : ICommandUndoHandle
    {
        private readonly List<string> _steps;
        private readonly string _label;
        private readonly bool _refuses;

        public Step(List<string> steps, string source, string title, bool refuses = false)
        {
            _steps = steps;
            _label = $"{source} {title}";
            _refuses = refuses;

            steps.Add($"open {_label}");
        }

        public ValueTask RevertAsync(CancellationToken cancellationToken)
        {
            if (_refuses)
                return ValueTask.FromException(new CommandUndoRefusedException("The history moved."));

            _steps.Add($"revert {_label}");

            return ValueTask.CompletedTask;
        }

        public void Dispose()
            => _steps.Add($"close {_label}");
    }
}
