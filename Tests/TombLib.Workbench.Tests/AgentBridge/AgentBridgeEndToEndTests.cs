using System.IO;
using System.Text.Json;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The whole path of an agent over the shared pieces, with no tool and no WPF: a stock MCP client starts the relay, which finds the bridge in the list of the running instances and
/// connects over its named pipe; the agent lists the commands, runs a query, runs an edit that is an undo step of the agent, undoes it and reads the state back. The end-to-end
/// tests of each tool run the same client over the composition of the tool.
/// </summary>
[TestClass]
public class AgentBridgeEndToEndTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "agent-e2e-" + Guid.NewGuid().ToString("N"))).FullName;

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task AnAgentThroughTheRelay_ListsTheCommands_RunsAQueryAndAnEdit_AndUndoesTheEditAsItsOwnStep()
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        CancellationToken token = timeout.Token;
        string agentSettingsFile = Path.Combine(_folder, "AgentSettings.json");

        await using var note = new NoteTool(agentSettingsFile);
        await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.TombIdeProjects, agentSettingsFile, token);

        // The agent sees the tools of the bridge and of the relay, and the listed commands with their kinds, and no other command of the host.
        CollectionAssert.IsSubsetOf(new[] { "list_commands", "query_command", "run_command", "list_instances", "select_instance" }, (await agent.ListToolNamesAsync(token)).ToArray());

        IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

        CollectionAssert.AreEquivalent(new[] { new ListedCommand("note.get", "query"), new ListedCommand("note.set", "action"), new ListedCommand(UndoCommandSet.UndoCommandId, "action") }, commands.ToArray());

        Assert.AreEqual("first", (await agent.QueryAsync("note.get", "{}", token)).Json().GetProperty("text").GetString());

        // The edit answers what changed, and it is one undo step of the agent.
        AgentAnswer edit = await agent.RunAsync("note.set", """{"text":"second"}""", token);

        Assert.AreEqual("second", edit.Json().GetProperty("text").GetString(), "An edit reads back what it changed.");
        Assert.AreEqual("second", note.Text);
        CollectionAssert.AreEqual(new[] { AgentRunOrigin.AgentAuthor }, note.History.UndoAuthors.ToArray(), "The step records that an agent made it.");
        Assert.AreEqual(0, note.Prompt.Requests.Count, "The bridge runs the edit without asking, as the mode of the test says.");

        // An agent that may undo (Full control) takes the step back, and the query reads the state before the edit.
        JsonElement undone = (await agent.RunAsync(UndoCommandSet.UndoCommandId, "{}", token)).Json();

        Assert.AreEqual(AgentRunOrigin.AgentAuthor, undone.GetProperty("author").GetString());
        Assert.AreEqual("first", (await agent.QueryAsync("note.get", "{}", token)).Json().GetProperty("text").GetString());
        Assert.AreEqual(0, note.History.UndoDescriptions.Count);

        // A command that the rule leaves out does not exist for the agent, and query_command runs no action.
        StringAssert.StartsWith((await agent.RunAsync("note.clear", "{}", token)).Text, "NotFound");
        StringAssert.StartsWith((await agent.QueryAsync("note.set", """{"text":"third"}""", token)).Text, "Refused");
        Assert.AreEqual("first", note.Text);
    }

    private sealed record NoteArguments(string Text);

    private sealed record NoteAnswer(string Text);

    // A tool of one note: a query reads it, an action sets it and records the undo step, an action the rule leaves out clears it, and the undo commands of the Toolkit play the steps.
    // Its bridge serves on a pipe of its own and enters itself in the list of the running instances beside the agent settings file of the test.
    private sealed class NoteTool : IAsyncDisposable
    {
        private readonly UndoTracker _tracker = new();
        private readonly UndoCommandSet _undo;
        private readonly CommandHost _commands = new(new CommandHostOptions { Dispatcher = InlineUiDispatcher.Instance });
        private readonly AgentBridgeHost _bridge;

        public NoteTool(string agentSettingsFile)
        {
            History = _tracker.CreateHistory("note");
            _tracker.ActiveHistory = History;
            _undo = new UndoCommandSet(_tracker);

            _ = _commands.AddUndoGroupSource(descriptor => _undo.BeginGroup(descriptor, AgentRunOrigin.UndoAuthor));
            _commands.Register(
                "note",
                [
                    CommandDescriptor.Create<NoteAnswer>("note.get", CommandKind.Query, (_, _) => Task.FromResult(new NoteAnswer(Text))).WithDescription("Reads the note."),
                    CommandDescriptor.Create<NoteArguments, NoteAnswer>("note.set", CommandKind.Action, (arguments, _, _) => Task.FromResult(Set(arguments.Text)))
                        .WithTitle("Set the note")
                        .WithDescription("Sets the note."),
                    CommandDescriptor.Create<NoteAnswer>("note.clear", CommandKind.Action, (_, _) => Task.FromResult(Set(string.Empty))).WithDescription("Clears the note."),
                    .. _undo.Commands
                ]);

            _bridge = new AgentBridgeHost(
                _commands,
                new AgentAllowRule(["note.get", "note.set", UndoCommandSet.UndoCommandId]),
                Prompt,
                new AgentBridgeOptions
                {
                    Name = AgentInstance.CreateBridgeName(AgentTools.TombIdeProjectsId),
                    Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(agentSettingsFile), AgentTools.TombIdeProjectsId),
                    BeginRun = static _ => AgentRunOrigin.BeginAgentRun(),
                    RunsWithoutAsking = static _ => true,
                    RefusalCooldown = TimeSpan.Zero
                });

            Assert.AreEqual(AgentBridgeStartOutcome.Started, _bridge.Start().Outcome);
        }

        public string Text { get; private set; } = "first";

        public UndoHistory History { get; }

        public AgentBridgeTestKit.FakePrompt Prompt { get; } = new();

        public async ValueTask DisposeAsync()
        {
            await _bridge.DisposeAsync();
            _commands.Dispose();
            _undo.Dispose();
        }

        private NoteAnswer Set(string text)
        {
            string before = Text;

            Text = text;
            History.Record(UndoEntryFactory.Create("Set the note", () => Text = before, () => Text = text));

            return new NoteAnswer(Text);
        }
    }
}
