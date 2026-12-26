using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.AgentSession;
using TombEditor.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The summary of an agent session (<c>edit.session-summary</c>) through the real host: the steps of agents in order with their command, rooms and kinds of change and without the steps of the
/// user, their undo and redo by the user or the agent, a step that left the history, the filters and the pages, and no step of its own.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AgentSessionQueryTests
{
    private static readonly GroupCommandRow[] s_rows = 
    [
        new(AgentSessionCommandIds.Summary, CommandKind.Query, "AgentSession.Summary"),
        new(AgentSessionCommandIds.UnsavedChanges, CommandKind.Query, "AgentSession.UnsavedChanges")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<AgentSessionCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheStepsOfAgentsAreListedInOrder_WithTheirCommandRoomsAndChanges_AndTheStepsOfTheUserAreLeftOut()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = Rig.Create(workspace);
            Room room = workspace.Level.Rooms[0]!;

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 1).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.reshape", null).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 2).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 3).Outcome);

            int stepsBefore = workspace.Undo.Bridge.History.UndoDescriptions.Count;
            AgentSummaryResult summary = rig.Summary("{}");

            Assert.AreEqual(stepsBefore, workspace.Undo.Bridge.History.UndoDescriptions.Count, "The summary makes no step.");
            Assert.AreEqual((2, 2, 0, 0), (summary.StepCount, summary.AppliedCount, summary.UndoneCount, summary.Remaining));
            CollectionAssert.AreEqual(new[] { 1, 2 }, summary.Steps.Select(static step => step.Number).ToArray());
            CollectionAssert.AreEqual(new[] { "Agent: Reshape the room", "Agent: Set the cell" }, summary.Steps.Select(static step => step.Title).ToArray(), "The names that the Edit menu shows.");
            CollectionAssert.AreEqual(new[] { "test.reshape", "test.set" }, summary.Steps.Select(static step => step.Command).ToArray());

            AgentStepEntry reshape = summary.Steps[0];

            Assert.AreEqual(new AgentStepRoom(0, room.Name), reshape.Rooms.Single());
            CollectionAssert.AreEqual(
                new[] { new AgentStepChange(UndoChangeKind.Geometry, 1), new AgentStepChange(UndoChangeKind.RoomProperties, 1) },
                reshape.Changes.ToArray(),
                "One room changed its geometry and its properties, counted once each although the geometry was pushed twice.");
            Assert.AreEqual(new AgentStepChange(UndoChangeKind.Other, 1), summary.Steps[1].Changes.Single(), "A change that the kinds do not know is counted as other.");
            Assert.AreEqual(0, summary.Steps[1].Rooms.Count);
            Assert.IsTrue(summary.Steps.All(static step => step is { State: AgentStepState.Applied, InUndoHistory: true, UndoCount: 0, LastPlayedBy: null }));
        });
    }

    [TestMethod]
    public void AnUndoAndARedoAreFollowedWithWhoPlayedThem_AndAStepWhoseRedoListEndedCanNoLongerBeRedone()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = Rig.Create(workspace);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 1).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", 2).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent(TombEditorUndoContributor.AgentUndoId, "{}").Outcome);

            AgentStepEntry undone = rig.Summary("{}").Steps[1];

            Assert.AreEqual((AgentStepState.Undone, true, 1, AgentRunOrigin.AgentAuthor), (undone.State, undone.InUndoHistory, undone.UndoCount, undone.LastPlayedBy));

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser(TombEditorUndoContributor.RedoId).Outcome);

            AgentStepEntry redone = rig.Summary("{}").Steps[1];

            Assert.AreEqual((AgentStepState.Applied, 1, AgentRunOrigin.UserAuthor), (redone.State, redone.RedoCount, redone.LastPlayedBy));

            // The user undoes the step and makes one of their own, which ends the redo list.
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser(TombEditorUndoContributor.UndoId).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 5).Outcome);

            AgentSummaryResult summary = rig.Summary("{}");
            AgentSummaryResult onlyUndone = rig.Summary("{\"state\": \"undone\"}");

            Assert.AreEqual((AgentStepState.Undone, false, 2), (summary.Steps[1].State, summary.Steps[1].InUndoHistory, summary.Steps[1].UndoCount), "Undone, and it cannot be redone any more.");
            Assert.AreEqual((AgentStepState.Applied, true), (summary.Steps[0].State, summary.Steps[0].InUndoHistory));
            Assert.AreEqual((1, 1), (summary.AppliedCount, summary.UndoneCount));
            Assert.AreEqual(2, onlyUndone.Steps.Single().Number);
        });
    }

    [TestMethod]
    public void TheAnswerIsPagedAndFilteredByRoom_AndRefusesAPageOutOfRange()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = Rig.Create(workspace);

            for (int value = 1; value <= 3; value++)
                Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.set", value).Outcome);

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.reshape", null).Outcome);

            AgentSummaryResult page = rig.Summary("{\"offset\": 1, \"limit\": 2}");
            AgentSummaryResult ofTheRoom = rig.Summary("{\"room\": 0}");

            Assert.AreEqual((4, 1, 1), (page.Total, page.Offset, page.Remaining));
            CollectionAssert.AreEqual(new[] { 2, 3 }, page.Steps.Select(static step => step.Number).ToArray());
            Assert.AreEqual(4, ofTheRoom.Steps.Single().Number, "Only the step that changed the room.");
            Assert.AreNotEqual(page.Fingerprint, ofTheRoom.Fingerprint);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.RunAsAgent(AgentSessionCommandIds.Summary, "{\"limit\": 0}").Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.RunAsAgent(AgentSessionCommandIds.Summary, "{\"limit\": 201}").Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, rig.RunAsAgent(AgentSessionCommandIds.Summary, "{\"offset\": -1}").Outcome);
        });
    }

    [TestMethod]
    public void TheUnsavedChangesListTheStepsOfTheUserAndOfAgentsTogether_NewestFirst_UntilTheLevelIsSaved()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = Rig.Create(workspace);

            workspace.Document.MarkSaved();

            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsUser("test.set", 1).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, rig.RunAsAgent("test.reshape", null).Outcome);
            workspace.Document.MarkChanged();

            UnsavedChangesResult all = rig.UnsavedChanges("{}");
            UnsavedChange reshape = all.Changes[0];

            Assert.AreEqual((true, 2, 2, 0), (all.IsUnsaved, all.ChangeCount, all.Total, all.Remaining));
            CollectionAssert.AreEqual(new[] { (2, AgentRunOrigin.AgentAuthor), (1, AgentRunOrigin.UserAuthor) }, all.Changes.Select(static change => (change.Number, change.Author)).ToArray());
            Assert.AreEqual(("Agent: Reshape the room", "test.reshape", true, AgentStepState.Applied), (reshape.Title, reshape.Command, reshape.IsUndoStep, reshape.State));
            Assert.AreEqual(new AgentStepRoom(0, workspace.Level.Rooms[0]!.Name), reshape.Rooms.Single());

            Assert.AreEqual(1, rig.UnsavedChanges("{\"author\": \"user\"}").Changes.Single().Number);
            Assert.AreEqual(2, rig.UnsavedChanges("{\"room\": 0}").Changes.Single().Number);
            Assert.AreEqual((1, 1), (rig.UnsavedChanges("{\"limit\": 1}").Changes.Count, rig.UnsavedChanges("{\"limit\": 1}").Remaining));

            workspace.Document.MarkSaved();

            UnsavedChangesResult saved = rig.UnsavedChanges("{}");

            Assert.AreEqual((false, 0), (saved.IsUnsaved, saved.ChangeCount));
        });
    }

    private sealed record SetArguments(int Value);

    // A host over the editor with a runner of the user and a runner of an agent, and two Actions of the test: one that sets a cell (a change of no kind of the editor) and one that changes
    // the geometry of the first room twice and its properties once.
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

        public static Rig Create(Workspace workspace)
        {
            var services = new ServiceCollection();

            services.AddSingleton<Func<IWindowOwner?>>(static () => null);
            services.AddStateOf(workspace);
            services.AddTombEditor();

            var rig = new Rig(services.BuildServiceProvider());
            var cell = new Cell();

            rig.Host.Register("test", [
                CommandDescriptor.Create<SetArguments, int>("test.set", CommandKind.Action, (arguments, _, _) =>
                {
                    int before = cell.Value;

                    cell.Set(arguments.Value);
                    workspace.Undo.Push(cell.Instance(before));

                    return Task.FromResult(arguments.Value);
                }).WithTitle("Set the cell"),
                CommandDescriptor.CreateWithoutResult("test.reshape", CommandKind.Action, (_, _) =>
                {
                    Room room = workspace.Level.Rooms[0]!;

                    workspace.Undo.PushGeometryChanged(room);
                    workspace.Undo.PushRoomPropertiesChanged(room);
                    workspace.Undo.PushGeometryChanged(room);

                    return Task.CompletedTask;
                }).WithTitle("Reshape the room")]);

            return rig;
        }

        public AgentSummaryResult Summary(string argumentsJson)
        {
            CommandRunResult run = RunAsAgent(AgentSessionCommandIds.Summary, argumentsJson);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            return run.ReadValue<AgentSummaryResult>()!;
        }

        public UnsavedChangesResult UnsavedChanges(string argumentsJson)
        {
            CommandRunResult run = RunAsAgent(AgentSessionCommandIds.UnsavedChanges, argumentsJson);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            return run.ReadValue<UnsavedChangesResult>()!;
        }

        public CommandRunResult RunAsUser(string id, int? value = null)
            => Host.RunAsync(Request(id, value is { } set ? "{\"value\": " + set + "}" : null)).GetAwaiter().GetResult();

        public CommandRunResult RunAsAgent(string id, int value)
            => RunAsAgent(id, "{\"value\": " + value + "}");

        public CommandRunResult RunAsAgent(string id, string? argumentsJson)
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
