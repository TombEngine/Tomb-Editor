using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using WadTool.Agent;
using WadTool.Commands;
using WadTool.History;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Commands;

/// <summary>
/// What the tests of the commands with ids share: the fixture wad as the destination of a scope without a window, and a command host with every contributor but the one of the menus. The
/// arguments and the answers go through JSON, as those of an agent do.
/// </summary>
public abstract class WadCommandTestBase
{
    private ToolScope _scope = null!;
    private CommandHost _host = null!;

    [TestInitialize]
    public void Initialize()
    {
        _scope = new ToolScope();
        _host = new CommandHost(new CommandHostOptions { CannotBeUndone = static id => WadToolAgentDefinition.CannotBeUndone.Contains(id) });

        foreach (var contributor in _scope.Services.GetServices<ICommandContributor>().Where(static contributor => contributor is not WadToolCommandContributor))
            _ = _host.Register(contributor.Contributor, contributor.CreateCommands(_host));

        // The undo steps of the runs and of the batches, as the undo contributor of the program adds them.
        var undo = new UndoCommandSet(
            _scope.Services.GetRequiredService<UndoTracker>(),
            new UndoCommandOptions { UndoAsync = WadHistory.UndoAsync, RedoAsync = WadHistory.RedoAsync });

        _ = _host.AddUndoGroupSource(undo.BeginGroup);
        _ = _host.AddBatchUndoSource(undo.BeginBatch);

        _scope.Wads.Destination = WadFixture.Create();
    }

    [TestCleanup]
    public void Cleanup()
        => _scope.Dispose();

    internal ToolScope Scope => _scope;

    protected Wad2 Wad => _scope.Wads.Destination;

    protected int Steps => History.History.UndoDescriptions.Count;

    private WadHistory History => WadHistory.Of(_scope.Workspace.Destination ?? throw new AssertFailedException("The scope has no destination."));

    protected string Dump()
        => WadTextDump.Dump(Wad);

    protected UndoOutcome Undo()
        => History.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome;

    protected UndoOutcome Redo()
        => History.History.RedoAsync().AsTask().GetAwaiter().GetResult().Outcome;

    // The declared type of the arguments is object, which JSON writes by the type of the value.
    protected TResult Get<TResult>(string id, object arguments)
        where TResult : class
    {
        AssertPreviewLeavesNothing(id, arguments);

        var result = Run(id, arguments);

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

        return result.ReadValue<TResult>() ?? throw new AssertFailedException(id + " answered nothing.");
    }

    protected string AssertFails(CommandRunOutcome outcome, string id, object arguments)
    {
        string before = Dump();
        int steps = Steps;
        var result = Run(id, arguments);

        Assert.AreEqual(outcome, result.Outcome, id + ": " + result.Message);
        Assert.AreEqual(before, Dump(), "A refusal changes nothing.");
        Assert.AreEqual(steps, Steps, "A refusal is no step.");

        return result.Message ?? string.Empty;
    }

    // Undoes the only step and redoes it, and compares the wad each time.
    protected void AssertOneStep(string before)
    {
        string after = Dump();

        Assert.AreEqual(1, Steps);
        Assert.AreNotEqual(before, after);
        Assert.AreEqual(UndoOutcome.Applied, Undo());
        Assert.AreEqual(before, Dump());
        Assert.AreEqual(UndoOutcome.Applied, Redo());
        Assert.AreEqual(after, Dump());
    }

    // Every action that a test runs first runs in a preview of an agent, which takes it back, or refuses it when no undo step can.
    private void AssertPreviewLeavesNothing(string id, object arguments)
    {
        if (!_host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor) || descriptor.Kind is not CommandKind.Action)
            return;

        string before = Dump();
        int steps = Steps;

        CommandBatchResult preview = _host.CreateRunner(static _ => null, static _ => null)
            .RunBatchAsync(new CommandBatchRequest([CommandRunRequest.Create(id, arguments)]) { Preview = true })
            .GetAwaiter()
            .GetResult();

        CommandRunOutcome expected = WadToolAgentDefinition.CannotBeUndone.Contains(id) ? CommandRunOutcome.Unavailable : CommandRunOutcome.Completed;

        Assert.AreEqual(expected, preview.Outcome, id + ": " + preview.Message);
        Assert.AreEqual(before, Dump(), id + " left a change behind in a preview.");
        Assert.AreEqual(steps, Steps, id + " left a step behind in a preview.");
    }

    private CommandRunResult Run(string id, object arguments)
        => _host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}
