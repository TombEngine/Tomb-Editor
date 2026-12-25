using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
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
/// The authors of the undo steps of the editor: a run of an agent is a step of the agent, named with the word Agent, and <c>edit.undo-own</c> takes back the newest steps of the agent and stops at
/// the first step of the user, which it never touches.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AgentUndoTests
{
    [TestMethod]
    public void TheStepsOfAnAgentRecordTheAgent_AndAgentUndoTakesBackOnlyThemAndStopsAtTheStepOfTheUser()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = Rig.Create(editor);
            var cell = new Cell();

            rig.AddSet("test.set", "Set the cell", editor, cell);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 1).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 2).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 3).Outcome);

            var history = editor.UndoManager.Bridge.History;

            CollectionAssert.AreEqual(new[] { AgentRunOrigin.AgentAuthor, AgentRunOrigin.AgentAuthor, AgentRunOrigin.UserAuthor }, history.UndoAuthors.ToArray());
            CollectionAssert.AreEqual(new[] { "Agent: Set the cell", "Agent: Set the cell", "Set the cell" }, history.UndoDescriptions.ToArray(), "The user sees in the Edit menu which steps an agent made.");

            CommandRunResult undo = rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{\"steps\": 5}");
            AgentUndoResult? answer = undo.ReadValue<AgentUndoResult>();

            Assert.AreEqual(CommandRunOutcome.Completed, undo.Outcome, undo.Message);
            Assert.IsNotNull(answer);
            Assert.AreEqual(2, answer.Undone.Count, "Both steps of the agent were undone.");
            Assert.IsNotNull(answer.StoppedBecause, "Fewer steps than asked: the answer says why.");
            Assert.AreEqual(0, answer.AgentStepsLeft);
            Assert.AreEqual("Set the cell", answer.NextUndo);
            Assert.IsFalse(answer.NextUndoIsAgentStep);
            Assert.AreEqual(1, cell.Value, "The change of the user stays.");

            CommandRunResult refused = rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{}");

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, "The newest step is the user's: the agent is refused, with the reason.");
            Assert.AreEqual(1, cell.Value);
            Assert.AreEqual(1, history.UndoDescriptions.Count, "The step of the user is never touched.");
            Assert.AreEqual(2, history.RedoDescriptions.Count, "The undone steps of the agent can be done again by the user.");
        });
    }

    [TestMethod]
    public void AStepOfTheUserOnTopOfTheStepsOfTheAgentRefusesAgentUndoAtOnce_AndAnUndoOfTheUserStillPlaysAnyStep()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = Rig.Create(editor);
            var cell = new Cell();

            rig.AddSet("test.set", "Set the cell", editor, cell);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 1).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 2).Outcome);

            CommandRunResult refused = rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{\"steps\": 1}");

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome);
            Assert.AreEqual(2, cell.Value, "Nothing was undone.");
            Assert.AreEqual(2, editor.UndoManager.Bridge.History.UndoDescriptions.Count);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser(TombEditorUndoContributor.UndoId).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser(TombEditorUndoContributor.UndoId).Outcome);
            Assert.AreEqual(0, cell.Value, "The undo of the user plays the step of the agent too.");
        });
    }

    [TestMethod]
    public void AgentUndoTakesNoMoreThanTheStepsItIsAskedFor_AndRefusesANumberOutOfRange()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = Rig.Create(editor);
            var cell = new Cell();

            rig.AddSet("test.set", "Set the cell", editor, cell);

            for (int value = 1; value <= 3; value++)
                Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", value).Outcome);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{\"steps\": 0}").Outcome);

            CommandRunResult undo = rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{}");
            AgentUndoResult? answer = undo.ReadValue<AgentUndoResult>();

            Assert.AreEqual(CommandRunOutcome.Completed, undo.Outcome, undo.Message);
            Assert.IsNotNull(answer);
            Assert.AreEqual(1, answer.Undone.Count);
            Assert.IsNull(answer.StoppedBecause);
            Assert.AreEqual(2, answer.AgentStepsLeft);
            Assert.IsTrue(answer.NextUndoIsAgentStep);
            Assert.AreEqual(2, cell.Value);
        });
    }

    private sealed record SetArguments(int Value);

    // A host over the editor with a runner of the user and a runner of an agent; the gate of the agent marks its runs as the agent bridge does.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly CommandRunner _agent;

        private Rig(ServiceProvider provider)
        {
            _provider = provider;
            Host = provider.GetRequiredService<CommandHost>();
            _agent = Host.CreateRunner(static _ => AgentRunOrigin.BeginAgentRun());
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

        // An Action that sets the cell to the value of its argument and pushes the step that restores it.
        public void AddSet(string id, string title, Editor editor, Cell cell)
            => Host.Register("test", [CommandDescriptor.Create<SetArguments, int>(id, CommandKind.Action, (arguments, _, _) =>
            {
                int before = cell.Value;

                cell.Set(arguments.Value);
                editor.UndoManager.Push(cell.Instance(before));

                return Task.FromResult(arguments.Value);
            }).WithTitle(title)]);

        public CommandRunResult RunAsUser(string id, int? value = null)
            => Host.RunAsync(Request(id, value is { } set ? "{\"value\": " + set + "}" : null)).GetAwaiter().GetResult();

        public CommandRunResult RunAsAgent(string id, int value)
            => RunAsAgent(id, "{\"value\": " + value + "}");

        public CommandRunResult RunAsAgent(string id, string argumentsJson)
            => _agent.RunAsync(Request(id, argumentsJson)).GetAwaiter().GetResult();

        public void Dispose()
            => _provider.Dispose();

        private static CommandRunRequest Request(string id, string? argumentsJson)
        {
            if (argumentsJson is null)
                return new CommandRunRequest(id);

            using var document = JsonDocument.Parse(argumentsJson);

            return new CommandRunRequest(id, document.RootElement);
        }
    }
}
