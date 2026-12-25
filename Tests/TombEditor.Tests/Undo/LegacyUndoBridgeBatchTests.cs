using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The batches of the editor: the runs that begin in the flow of a batch are one step named by the batch, a batch that is taken back undoes them newest first and leaves no step, and
/// nothing is undone over a step that reached the undo list while the batch was open.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LegacyUndoBridgeBatchTests
{
    [TestMethod]
    public void TheRunsInTheFlowOfABatchAreOneStepOfItsAuthor_WhenTheBatchIsKept()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var cell = new Cell();

        ICommandUndoHandle batch = bridge.BeginBatch("Agent: Set twice...", AgentRunOrigin.AgentAuthor) ?? throw new AssertFailedException("The batch opens.");

        SetInRun(editor, cell, "First", 1);
        SetInRun(editor, cell, "Second", 2);

        Assert.IsFalse(bridge.CanUndo, "The runs of the batch wait in the batch.");

        batch.Dispose();

        CollectionAssert.AreEqual(new[] { "Agent: Set twice" }, bridge.History.UndoDescriptions.ToArray());
        Assert.AreEqual(AgentRunOrigin.AgentAuthor, bridge.NextUndoAuthor);

        editor.UndoManager.Undo();

        Assert.AreEqual(0, cell.Value, "One undo takes the whole batch back.");
    }

    [TestMethod]
    public void ABatchThatIsTakenBackUndoesItsRunsNewestFirst_AndLeavesNoStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var earlier = new Cell();
        var cell = new Cell();

        earlier.Set(5);
        editor.UndoManager.Push(earlier.Instance(0));

        ICommandUndoHandle batch = bridge.BeginBatch("Batch") ?? throw new AssertFailedException("The batch opens.");

        SetInRun(editor, cell, "First", 1);
        SetInRun(editor, cell, "Second", 2);

        batch.RevertAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult();
        batch.Dispose();

        Assert.AreEqual(0, cell.Value);
        CollectionAssert.AreEqual(new[] { "value 2 -> 1", "value 1 -> 0" }, cell.Log);
        Assert.AreEqual(1, bridge.History.UndoDescriptions.Count, "The step from before the batch is all that the undo list holds.");
        Assert.IsFalse(bridge.CanRedo, "A batch that was taken back leaves no step to redo.");
        Assert.AreEqual(5, earlier.Value);
    }

    [TestMethod]
    public void AStepOfTheUserBetweenTwoRunsOfTheBatchIsItsOwn_AndTheBatchIsThenNotTakenBackButKept()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var cell = new Cell();
        var user = new Cell();
        ExecutionContext outside = ExecutionContext.Capture() ?? throw new AssertFailedException("The flow of the test has a context.");

        ICommandUndoHandle batch = bridge.BeginBatch("Batch") ?? throw new AssertFailedException("The batch opens.");

        SetInRun(editor, cell, "First", 1);

        // The user runs a command between two runs of the batch: a run of another flow, on the same thread.
        ExecutionContext.Run(outside, _ => SetInRun(editor, user, "User", 7), null);

        Assert.AreEqual(1, bridge.History.UndoDescriptions.Count, "The run of the user is a step of its own.");
        Assert.ThrowsException<CommandUndoRefusedException>(() => batch.RevertAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult());

        batch.Dispose();

        Assert.AreEqual(1, cell.Value, "Nothing was undone over the step of the user.");
        Assert.AreEqual(7, user.Value);
        CollectionAssert.AreEqual(new[] { "Batch", "User" }, bridge.History.UndoDescriptions.ToArray(), "The batch stays as one step to undo.");
    }

    [TestMethod]
    public void ALaterStepThatNoLongerFitsTheLevelEndsTheRevert_AndTheOlderChangesStayWithNoStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var older = new Cell();
        var newer = new Cell();

        ICommandUndoHandle batch = bridge.BeginBatch("Batch") ?? throw new AssertFailedException("The batch opens.");

        SetInRun(editor, older, "First", 1);
        SetInRun(editor, newer, "Second", 2);
        older.Valid = false;

        Assert.ThrowsException<CommandUndoIncompleteException>(() => batch.RevertAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult());

        batch.Dispose();

        Assert.AreEqual(0, newer.Value, "The newer run was taken back.");
        Assert.AreEqual(1, older.Value);
        Assert.IsFalse(bridge.CanUndo, "What could not be taken back has no step.");
    }

    [TestMethod]
    public void ABatchWhoseNewestStepNoLongerFitsTheLevelIsNotTakenBack_AndIsKept()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var cell = new Cell();

        ICommandUndoHandle batch = bridge.BeginBatch("Batch") ?? throw new AssertFailedException("The batch opens.");

        SetInRun(editor, cell, "First", 1);
        cell.Valid = false;

        Assert.ThrowsException<CommandUndoRefusedException>(() => batch.RevertAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult());

        batch.Dispose();

        Assert.AreEqual(1, cell.Value);
        Assert.AreEqual("Batch", bridge.NextUndoDescription);
    }

    [TestMethod]
    public void UndoIsRefusedWhileABatchIsOpen_AndNoBatchOpensInsideARunOrAnotherBatch()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var bridge = editor.UndoManager.Bridge;
        var cell = new Cell();

        cell.Set(1);
        editor.UndoManager.Push(cell.Instance(0));

        using (bridge.BeginRun("Run"))
            Assert.IsNull(bridge.BeginBatch("Batch"), "The batch could not take back its part of the run alone.");

        using (bridge.BeginBatch("Batch"))
        {
            Assert.IsNull(bridge.BeginBatch("Another"));
            Assert.AreEqual(UndoOutcome.Refused, bridge.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);
        }

        Assert.AreEqual(1, cell.Value);
        Assert.AreEqual(UndoOutcome.Applied, bridge.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);
    }

    [TestMethod]
    public void ABatchOfAnAgentThroughTheCommandHostIsOneStep_AndOneThatFailsOrHoldsAnUndoChangesNothing()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = Rig.Create(editor);
            var cell = new Cell();
            var history = editor.UndoManager.Bridge.History;

            rig.AddSet("test.set", "Set the cell", editor, cell);
            rig.Host.Register("fail", [CommandDescriptor.CreateWithoutResult("test.fail", CommandKind.Action, static (_, _) => throw new InvalidOperationException("broken"))]);

            CommandBatchResult kept = rig.RunBatch("Set twice", Set(1), Set(2));

            Assert.AreEqual(CommandRunOutcome.Completed, kept.Outcome, kept.Message);
            CollectionAssert.AreEqual(new[] { "Agent: Set twice" }, history.UndoDescriptions.ToArray());
            Assert.AreEqual(AgentRunOrigin.AgentAuthor, history.NextUndoAuthor);

            CommandBatchResult failed = rig.RunBatch("Set and fail", Set(3), new CommandRunRequest("test.fail"));

            Assert.AreEqual(CommandRunOutcome.Failed, failed.Outcome);
            Assert.AreEqual(CommandBatchRevertOutcome.Reverted, failed.Revert, failed.Message);
            Assert.AreEqual(2, cell.Value, "The run before the failure was taken back.");

            CommandBatchResult withUndo = rig.RunBatch("Set and undo", Set(4), new CommandRunRequest(TombEditorUndoContributor.AgentUndoId));

            Assert.AreEqual(CommandRunOutcome.Unavailable, withUndo.Outcome, "edit.undo-own keeps no step of its own, so a batch cannot take it back.");
            Assert.AreEqual(2, cell.Value);

            CommandBatchResult preview = rig.RunBatch("Try", true, Set(5));

            Assert.AreEqual(CommandRunOutcome.Completed, preview.Outcome, preview.Message);
            Assert.AreEqual(CommandBatchRevertOutcome.Reverted, preview.Revert);
            Assert.AreEqual(2, cell.Value);
            Assert.AreEqual(1, history.UndoDescriptions.Count, "Only the kept batch is a step.");
            Assert.IsFalse(history.CanRedo);
        });
    }

    private static CommandRunRequest Set(int value)
    {
        using var document = JsonDocument.Parse("{\"value\": " + value + "}");

        return new CommandRunRequest("test.set", document.RootElement);
    }

    private static void SetInRun(Editor editor, Cell cell, string title, int value)
    {
        using (editor.UndoManager.Bridge.BeginRun(title))
        {
            int before = cell.Value;

            cell.Set(value);
            editor.UndoManager.Push(cell.Instance(before));
        }
    }

    private sealed record SetArguments(int Value);

    // A host over the editor with a runner of an agent, whose gates mark its runs and batches as the agent bridge does.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly CommandRunner _agent;

        private Rig(ServiceProvider provider)
        {
            _provider = provider;
            Host = provider.GetRequiredService<CommandHost>();
            _agent = Host.CreateRunner(static _ => AgentRunOrigin.BeginAgentRun(), static _ => AgentRunOrigin.BeginAgentRun());
        }

        public CommandHost Host { get; }

        public static Rig Create(Editor editor)
        {
            var services = new ServiceCollection();

            services.AddSingleton<Func<IWindowOwner?>>(static () => null);
            services.AddStateOf(editor);
            services.AddTombEditor(() => editor);

            return new Rig(services.BuildServiceProvider());
        }

        public void AddSet(string id, string title, Editor editor, Cell cell)
            => Host.Register("test", [CommandDescriptor.Create<SetArguments, int>(id, CommandKind.Action, (arguments, _, _) =>
            {
                int before = cell.Value;

                cell.Set(arguments.Value);
                editor.UndoManager.Push(cell.Instance(before));

                return Task.FromResult(arguments.Value);
            }).WithTitle(title)]);

        public CommandBatchResult RunBatch(string title, params CommandRunRequest[] runs)
            => RunBatch(title, false, runs);

        public CommandBatchResult RunBatch(string title, bool preview, params CommandRunRequest[] runs)
            => _agent.RunBatchAsync(new CommandBatchRequest(runs) { Title = title, Preview = preview }).GetAwaiter().GetResult();

        public void Dispose()
            => _provider.Dispose();
    }
}
