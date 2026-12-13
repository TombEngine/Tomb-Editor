using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.OperationTracking;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Commands;

[TestClass]
public class CommandHostTests
{
    [TestMethod]
    public async Task Run_CompletesARegisteredCommandAndReportsItOnce()
    {
        using var host = new CommandHost();
        int runs = 0;
        var ran = new List<CommandRunCompletedEventArgs>();

        host.Register("file", [Action("file.save", () => runs++)]);
        host.CommandRunCompleted += (_, e) => ran.Add(e);

        CommandRunResult result = await host.RunAsync(new CommandRunRequest("file.save"));

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome);
        Assert.AreEqual(1, runs);
        Assert.AreEqual(1, ran.Count, "Ran is the single history: once per run.");
        Assert.AreEqual("file.save", ran[0].Request.CommandId);
    }

    [TestMethod]
    public void Register_GivesACommandTheAccessKeyOfTheTable_UnlessItDeclaresItsOwn()
    {
        using var host = new CommandHost(new CommandHostOptions { GetAccessKey = static id => id == "file.save" ? 'S' : id == "file.open" ? 'O' : null });

        host.Register(
            "file",
            [
                Action("file.save", () => { }).WithTitle("Save"),
                Action("file.open", () => { }).WithTitle("Open").WithAccessKey('p'),
                Action("file.close", () => { }).WithTitle("Close")
            ]);

        CommandDescriptor[] commands = [.. host.Catalog.Descriptors];

        Assert.AreEqual('S', commands.Single(static command => command.Id == "file.save").AccessKey, "The table gives the key.");
        Assert.AreEqual('p', commands.Single(static command => command.Id == "file.open").AccessKey, "A key that the command declares is kept.");
        Assert.IsNull(commands.Single(static command => command.Id == "file.close").AccessKey, "A command that the table does not know has none.");
    }

    [TestMethod]
    public void Register_GivesACommandTheIconOfTheTable_UnlessItDeclaresItsOwn()
    {
        using var host = new CommandHost(new CommandHostOptions { GetIcon = static id => id == "file.save" ? "General/Save" : id == "file.open" ? "General/folder" : null });

        host.Register(
            "file",
            [
                Action("file.save", () => { }).WithTitle("Save"),
                Action("file.open", () => { }).WithTitle("Open").WithIcon("General/Open"),
                Action("file.close", () => { }).WithTitle("Close")
            ]);

        CommandDescriptor[] commands = [.. host.Catalog.Descriptors];

        Assert.AreEqual("General/Save", commands.Single(static command => command.Id == "file.save").IconKey, "The table gives the icon.");
        Assert.AreEqual("General/Open", commands.Single(static command => command.Id == "file.open").IconKey, "An icon that the command declares is kept.");
        Assert.IsNull(commands.Single(static command => command.Id == "file.close").IconKey, "A command that the table does not know has none.");
    }

    [TestMethod]
    public async Task Run_SaysWhyACommandDidNotRun()
    {
        using var host = new CommandHost();

        host.Register("edit", [Action("edit.cut", () => { }).WithAvailability(() => "Nothing is selected.")]);

        CommandRunResult unavailable = await host.RunAsync(new CommandRunRequest("edit.cut"));
        CommandRunResult missing = await host.RunAsync(new CommandRunRequest("edit.paste"));

        Assert.AreEqual(CommandRunOutcome.Unavailable, unavailable.Outcome);
        Assert.AreEqual("Nothing is selected.", unavailable.Message);
        Assert.AreEqual(CommandRunOutcome.NotFound, missing.Outcome);
    }

    [TestMethod]
    public void CanRun_FollowsTheAvailabilityCheckAndRaisesStateChanged()
    {
        using var host = new CommandHost();
        bool hasSelection = false;
        var changed = new List<string?>();

        host.Register("edit", [Action("edit.cut", () => { }).WithAvailability(() => hasSelection ? null : "Nothing is selected.")]);
        host.Runner.CommandStateChanged += (_, e) => changed.Add(e.CommandId);

        Assert.IsFalse(host.CanRun("edit.cut"));
        Assert.IsFalse(host.CanRun("edit.unknown"));

        hasSelection = true;
        host.RaiseCommandStateChanged("edit.cut");

        Assert.IsTrue(host.CanRun("edit.cut"));
        CollectionAssert.AreEqual(new string?[] { "edit.cut" }, changed);
    }

    [TestMethod]
    public async Task Run_LogsAFailedCommandOnce()
    {
        var logger = new CapturingLogger<CommandHost>();
        using var host = new CommandHost(logger: logger);

        host.Register("build", [Action("build.run", () => throw new InvalidOperationException("boom"))]);

        CommandRunResult result = await host.RunAsync(new CommandRunRequest("build.run"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(1, logger.Warnings.Count);
        StringAssert.Contains(logger.Warnings[0], "build.run");
    }

    [TestMethod]
    public async Task Run_DoesNotLogAnUnavailableCommandAsAFailure()
    {
        var logger = new CapturingLogger<CommandHost>();
        using var host = new CommandHost(logger: logger);

        host.Register("edit", [Action("edit.cut", () => { }).WithAvailability(() => "Nothing is selected.")]);

        await host.RunAsync(new CommandRunRequest("edit.cut"));

        Assert.AreEqual(0, logger.Warnings.Count);
    }

    [TestMethod]
    public void Start_RunsTheCommandOfAKeyOrAMenuClick()
    {
        using var host = new CommandHost();
        int runs = 0;

        host.Register("view", [Action("view.problems", () => runs++)]);

        host.Start("view.problems");

        Assert.AreEqual(1, runs, "Without a dispatcher the handler runs on the calling thread before Start returns.");
    }

    [TestMethod]
    public void Register_RemovesExactlyTheBatchOfTheHandle()
    {
        using var host = new CommandHost();

        IDisposable first = host.Register("one", [Action("one.a", () => { })]);
        host.Register("two", [Action("two.a", () => { })]);

        first.Dispose();

        Assert.IsFalse(host.Catalog.TryGetDescriptor("one.a", out _));
        Assert.IsTrue(host.Catalog.TryGetDescriptor("two.a", out _));
    }

    [TestMethod]
    public void Register_RefusesAnIdThatIsAlreadyInTheCatalog()
    {
        using var host = new CommandHost();

        host.Register("file", [Action("file.save", () => { })]);

        Assert.ThrowsException<ArgumentException>(() => host.Register("other", [Action("file.save", () => { })]));
    }

    [TestMethod]
    public async Task Run_OpensOneUndoGroupPerSourceAndClosesThemLastFirst()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.AddUndoGroupSource(descriptor => new Group(steps, "explorer", descriptor));
        host.Register("edit", [Action("edit.format", () => steps.Add("handler"))]);

        await host.RunAsync(new CommandRunRequest("edit.format"));

        CollectionAssert.AreEqual(
            new[] { "open documents edit.format", "open explorer edit.format", "handler", "close explorer edit.format", "close documents edit.format" },
            steps);
    }

    [TestMethod]
    public async Task Run_LeavesACommandOutOfAHistoryThatReturnsNoGroup()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(static _ => null);
        host.AddUndoGroupSource(descriptor => new Group(steps, "explorer", descriptor));
        host.Register("edit", [Action("edit.format", () => { })]);

        await host.RunAsync(new CommandRunRequest("edit.format"));

        CollectionAssert.AreEqual(new[] { "open explorer edit.format", "close explorer edit.format" }, steps);
    }

    [TestMethod]
    public async Task Run_KeepsTheGroupOpenAcrossAFailureAndClosesIt()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.Register("edit", [Action("edit.format", () => throw new InvalidOperationException("boom"))]);

        CommandRunResult result = await host.RunAsync(new CommandRunRequest("edit.format"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        CollectionAssert.AreEqual(new[] { "open documents edit.format", "close documents edit.format" }, steps, "The step covers the failure, so the user can undo what the handler did before it failed.");
    }

    [TestMethod]
    public async Task Run_ClosesTheOpenedGroupsWhenALaterSourceThrows()
    {
        using var host = new CommandHost();
        var steps = new List<string>();
        int handlerRuns = 0;

        host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.AddUndoGroupSource(static _ => throw new InvalidOperationException("no history"));
        host.Register("edit", [Action("edit.format", () => handlerRuns++)]);

        CommandRunResult result = await host.RunAsync(new CommandRunRequest("edit.format"));

        Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
        Assert.AreEqual(0, handlerRuns, "A factory that throws ends the run before the handler starts.");
        CollectionAssert.AreEqual(new[] { "open documents edit.format", "close documents edit.format" }, steps);
    }

    [TestMethod]
    public async Task CreateRunner_OpensTheGateBeforeTheGroupsAndClosesItAfterThem()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.Register("edit", [Action("edit.format", () => steps.Add("handler"))]);

        CommandRunner runner = host.CreateRunner(descriptor => new Group(steps, "gate", descriptor));

        await runner.RunAsync(new CommandRunRequest("edit.format"));

        CollectionAssert.AreEqual(
            new[] { "open gate edit.format", "open documents edit.format", "handler", "close documents edit.format", "close gate edit.format" },
            steps);

        steps.Clear();
        await host.RunAsync(new CommandRunRequest("edit.format"));

        CollectionAssert.AreEqual(new[] { "open documents edit.format", "handler", "close documents edit.format" }, steps, "The runner of the host has no gate.");
    }

    [TestMethod]
    public async Task CreateRunner_EndsTheRunAsFailedWhenTheGateRefuses_AndClosesTheGateWhenAGroupThrows()
    {
        using var host = new CommandHost();
        var steps = new List<string>();
        int handlerRuns = 0;

        host.Register("edit", [Action("edit.format", () => handlerRuns++)]);

        CommandRunner refusing = host.CreateRunner(static _ => throw new InvalidOperationException("busy"));
        CommandRunResult refused = await refusing.RunAsync(new CommandRunRequest("edit.format"));

        Assert.AreEqual(CommandRunOutcome.Failed, refused.Outcome);
        StringAssert.Contains(refused.Message, "busy");
        Assert.AreEqual(0, handlerRuns);

        host.AddUndoGroupSource(static _ => throw new InvalidOperationException("no history"));

        CommandRunner gated = host.CreateRunner(descriptor => new Group(steps, "gate", descriptor));
        CommandRunResult failed = await gated.RunAsync(new CommandRunRequest("edit.format"));

        Assert.AreEqual(CommandRunOutcome.Failed, failed.Outcome);
        CollectionAssert.AreEqual(new[] { "open gate edit.format", "close gate edit.format" }, steps);
    }

    [TestMethod]
    public async Task Run_OpensNoGroupForAQuery()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.Register("document", [CommandDescriptor.Create<int>("document.read", CommandKind.Query, (_, _) => Task.FromResult(1))]);

        await host.RunAsync(new CommandRunRequest("document.read"));

        Assert.AreEqual(0, steps.Count, "A query changes nothing, so it opens no undo step.");
    }

    [TestMethod]
    public async Task AddUndoGroupSource_StopsOpeningGroupsWhenItsHandleIsDisposed()
    {
        using var host = new CommandHost();
        var steps = new List<string>();

        IDisposable source = host.AddUndoGroupSource(descriptor => new Group(steps, "documents", descriptor));
        host.Register("edit", [Action("edit.format", () => { })]);

        source.Dispose();

        await host.RunAsync(new CommandRunRequest("edit.format"));

        Assert.AreEqual(0, steps.Count);
    }

    [TestMethod]
    public async Task Run_ListsTheRunAsAnOperationWhileItIsRunning()
    {
        using var host = new CommandHost();
        var gate = new TaskCompletionSource();
        IReadOnlyList<OperationSnapshot> whileRunning = [];

        host.Register(
            "build",
            [CommandDescriptor.CreateWithoutResult("build.run", CommandKind.Action, async (_, _) =>
            {
                whileRunning = host.OperationTracker.CaptureRunning();

                await gate.Task;
            }).WithTitle("Build level")]);

        Task<CommandRunResult> run = host.RunAsync(new CommandRunRequest("build.run"));

        gate.SetResult();
        await run;

        Assert.AreEqual(1, whileRunning.Count);
        Assert.AreEqual("Build level", whileRunning[0].Title);
        Assert.AreEqual(0, host.OperationTracker.CaptureRunning().Count, "The operation ends with the run.");
    }

    [TestMethod]
    public void AddWorkbenchCommands_RegistersTheContributorsAndSharesOneHost()
    {
        var services = new ServiceCollection();

        services.AddWorkbenchCommands().AddCommandContributor<FileCommands>().AddCommandContributor<ViewCommands>();

        using ServiceProvider provider = services.BuildServiceProvider();

        var host = provider.GetRequiredService<CommandHost>();

        Assert.AreSame(host, provider.GetRequiredService<CommandHost>());
        Assert.AreSame(host.Runner, provider.GetRequiredService<CommandRunner>());
        Assert.AreSame(host.Catalog, provider.GetRequiredService<MutableCommandCatalog>());
        Assert.AreSame(host.Catalog, provider.GetRequiredService<ICommandCatalog>());
        Assert.AreSame(host.OperationTracker, provider.GetRequiredService<OperationTracker>());
        Assert.IsTrue(host.Catalog.TryGetDescriptor("file.save", out _));
        Assert.IsTrue(host.Catalog.TryGetDescriptor("view.problems", out _));
    }

    private static CommandDescriptor Action(string id, Action run)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) =>
        {
            run();

            return Task.CompletedTask;
        });

    private sealed class Group : IDisposable
    {
        private readonly List<string> _steps;
        private readonly string _label;

        public Group(List<string> steps, string source, CommandDescriptor descriptor)
        {
            _steps = steps;
            _label = $"{source} {descriptor.Id}";

            steps.Add($"open {_label}");
        }

        public void Dispose()
            => _steps.Add($"close {_label}");
    }

    private sealed class FileCommands : ICommandContributor
    {
        public string Contributor => "file";

        public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
            => [Action("file.save", () => { })];
    }

    private sealed class ViewCommands : ICommandContributor
    {
        public string Contributor => "view";

        public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
            => [Action("view.problems", () => { })];
    }
}
