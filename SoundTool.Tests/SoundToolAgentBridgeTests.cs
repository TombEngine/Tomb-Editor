#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using Nickelony.Toolkit.UserPipes;
using SoundTool.Agent;
using SoundTool.Commands;
using SoundTool.Settings;
using System;
using System.IO.Pipes;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Workbench.AgentBridge;

namespace SoundTool.Tests;

/// <summary>
/// The agent bridge of SoundTool over a real named pipe of a name of its own and a stock MCP client, as an agent connects through the relay: off until the setting says so,
/// the commands of the kinds Query and Action in reach and the Interactive ones out of it, and every change of an agent an undo step.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolAgentBridgeTests
{
    // The prefix that the library gives the pipe of the bridge, which that package keeps internal.
    private const string PipePrefix = "nmcp";

    [TestMethod]
    public void TheRuleAllowsTheQueriesAndTheActionsButNotTheInteractiveCommandsOrTheClipboard()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            var rule = SoundToolAgentRules.Create(host.Host);

            foreach (string id in new[] { SoundToolCommandIds.CatalogList, SoundToolCommandIds.SoundCreate, SoundToolCommandIds.SoundSelect, SoundToolCommandIds.SoundIncludeAll,
                SoundToolCommandIds.SampleDelete, UndoCommandSet.UndoCommandId, UndoCommandSet.RedoCommandId })
            {
                Assert.IsTrue(rule.CommandIds.Contains(id), id + " is in reach of an agent.");
            }

            foreach (string id in new[] { SoundToolCommandIds.FileOpen, SoundToolCommandIds.FileSave, SoundToolCommandIds.SoundAdd, SoundToolCommandIds.SoundDelete, SoundToolCommandIds.SfxUnpack,
                SoundToolCommandIds.SoundCopy, SoundToolCommandIds.SoundPaste })
            {
                Assert.IsFalse(rule.CommandIds.Contains(id), id + " is out of reach.");
            }

            foreach (string id in rule.CommandIds)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreNotEqual(CommandKind.Interactive, descriptor.Kind, id);
            }
        });
    }

    [TestMethod]
    public void WithTheSettingOffNothingListens_AndTheRelayStartedByAnAgentFindsNobody()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var controller = host.Provider.GetRequiredService<SoundToolAgentController>();

            controller.Start();

            Assert.IsFalse(host.Settings.Current.AgentBridgeEnabled, "The bridge is off by default.");
            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "No pipe is listening.");
            Assert.AreEqual(0, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void TheSettingStartsAndStopsTheBridgeAtOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var controller = host.Provider.GetRequiredService<SoundToolAgentController>();

            controller.Start();
            host.Settings.Update(settings => settings with { AgentBridgeEnabled = true });

            Assert.IsTrue(controller.Bridge.IsRunning, "Turning it on in Options starts it, without a restart.");
            Assert.AreEqual(host.PipeName, UserPipeOperations.PipeName(PipePrefix, controller.Bridge.Name!));

            host.Settings.Update(settings => settings with { AgentBridgeEnabled = false });
            Pump(controller.StopAsync());

            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(PipeAcceptsConnections(host.PipeName));
        });
    }

    [TestMethod]
    public void AnAgentSeesTheQueriesAndTheActions_NotTheInteractiveCommands_AndItsChangeIsAnUndoStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(new SoundToolSettings { AgentBridgeEnabled = true });
            var controller = host.Provider.GetRequiredService<SoundToolAgentController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            Pump(Task.Run(() => RunAgentAsync(host)));

            var history = host.Provider.GetRequiredService<UndoHistory>();

            Assert.AreEqual(1, host.ViewModel.Sounds.Count, "The agent created the sound.");
            Assert.AreEqual(1, history.UndoDescriptions.Count, "The change of the agent is one undo step.");

            Pump(controller.StopAsync());
        });
    }

    private static async Task RunAgentAsync(SoundToolTestHost host)
    {
        await using var connection = await AgentConnection.ConnectAsync(host.PipeName);
        var client = connection.Client;

        string listing = TextOf(await CallAsync(client, "list_commands"));

        StringAssert.Contains(listing, SoundToolCommandIds.CatalogList);
        StringAssert.Contains(listing, SoundToolCommandIds.SoundCreate);
        StringAssert.Contains(listing, UndoCommandSet.UndoCommandId);
        Assert.IsFalse(listing.Contains(SoundToolCommandIds.FileOpen, StringComparison.Ordinal), "An Interactive command is not offered.");
        Assert.IsFalse(listing.Contains(SoundToolCommandIds.SoundAdd, StringComparison.Ordinal));

        string refused = TextOf(await CallAsync(client, "run_command", """{"id":"file.open"}"""));

        StringAssert.StartsWith(refused, "NotFound");

        var created = await CallAsync(client, "run_command", """{"id":"sound.create","arguments":{"id":12,"name":"BY_AGENT"}}""");

        Assert.IsFalse(created.IsError ?? false, TextOf(created));
        StringAssert.Contains(TextOf(created), "BY_AGENT");
        Assert.AreEqual(1, host.Prompt.Requests.Count(request => request.CommandId == SoundToolCommandIds.SoundCreate), "The user is asked before the first run.");

        string catalog = TextOf(await CallAsync(client, "query_command", """{"id":"catalog.list"}"""));

        StringAssert.Contains(catalog, "BY_AGENT");

        // The undo of the user takes the agent's change back.
        var undone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.UndoCommandId));

        Assert.AreEqual(CommandRunOutcome.Completed, undone.Outcome);
        Assert.AreEqual(0, host.ViewModel.Sounds.Count);

        var redone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.RedoCommandId));

        Assert.AreEqual(CommandRunOutcome.Completed, redone.Outcome);
        Assert.AreEqual(1, host.ViewModel.Sounds.Count);
    }

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the client works on the pool.
    private static void Pump(Task task)
    {
        var frame = new DispatcherFrame();

        _ = task.ContinueWith(static (_, state) => ((DispatcherFrame)state!).Continue = false, frame, TaskScheduler.Default);

        if (!task.IsCompleted)
            Dispatcher.PushFrame(frame);

        task.GetAwaiter().GetResult();
    }

    private static bool PipeAcceptsConnections(string pipeName)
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

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson = "{}")
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

        return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments });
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

        public static async Task<AgentConnection> ConnectAsync(string pipeName)
        {
            NamedPipeClientStream pipe = UserPipeOperations.CreateClient(pipeName);

            await pipe.ConnectAsync(5000);

            return new AgentConnection(await McpClient.CreateAsync(new StreamClientTransport(pipe, pipe)), pipe);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            await _pipe.DisposeAsync();
        }
    }
}
