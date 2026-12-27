using System.IO;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json.Nodes;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;

namespace TombLib.Workbench.Tests.AgentBridge.Instances;

/// <summary>
/// The relay of a tool end to end: real bridges on pipes of their own enter themselves in a list, and an agent that speaks MCP to the relay lists the running tools, picks one and
/// runs commands in the window it picked.
/// </summary>
[TestClass]
public class AgentInstanceRelayTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Path.Combine(Path.GetTempPath(), "agent-relay-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task WithOneWindowOfTheTool_TheRelayConnectsByItself_AndServesTheToolsOfTheBridgeAndItsOwn()
    {
        var registry = new AgentInstanceRegistry(_folder);

        await using AgentBridgeTestKit projects = StartBridge(registry, AgentTools.TombIdeProjectsId, "/projects/cellar");
        await using RelayRig relay = RelayRig.Start(AgentTools.TombIdeProjects, registry);

        JsonObject initialized = await relay.InitializeAsync();

        Assert.IsTrue(initialized["capabilities"]?["tools"]?["listChanged"]?.GetValue<bool>() is true, "The tools change with the window, and the agent is told so.");
        StringAssert.Contains(initialized["instructions"]?.GetValue<string>() ?? string.Empty, RelayTools.List, "The instructions of the bridge come with the note of the relay.");

        string[] tools = await relay.ListToolNamesAsync();

        CollectionAssert.IsSubsetOf(new[] { "list_commands", "query_command", RelayTools.List, RelayTools.Select }, tools);

        JsonObject answer = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        Assert.IsFalse(IsError(answer), TextOf(answer));
        StringAssert.Contains(TextOf(answer), "the text");
        Assert.AreEqual(1, projects.RunsOf("doc.read"));

        Assert.AreEqual(0, await relay.EndAsync(), "An agent that closes its input ends the relay.");
    }

    [TestMethod]
    public async Task WithTwoWindowsOfTheTool_TheAgentListsTheToolsOfTheSuite_AndRunsInTheWindowItPicked()
    {
        var registry = new AgentInstanceRegistry(_folder);

        await using AgentBridgeTestKit cellar = StartBridge(registry, AgentTools.TombIdeProjectsId, "/projects/cellar");
        await using AgentBridgeTestKit attic = StartBridge(registry, AgentTools.TombIdeProjectsId, "/projects/attic");
        await using AgentBridgeTestKit editor = StartBridge(registry, AgentTools.TombEditorId, "/levels/attic.prj2");
        await using RelayRig relay = RelayRig.Start(AgentTools.TombIdeProjects, registry);

        _ = await relay.InitializeAsync();

        CollectionAssert.AreEquivalent(new[] { RelayTools.List, RelayTools.Select }, await relay.ListToolNamesAsync(), "No window is picked yet.");

        JsonObject unpicked = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        Assert.IsTrue(IsError(unpicked));
        StringAssert.StartsWith(TextOf(unpicked), "NoInstance:");

        JsonObject list = JsonNode.Parse(TextOf(await relay.CallAsync(RelayTools.List, new JsonObject())))!.AsObject();
        JsonArray instances = list["instances"]!.AsArray();

        Assert.AreEqual(3, instances.Count, "Every running tool of the suite is listed.");
        Assert.AreEqual("Tomb Editor", instances[0]?["toolName"]?.GetValue<string>(), "The tools come in the order of the Agents page.");
        Assert.IsTrue(instances[0]?["selectable"]?.GetValue<bool>() is false, "The relay of the projects cannot reach Tomb Editor.");
        Assert.AreEqual(Environment.ProcessId, instances[1]?["processId"]?.GetValue<int>());

        JsonObject refused = await relay.CallAsync(RelayTools.Select, new JsonObject { ["instance"] = editor.Name });

        StringAssert.StartsWith(TextOf(refused), "Refused:");

        JsonObject picked = await relay.CallAsync(RelayTools.Select, new JsonObject { ["instance"] = attic.Name });

        Assert.IsFalse(IsError(picked), TextOf(picked));
        Assert.AreEqual("/projects/attic", JsonNode.Parse(TextOf(picked))?["document"]?.GetValue<string>());
        Assert.IsTrue(relay.Notifications.Contains("notifications/tools/list_changed"), "The agent reads the tools of the window it picked.");

        _ = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        Assert.AreEqual(1, attic.RunsOf("doc.read"));
        Assert.AreEqual(0, cellar.RunsOf("doc.read"));

        _ = await relay.CallAsync(RelayTools.Select, new JsonObject { ["instance"] = cellar.Name });
        _ = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        Assert.AreEqual(1, cellar.RunsOf("doc.read"), "A second pick moves the calls to the other window.");
        Assert.AreEqual(1, attic.RunsOf("doc.read"));
    }

    [TestMethod]
    public async Task WhenThePickedWindowStopsServing_TheAgentIsTold_AndTheRelayReachesItAgainOnlyWhenTheAgentAsks()
    {
        var registry = new AgentInstanceRegistry(_folder);

        await using AgentBridgeTestKit projects = StartBridge(registry, AgentTools.TombIdeProjectsId, null);
        await using RelayRig relay = RelayRig.Start(AgentTools.TombIdeProjects, registry);

        _ = await relay.InitializeAsync();
        _ = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        relay.Notifications.Clear();
        await projects.Host.StopAsync();
        await relay.WaitForNotificationAsync("notifications/tools/list_changed");

        Assert.AreEqual(AgentBridgeStartOutcome.Started, projects.Host.Start().Outcome);

        JsonObject afterStop = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        StringAssert.StartsWith(TextOf(afterStop), "NoInstance:", "The user stopped the agents: the relay does not go back by itself.");
        StringAssert.Contains(TextOf(afterStop), "\"instance\": \"" + projects.Name + "\"", "The answer names the only window that runs, so the agent needs no list.");

        _ = await relay.CallAsync(RelayTools.Select, new JsonObject { ["instance"] = projects.Name });

        Assert.IsFalse(IsError(await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" })));
        Assert.AreEqual(2, projects.RunsOf("doc.read"));
    }

    [TestMethod]
    public async Task WhenTheOnlyWindowStartsAfterTheHandshake_TheRelayConnectsByItself_AndTheNextCallBringsItsInstructionsOnce()
    {
        const string BridgeInstructions = "Sizes are in clicks of 256 units.";

        var registry = new AgentInstanceRegistry(_folder);

        await using RelayRig relay = RelayRig.Start(AgentTools.TombIdeProjects, registry);

        JsonObject initialized = await relay.InitializeAsync();

        StringAssert.Contains(initialized["instructions"]?.GetValue<string>() ?? string.Empty, "No TombIDE projects is selected now.");

        await using AgentBridgeTestKit projects = StartBridge(registry, AgentTools.TombIdeProjectsId, null, BridgeInstructions);

        CollectionAssert.Contains(await relay.ListToolNamesAsync(), "query_command", "The relay connected by itself to the window that started.");
        Assert.IsTrue(relay.Notifications.Contains("notifications/tools/list_changed"), "The agent reads the tools of the window that started.");

        JsonObject first = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });
        JsonArray content = first["content"]!.AsArray();

        Assert.IsFalse(IsError(first), TextOf(first));
        StringAssert.Contains(TextOf(first), "the text", "The answer of the command stays first.");
        Assert.AreEqual(2, content.Count);
        StringAssert.Contains(content[1]?["text"]?.GetValue<string>() ?? string.Empty, BridgeInstructions, "The agent got no instructions of the window at its handshake.");

        JsonObject second = await relay.CallAsync("query_command", new JsonObject { ["id"] = "doc.read" });

        Assert.AreEqual(1, second["content"]!.AsArray().Count, "The instructions come once.");

        JsonObject selected = JsonNode.Parse(TextOf(await relay.CallAsync(RelayTools.Select, new JsonObject { ["instance"] = projects.Name })))!.AsObject();

        Assert.IsNull(selected["instructions"], "Picking the same window again does not repeat instructions the agent has read.");
        Assert.AreEqual(2, projects.RunsOf("doc.read"));
    }

    private static AgentBridgeTestKit StartBridge(AgentInstanceRegistry registry, string toolId, string? document, string? instructions = null)
    {
        var kit = new AgentBridgeTestKit(options: new AgentBridgeOptions { Listing = new AgentInstanceListing(registry, toolId), Instructions = instructions });

        kit.Host.Document = document;

        Assert.AreEqual(AgentBridgeStartOutcome.Started, kit.Host.Start().Outcome);

        return kit;
    }

    private static string TextOf(JsonObject toolResult)
        => toolResult["content"]?[0]?["text"]?.GetValue<string>() ?? string.Empty;

    private static bool IsError(JsonObject toolResult)
        => toolResult["isError"]?.GetValue<bool>() is true;

    // The names of the relay's tools, as an agent sees them.
    private static class RelayTools
    {
        public const string List = "list_instances";
        public const string Select = "select_instance";
    }

    // An agent over in-memory streams: it writes JSON-RPC lines to the relay and reads the answers, keeping the notifications apart.
    private sealed class RelayRig : IAsyncDisposable
    {
        private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

        private readonly Pipe _toRelay = new();
        private readonly Pipe _fromRelay = new();
        private readonly StreamReader _reader;
        private readonly Stream _writer;
        private readonly CancellationTokenSource _stop = new();
        private int _lastId;

        private RelayRig(AgentTool tool, AgentInstanceRegistry registry)
        {
            _reader = new StreamReader(_fromRelay.Reader.AsStream(), Encoding.UTF8);
            _writer = _toRelay.Writer.AsStream();

            AgentInstanceRelay relay = AgentInstanceRelay.Create(tool, registry, TextWriter.Null);

            Running = Task.Run(() => relay.RunAsync(_toRelay.Reader.AsStream(), _fromRelay.Writer.AsStream(), _stop.Token));
        }

        public Task<int> Running { get; }

        public List<string> Notifications { get; } = [];

        public static RelayRig Start(AgentTool tool, AgentInstanceRegistry registry)
            => new(tool, registry);

        public async Task<JsonObject> InitializeAsync()
        {
            var parameters = new JsonObject
            {
                ["protocolVersion"] = "2025-06-18",
                ["capabilities"] = new JsonObject(),
                ["clientInfo"] = new JsonObject { ["name"] = "test-agent", ["version"] = "1.0.0" }
            };

            JsonObject result = await RequestAsync("initialize", parameters);

            await WriteAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" });

            return result;
        }

        public async Task<string[]> ListToolNamesAsync()
        {
            JsonObject result = await RequestAsync("tools/list", new JsonObject());

            return [.. result["tools"]!.AsArray().Select(static tool => tool?["name"]?.GetValue<string>() ?? string.Empty)];
        }

        public Task<JsonObject> CallAsync(string tool, JsonObject arguments)
            => RequestAsync("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments });

        public async Task WaitForNotificationAsync(string method)
        {
            using var timeout = new CancellationTokenSource(s_timeout);

            while (!Notifications.Contains(method))
                _ = await ReadAsync(timeout.Token);
        }

        public async Task<int> EndAsync()
        {
            await _toRelay.Writer.CompleteAsync();

            return await Running.WaitAsync(s_timeout);
        }

        public async ValueTask DisposeAsync()
        {
            await _toRelay.Writer.CompleteAsync();
            await _stop.CancelAsync();

            try
            {
                _ = await Running.WaitAsync(s_timeout);
            }
            catch (OperationCanceledException)
            {
                // The relay was stopped while it waited for the agent.
            }
        }

        private async Task<JsonObject> RequestAsync(string method, JsonObject parameters)
        {
            int id = Interlocked.Increment(ref _lastId);

            await WriteAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });

            using var timeout = new CancellationTokenSource(s_timeout);

            while (true)
            {
                JsonObject message = await ReadAsync(timeout.Token);

                if (message["id"] is not JsonValue answered || !answered.TryGetValue(out int answeredId) || answeredId != id)
                    continue;

                return message["result"] as JsonObject ?? throw new AssertFailedException(method + " failed: " + message.ToJsonString());
            }
        }

        // Reads the next answer, and keeps each notification on the way.
        private async Task<JsonObject> ReadAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                string line = await _reader.ReadLineAsync(cancellationToken) ?? throw new AssertFailedException("The relay closed its output.");
                JsonObject message = JsonNode.Parse(line)!.AsObject();

                if (message["id"] is null && message["method"]?.GetValue<string>() is { } notification)
                {
                    Notifications.Add(notification);

                    if (notification.StartsWith("notifications/tools", StringComparison.Ordinal))
                        return message;

                    continue;
                }

                return message;
            }
        }

        private async Task WriteAsync(JsonObject message)
        {
            await _writer.WriteAsync(Encoding.UTF8.GetBytes(message.ToJsonString() + "\n"));
            await _writer.FlushAsync();
        }
    }
}
