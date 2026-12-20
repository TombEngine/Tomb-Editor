#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo.Commands;
using Nickelony.Toolkit.UserPipes;
using System;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using WadTool.Agent;
using WadTool.Commands;
using WadTool.Settings;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The agent bridge of WadTool: off until the switch of WadTool in the agent settings of the suite says so, an explicit list of commands pinned by a golden (the commands, their kinds and the shapes of their arguments and answers),
/// a real named pipe of a name of its own with a stock MCP client, ids and never the selection of the user, every change of an agent a labeled undo step of the user, and no run of an agent
/// while the user is busy.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentBridgeTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    private static readonly string s_goldenFolder = System.IO.Path.Combine(Golden.RepositoryRoot, "Tests", "WadTool.Tests", "Agent", "Goldens");

    // The commands that the list must never hold: the interactive ones that open a window or a file dialog, the ones that change what the user set up, and undo and redo.
    // The files of the user are reached only through the agent commands (wad.new, wad.open, wad.save, mesh.export, texture.export), which take full paths and refuse to drop unsaved work.
    private static readonly string[] s_withheld =
    [
        WadToolCommandIds.FileNew, WadToolCommandIds.FileOpenDestination, WadToolCommandIds.FileOpenSource, WadToolCommandIds.FileSave, WadToolCommandIds.FileSaveAs,
        WadToolCommandIds.FileClearRecent, WadToolCommandIds.FileExit, WadToolCommandIds.ReferenceLoad, WadToolCommandIds.ReferenceUnload,
        WadToolCommandIds.ObjectNewMoveable, WadToolCommandIds.ObjectNewStatic, WadToolCommandIds.ObjectNewSpriteSequence, WadToolCommandIds.ObjectEdit, WadToolCommandIds.ObjectEditSkeleton,
        WadToolCommandIds.ObjectEditProperties, WadToolCommandIds.ObjectChangeSlot, WadToolCommandIds.ObjectDelete, WadToolCommandIds.ObjectCopyFromSource,
        WadToolCommandIds.ObjectCopyFromSourceToSlot, WadToolCommandIds.ToolsAnimatedTextures, WadToolCommandIds.ToolsMeshEditor, WadToolCommandIds.ToolsItemProperties,
        WadToolCommandIds.ToolsConvertToTombEngine, WadToolCommandIds.ToolsOptions, WadToolCommandIds.HelpAbout, UndoCommandSet.UndoCommandId, UndoCommandSet.RedoCommandId
    ];

    [TestMethod]
    public void TheListOfTheCommandsOfAnAgentIsPinned_WithTheKindsAndTheShapesOfTheirArgumentsAndAnswers()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var text = new StringBuilder();

            foreach (string id in WadToolAgentRules.CommandIds)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id + " is a command of the catalog.");
                Assert.AreNotEqual(CommandKind.Interactive, descriptor.Kind, id + " is not Interactive: an agent cannot answer a dialog.");

                _ = text.Append("id: ").AppendLine(id)
                    .Append("kind: ").AppendLine(descriptor.Kind.ToString())
                    .Append("arguments: ").AppendLine(descriptor.ParameterSchema.ToString())
                    .Append("answer: ").AppendLine(descriptor.ResultSchema?.ToString() ?? "(none)")
                    .AppendLine();
            }

            Golden.Verify(s_goldenFolder, "AgentCommands", text.ToString());
        });
    }

    [TestMethod]
    public void NoInteractiveCommandAndNoCommandThatTouchesTheUsersFilesOrUndoIsInTheList()
    {
        foreach (string id in s_withheld)
            Assert.IsFalse(WadToolAgentRules.CommandIds.Contains(id), id + " is out of reach.");

        var rule = WadToolAgentRules.Create();

        Assert.AreEqual(WadToolAgentRules.CommandIds.Count, rule.CommandIds.Count);
        Assert.IsTrue(WadToolAgentRules.CommandIds.All(id => rule.CommandIds.Contains(id)));
    }

    [TestMethod]
    public void EveryCommandThatIsNotInTheListIsRefusedToTheRule()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var rule = WadToolAgentRules.Create();

            foreach (var descriptor in host.Host.Catalog.Descriptors)
                Assert.AreEqual(WadToolAgentRules.CommandIds.Contains(descriptor.Id), rule.Allows(descriptor), descriptor.Id);
        });
    }

    [TestMethod]
    public void TheAnswersOfTheCommandsAreStable()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var text = new StringBuilder();
            var wad = WadFixture.Create();

            host.Tool.DestinationWad = wad;

            var everything = new ObjectIdsArguments(
            [
                new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37), new(WadObjectIdArgument.Moveable, 39),
                new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 6)
            ]);

            Record(host, text, WadToolCommandIds.WadInfo, new WadAreaArguments());
            Record(host, text, WadToolCommandIds.WadInfo, new WadAreaArguments("source"));
            Record(host, text, WadToolCommandIds.ObjectsList, new WadAreaArguments());
            Record(host, text, WadToolCommandIds.LightingToVertexColors, everything);
            Record(host, text, WadToolCommandIds.LightingToNormals, everything);
            Record(host, text, WadToolCommandIds.UvToUvMapped, everything);
            Record(host, text, WadToolCommandIds.UvToTiled, everything);
            Record(host, text, WadToolCommandIds.TexturesConsolidate, everything);
            Record(host, text, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Static, 6), new(WadObjectIdArgument.Static, 60)));
            Record(host, text, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37)]));
            Record(host, text, WadToolCommandIds.ObjectsList, new WadAreaArguments("destination"));

            Golden.Verify(s_goldenFolder, "AgentAnswers", text.ToString());
        });
    }

    [TestMethod]
    public void WithTheSwitchOffNothingListens_AndTheBridgeIsOffByDefault()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The switch is off by default.");
            Assert.IsFalse(System.IO.File.Exists(host.AgentSettingsFile), "Starting the bridge writes no settings.");
            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "No pipe is listening.");
            Assert.AreEqual(0, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void TheSwitchOfAnEarlierVersionMovesIntoTheAgentSettingsOfTheSuiteOnce()
    {
        StaUiThread.Run(() =>
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-earlier-" + Guid.NewGuid().ToString("N"));
            string settingsFile = System.IO.Path.Combine(folder, "WadToolSettings.json");
            string agentFile = System.IO.Path.Combine(folder, "AgentSettings.json");

            System.IO.Directory.CreateDirectory(folder);

            try
            {
                System.IO.File.WriteAllText(settingsFile, """{ "agentBridgeEnabled": true }""");

                using (var host = new WadToolTestHost(new WadToolSettingsSession(WadToolSettingsStore.Open(settingsFile, static () => new WadToolSettings())), agentSettingsFile: agentFile))
                {
                    Assert.IsTrue(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The switch of the earlier version is on in the suite file.");
                    Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).AutoMode, "Auto mode starts off.");
                }

                // The user turns the bridge off in the suite file; the earlier file that still says on does not turn it on again.
                using (var store = new SuiteAgentSettingsStore(agentFile))
                {
                    store.Load();
                    _ = store.Update(AgentTools.WadToolId, static current => current with { Enabled = false });
                }

                using (var host = new WadToolTestHost(new WadToolSettingsSession(WadToolSettingsStore.Open(settingsFile, static () => new WadToolSettings())), agentSettingsFile: agentFile))
                    Assert.IsFalse(host.AgentSettings.Get(AgentTools.WadToolId).Enabled, "The earlier settings move in once.");
            }
            finally
            {
                System.IO.Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void TheSwitchAloneStartsAndStopsTheBridgeAtOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();
            SetAgentEnabled(host, true);

            Assert.IsTrue(controller.Bridge.IsRunning, "Turning it on in Options starts it, without a restart.");
            Assert.IsTrue(PipeAcceptsConnections(host.PipeName));

            SetAgentEnabled(host, false);

            Assert.IsFalse(controller.Bridge.IsRunning, "Turning it off stops serving at once.");

            Pump(controller.Bridge.StopAsync());

            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "The switch alone closed the pipe.");
        });
    }

    [TestMethod]
    public void ANameInUseIsShownOnlyForTheStartThatTheUserAskedForInOptions()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(agentEnabled: true);
            using var second = new WadToolTestHost(agentBridgeName: first.AgentBridgeName, agentEnabled: true);
            var running = first.Provider.GetRequiredService<AgentToolController>();
            var blocked = second.Provider.GetRequiredService<AgentToolController>();
            var request = second.Provider.GetRequiredService<AgentBridgeUserRequest>();

            running.Start();
            blocked.Start();
            Settle(blocked);

            Assert.IsTrue(running.Bridge.IsRunning);
            Assert.IsFalse(blocked.Bridge.IsRunning, "The name is in use by the other instance.");
            Assert.AreEqual(0, second.Messages.Errors.Count, "At startup the failure is logged, not shown.");

            // Another write of the settings does not try again: of WadTool, or of the agents of another tool.
            second.Session.Store.Update(settings => settings with { ColorThemeId = "darkui.light" });
            _ = second.AgentSettings.Update(AgentTools.SoundToolId, static current => current with { Enabled = true });
            Settle(blocked);

            Assert.AreEqual(0, second.Messages.Errors.Count);

            // A change of the value that the user did not ask for in this window (another tool or window wrote it) shows nothing.
            SetAgentEnabled(second, false);
            SetAgentEnabled(second, true);
            Settle(blocked);

            Assert.AreEqual(0, second.Messages.Errors.Count);

            using (request.Begin())
                SetAgentEnabled(second, false);

            using (request.Begin())
                SetAgentEnabled(second, true);

            Settle(blocked);

            Assert.AreEqual(1, second.Messages.Errors.Count, "The start that the user asked for failed, and the user is told once.");

            SetAgentEnabled(first, false);
            Pump(running.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void TheRelayRunsOnlyForTheFirstArgument()
    {
        Assert.IsFalse(WadToolAgentRelay.TryRun([]));
        Assert.IsFalse(WadToolAgentRelay.TryRun(["file.wad2", AgentBridgeOptions.DefaultRelayArgument]), "A later argument never starts the relay.");
        Assert.IsFalse(WadToolAgentRelay.TryRun(["file.wad2"]));
    }

    [TestMethod]
    public void AnAgentReachesTheListedCommandsOnly_WithIdsAndNeverTheSelection_AndItsStepsAreLabeledAndUndoable()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();
            var wad = WadFixture.Create();

            host.Tool.DestinationWad = wad;
            host.Tool.ToggleUnsavedChanges(false);

            // The user has selected other objects than the ones that the agent names.
            host.Tool.SetSelectedObjects(WadArea.Destination, [new WadMoveableId(35)]);
            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            string before = WadTextDump.Dump(wad);

            Pump(Task.Run(() => RunAgentAsync(host)));

            Assert.IsTrue(host.Tool.HasUnsavedChanges);
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "The change of the agent is one undo step, and the refused runs left none.");
            StringAssert.StartsWith(host.History.NextUndoDescription, "Agent: ", "The step says that an agent made it.");

            // The user takes it back with the undo of the menu, and does it again.
            string after = WadTextDump.Dump(wad);

            Assert.AreNotEqual(before, after);
            Assert.AreEqual(CommandRunOutcome.Completed, host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.UndoCommandId)).GetAwaiter().GetResult().Outcome);
            Assert.AreEqual(before, WadTextDump.Dump(wad));
            Assert.AreEqual(CommandRunOutcome.Completed, host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.RedoCommandId)).GetAwaiter().GetResult().Outcome);
            Assert.AreEqual(after, WadTextDump.Dump(wad));

            // A step of the user has no label.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Assert.IsFalse((host.History.NextUndoDescription ?? string.Empty).StartsWith("Agent:", StringComparison.Ordinal));

            SetAgentEnabled(host, false);
            Pump(controller.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void AnAgentRunIsRefusedWhileTheUserRunsACommandOfTheirOwn_AndWorksAfterwards()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var wad = WadFixture.Create();
            var gate = host.Provider.GetRequiredService<WadToolAgentGate>();
            var agent = host.Host.CreateRunner(gate.Begin);
            var arguments = new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]);
            CommandRunResult? during = null;

            host.Tool.DestinationWad = wad;
            host.Tool.ToggleUnsavedChanges(false);

            // The user has an editor open (the fake dialog of the mesh editor): the agent asks for a removal meanwhile.
            host.Dialogs.OnShowMeshEditor = () =>
                during = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, arguments)).GetAwaiter().GetResult();

            WadToolCommandTests.Run(host, WadToolCommandIds.ToolsMeshEditor);

            Assert.IsNotNull(during);
            Assert.AreEqual(CommandRunOutcome.Failed, during.Outcome);
            // The runner of the Toolkit puts its own words before the message of the gate; the whole text is pinned, because it is what the agent reads.
            Assert.AreEqual(
                "The undo step could not start: WadTool is busy with a command, a dialog or an editor of the user. Nothing was changed: try again when it has ended.",
                during.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "Nothing was changed.");
            Assert.IsFalse(host.History.CanUndo);

            // The editor is closed: the same run works, and it is labeled as the run of an agent.
            var after = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, arguments)).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, after.Outcome, after.Message);
            Assert.IsFalse(wad.Statics.ContainsKey(new WadStaticId(5)));
            StringAssert.StartsWith(host.History.NextUndoDescription, "Agent: ");
        });
    }

    private static void Record<TArguments>(WadToolTestHost host, StringBuilder text, string id, TArguments arguments)
    {
        var result = host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();

        _ = text.Append("run: ").AppendLine(id)
            .Append("outcome: ").AppendLine(result.Outcome.ToString())
            .Append("answer: ").AppendLine(result.Value?.GetRawText() ?? "(none)")
            .AppendLine();
    }

    private static async Task RunAgentAsync(WadToolTestHost host)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        var token = timeout.Token;

        await using var connection = await AgentConnection.ConnectAsync(host.PipeName, token);
        var client = connection.Client;

        string listing = TextOf(await CallAsync(client, "list_commands", token: token));

        foreach (string id in WadToolAgentRules.CommandIds)
            StringAssert.Contains(listing, id);

        foreach (string id in s_withheld)
            Assert.IsFalse(listing.Contains("\"" + id + "\"", StringComparison.Ordinal), id + " is not offered.");

        // A command that is not on the list is refused as if it did not exist, whether it is interactive, writes a file or undoes.
        foreach (string id in new[] { WadToolCommandIds.FileSave, WadToolCommandIds.ObjectNewMoveable, WadToolCommandIds.ReferenceUnload, UndoCommandSet.UndoCommandId })
            StringAssert.StartsWith(TextOf(await CallAsync(client, "run_command", "{\"id\":\"" + id + "\"}", token)), "NotFound", id);

        // Without ids the run is invalid: the selection of the user is not a fallback, and nothing changed.
        var withoutIds = await CallAsync(client, "run_command", """{"id":"lighting.toNormals"}""", token);

        Assert.IsTrue(withoutIds.IsError ?? false, TextOf(withoutIds));
        StringAssert.StartsWith(TextOf(withoutIds), "InvalidArguments", "The run is invalid, and the selection is not a fallback.");
        Assert.AreEqual(WadMeshLightingType.VertexColors, host.Tool.DestinationWad.Statics[new WadStaticId(5)].Mesh.LightingType, "The static that the user has selected was not touched.");

        // With ids it acts on the objects that it names, and on those alone.
        var named = await CallAsync(client, "run_command", """{"id":"lighting.toVertexColors","arguments":{"ids":[{"kind":"static","typeId":6}]}}""", token);

        Assert.IsFalse(named.IsError ?? false, TextOf(named));
        Assert.AreEqual(WadMeshLightingType.VertexColors, host.Tool.DestinationWad.Statics[new WadStaticId(6)].Mesh.LightingType);
        Assert.AreEqual(1, host.Prompt.Requests.Count(request => request.CommandId == WadToolCommandIds.LightingToVertexColors), "The user is asked before the first run of the command.");

        string objects = TextOf(await CallAsync(client, "query_command", """{"id":"objects.list"}""", token));

        StringAssert.Contains(objects, "static");
    }

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the client works on the pool. A task that does not end in time fails the test.
    private static void Pump(Task task)
    {
        Task timed = task.WaitAsync(s_timeout);
        var frame = new DispatcherFrame();

        _ = timed.ContinueWith(
            static (_, state) =>
            {
                if (state is DispatcherFrame waiting)
                    waiting.Continue = false;
            },
            frame,
            TaskScheduler.Default);

        if (!timed.IsCompleted)
            Dispatcher.PushFrame(frame);

        timed.GetAwaiter().GetResult();
    }

    private static void SetAgentEnabled(WadToolTestHost host, bool enabled)
        => _ = host.AgentSettings.Update(AgentTools.WadToolId, current => current with { Enabled = enabled });

    private static void Settle(AgentToolController controller)
    {
        Pump(controller.WhenIdle);
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        Pump(controller.WhenIdle);
    }

    internal static bool PipeAcceptsConnections(string pipeName)
    {
        try
        {
            using NamedPipeClientStream pipe = UserPipeOperations.CreateClient(pipeName);

            pipe.Connect(300);

            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson = "{}", CancellationToken token = default)
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

        return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments }, token);
    }

    private static string TextOf(CallToolResult result)
        => ((TextContentBlock)result.Content[0]).Text;

    private sealed class AgentConnection : IAsyncDisposable
    {
        private readonly NamedPipeClientStream _pipe;

        private AgentConnection(McpClient client, NamedPipeClientStream pipe)
        {
            Client = client;
            _pipe = pipe;
        }

        public McpClient Client { get; }

        public static async Task<AgentConnection> ConnectAsync(string pipeName, CancellationToken token)
        {
            NamedPipeClientStream pipe = UserPipeOperations.CreateClient(pipeName);

            await pipe.ConnectAsync(5000, token);

            return new AgentConnection(await McpClient.CreateAsync(new StreamClientTransport(pipe, pipe), cancellationToken: token), pipe);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _pipe.DisposeAsync();
        }
    }
}
