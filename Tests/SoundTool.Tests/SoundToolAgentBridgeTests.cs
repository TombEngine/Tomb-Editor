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
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace SoundTool.Tests;

/// <summary>
/// The agent bridge of SoundTool over a real named pipe of a name of its own and a stock MCP client, as an agent connects through the relay: off until the switch of SoundTool in the
/// agent settings of the suite says so, the commands of the kinds Query and Action in reach and the Interactive ones (and Undo, Redo, Copy and Paste) out of it, and every change of an
/// agent an undo step of the user.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolAgentBridgeTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void TheRuleAllowsTheQueriesAndTheActionsButNotTheInteractiveCommandsTheClipboardOrTheUndo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            var rule = SoundToolAgentRules.Create(host.Host);

            foreach (string id in new[] { SoundToolCommandIds.CatalogList, SoundToolCommandIds.SoundCreate, SoundToolCommandIds.SoundSelect, SoundToolCommandIds.SoundIncludeAll,
                SoundToolCommandIds.SampleDelete, SoundToolCommandIds.SoundGet, SoundToolCommandIds.SoundEdit, SoundToolCommandIds.SoundSetSamples, SoundToolCommandIds.SoundAssignId,
                SoundToolCommandIds.SoundRemove, SoundToolCommandIds.SoundSetIncluded, SoundToolCommandIds.CatalogNew, SoundToolCommandIds.CatalogOpen, SoundToolCommandIds.CatalogSave,
                SoundToolCommandIds.CatalogSaveAs, SoundToolCommandIds.ReferenceOpen, SoundToolCommandIds.SfxBuild, SoundToolCommandIds.SfxExtract, SoundToolCommandIds.SampleAddFiles })
            {
                Assert.IsTrue(rule.CommandIds.Contains(id), id + " is in reach of an agent.");
            }

            foreach (string id in new[] { SoundToolCommandIds.FileOpen, SoundToolCommandIds.FileSave, SoundToolCommandIds.SoundAdd, SoundToolCommandIds.SoundDelete, SoundToolCommandIds.SfxUnpack, SoundToolCommandIds.SampleBrowse,
                SoundToolCommandIds.SoundCopy, SoundToolCommandIds.SoundPaste, UndoCommandSet.UndoCommandId, UndoCommandSet.RedoCommandId })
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
    public void WithTheSwitchOffNothingListens_AndTheRelayStartedByAnAgentFindsNobody()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsFalse(host.AgentSettings.Get(AgentTools.SoundToolId).Enabled, "The bridge is off by default.");
            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "No pipe is listening.");
            Assert.AreEqual(0, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void TheSwitchAloneStartsAndStopsTheBridgeAtOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();
            host.SetAgentEnabled(true);

            Assert.IsTrue(controller.Bridge.IsRunning, "Turning it on in Options starts it, without a restart.");
            Assert.IsTrue(PipeAcceptsConnections(host.PipeName));

            host.SetAgentEnabled(false);

            Assert.IsFalse(controller.Bridge.IsRunning, "Turning it off stops serving at once.");

            Pump(controller.Bridge.StopAsync());

            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "The switch alone closed the pipe.");
        });
    }

    [TestMethod]
    public void OffAndOnAgainQuicklyStartsCleanly_WithoutAMessage()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            host.SetAgentEnabled(false);
            host.SetAgentEnabled(true);
            Settle(controller);

            Assert.IsTrue(controller.Bridge.IsRunning, "The start waited for the stop and then succeeded.");
            Assert.IsTrue(PipeAcceptsConnections(host.PipeName));
            Assert.AreEqual(0, host.Messages.Calls, "No refusal reached the user.");

            host.SetAgentEnabled(false);
            Pump(controller.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void ANameInUseIsShownOnlyForTheStartThatTheUserAskedForInOptions()
    {
        StaUiThread.Run(() =>
        {
            using var first = new SoundToolTestHost(agentEnabled: true);
            using var second = new SoundToolTestHost(agentBridgeName: first.AgentBridgeName, agentEnabled: true);
            var running = first.Provider.GetRequiredService<AgentToolController>();
            var blocked = second.Provider.GetRequiredService<AgentToolController>();
            var request = second.Provider.GetRequiredService<AgentBridgeUserRequest>();

            running.Start();
            blocked.Start();
            Settle(blocked);

            Assert.IsTrue(running.Bridge.IsRunning);
            Assert.IsFalse(blocked.Bridge.IsRunning, "The name is in use by the other instance.");
            Assert.AreEqual(0, second.Messages.Calls, "At startup the failure is logged, not shown.");

            // Every other write of the settings (a file that was opened, the mode, the switch of another tool) must not try again.
            for (int index = 0; index < 3; index++)
            {
                second.Settings.Update(settings => settings with { LastCatalogPath = "file" + index });
                _ = second.AgentSettings.Update(AgentTools.SoundToolId, current => current with { Mode = index % 2 == 0 ? AgentMode.FullControl : AgentMode.Auto });
                _ = second.AgentSettings.Update(AgentTools.WadToolId, current => current with { Enabled = index % 2 == 0 });
            }

            Settle(blocked);

            Assert.AreEqual(0, second.Messages.Calls, "Unrelated writes cause no start and no box.");

            // Another tool turned the bridge off and on in the shared file: it is a change of the value, but not the user's request in this window.
            second.SetAgentEnabled(false);
            second.SetAgentEnabled(true);
            Settle(blocked);

            Assert.AreEqual(0, second.Messages.Calls, "A change that did not come from Options shows no box.");

            // The user turns it off and on again in this window: that start is asked for, so the failure is shown once.
            using (request.Begin())
                second.SetAgentEnabled(false);

            using (request.Begin())
                second.SetAgentEnabled(true);

            Settle(blocked);

            Assert.AreEqual(1, second.Messages.Errors.Count);

            first.SetAgentEnabled(false);
            Pump(running.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void AChangeThatArrivesWhileTheBoxIsShownKeepsTheStepsInOrder()
    {
        StaUiThread.Run(() =>
        {
            using var first = new SoundToolTestHost(agentEnabled: true);
            using var second = new SoundToolTestHost(agentBridgeName: first.AgentBridgeName);
            var running = first.Provider.GetRequiredService<AgentToolController>();
            var blocked = second.Provider.GetRequiredService<AgentToolController>();
            var request = second.Provider.GetRequiredService<AgentBridgeUserRequest>();

            running.Start();
            blocked.Start();

            // While the box of the failed start is open the user turns the bridge off again, as a message that arrives in the loop of the box would.
            second.Messages.OnError = () => second.SetAgentEnabled(false);

            using (request.Begin())
                second.SetAgentEnabled(true);

            Settle(blocked);

            Assert.AreEqual(1, second.Messages.Errors.Count);
            Assert.IsFalse(second.AgentSettings.Get(AgentTools.SoundToolId).Enabled);
            Assert.IsFalse(blocked.Bridge.IsRunning);
            Assert.IsTrue(blocked.WhenIdle.IsCompleted, "Every step is covered by WhenIdle.");

            first.SetAgentEnabled(false);
            Pump(running.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void AShutdownThatComesWhileAStopIsInFlightLeavesThePipeClosed()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            host.SetAgentEnabled(false);
            host.SetAgentEnabled(true);

            // The start waits behind the stop; the shutdown comes before the start has its turn.
            Pump(controller.StopAsync());

            Assert.IsFalse(controller.Bridge.IsRunning);
            Assert.IsFalse(PipeAcceptsConnections(host.PipeName), "The queued start did not run after the shutdown.");
        });
    }

    [TestMethod]
    public void AnAgentSeesTheQueriesAndTheActions_NotTheInteractiveCommandsOrTheUndo_AndItsChangeIsAnUndoStepOfTheUser()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            Pump(Task.Run(() => RunAgentAsync(host)));

            var history = host.Provider.GetRequiredService<UndoHistory>();

            Assert.AreEqual(1, host.ViewModel.Sounds.Count, "The agent created the sound.");
            Assert.AreEqual(1, history.UndoDescriptions.Count, "The change of the agent is one undo step.");

            host.SetAgentEnabled(false);
            Pump(controller.Bridge.StopAsync());
        });
    }

    [TestMethod]
    public void ABatchOfAnAgentIsOneUndoStep_AndAPreviewLeavesNothing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();
            Pump(Task.Run(() => RunBatchesAsync(host)));

            var history = host.Provider.GetRequiredService<UndoHistory>();

            Assert.AreEqual(2, host.ViewModel.Sounds.Count, "The kept batch created both sounds, and the preview none.");
            Assert.AreEqual(1, history.UndoDescriptions.Count, "The batch is one undo step.");
            Assert.AreEqual("Two sounds", history.NextUndoDescription);
            Assert.IsFalse(history.CanRedo, "The preview left no step to redo.");

            host.SetAgentEnabled(false);
            Pump(controller.Bridge.StopAsync());
        });
    }

    private static async Task RunBatchesAsync(SoundToolTestHost host)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        var token = timeout.Token;

        await using var connection = await AgentConnection.ConnectAsync(host.PipeName, token);
        var client = connection.Client;

        var kept = await CallAsync(
            client,
            "run_batch",
            """{"title":"Two sounds","commands":[{"id":"sound.create","arguments":{"id":12,"name":"FIRST"}},{"id":"sound.create","arguments":{"id":13,"name":"SECOND"}}]}""",
            token);

        Assert.IsFalse(kept.IsError ?? false, TextOf(kept));

        var preview = await CallAsync(
            client,
            "run_batch",
            """{"preview":true,"commands":[{"id":"sound.create","arguments":{"id":14,"name":"TRIED"}},{"id":"catalog.list"}]}""",
            token);

        Assert.IsFalse(preview.IsError ?? false, TextOf(preview));
        StringAssert.Contains(TextOf(preview), "TRIED", "The query of the preview reads the sound that the preview created.");
        Assert.AreEqual(0, host.Prompt.Requests.Count, "Auto runs the edits that the user can undo without asking, in a batch as well.");
    }

    private static async Task RunAgentAsync(SoundToolTestHost host)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        var token = timeout.Token;

        await using var connection = await AgentConnection.ConnectAsync(host.PipeName, token);
        var client = connection.Client;

        string listing = TextOf(await CallAsync(client, "list_commands", token: token));

        StringAssert.Contains(listing, SoundToolCommandIds.CatalogList);
        StringAssert.Contains(listing, SoundToolCommandIds.SoundCreate);
        Assert.IsFalse(listing.Contains(SoundToolCommandIds.FileOpen, StringComparison.Ordinal), "An Interactive command is not offered.");
        Assert.IsFalse(listing.Contains(SoundToolCommandIds.SoundAdd, StringComparison.Ordinal));
        Assert.IsFalse(listing.Contains(UndoCommandSet.UndoCommandId, StringComparison.Ordinal), "An agent cannot undo the steps of the user.");
        Assert.IsFalse(listing.Contains(UndoCommandSet.RedoCommandId, StringComparison.Ordinal));

        StringAssert.StartsWith(TextOf(await CallAsync(client, "run_command", """{"id":"file.open"}""", token)), "NotFound");
        StringAssert.StartsWith(TextOf(await CallAsync(client, "run_command", """{"id":"edit.undo"}""", token)), "NotFound");

        var created = await CallAsync(client, "run_command", """{"id":"sound.create","arguments":{"id":12,"name":"BY_AGENT"}}""", token);

        Assert.IsFalse(created.IsError ?? false, TextOf(created));
        StringAssert.Contains(TextOf(created), "BY_AGENT");
        Assert.AreEqual(0, host.Prompt.Requests.Count, "The switch was just turned on, so the mode is Auto, which runs an edit that the user can undo without asking.");

        // Auto asks about a change that Undo cannot take back. The user refuses, and nothing runs.
        host.Prompt.Decision = AgentApprovalDecision.Deny;

        var cleared = await CallAsync(client, "run_command", """{"id":"file.clearRecent"}""", token);

        StringAssert.StartsWith(TextOf(cleared), "Refused");
        Assert.AreEqual(1, host.Prompt.Requests.Count(request => request.CommandId == SoundToolCommandIds.FileClearRecent), "Auto asks before clearing the recent files.");

        string catalog = TextOf(await CallAsync(client, "query_command", """{"id":"catalog.list"}""", token));

        StringAssert.Contains(catalog, "BY_AGENT");

        // The undo of the user takes the agent's change back.
        var undone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.UndoCommandId), token);

        Assert.AreEqual(CommandRunOutcome.Completed, undone.Outcome);
        Assert.AreEqual(0, host.ViewModel.Sounds.Count);

        var redone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.RedoCommandId), token);

        Assert.AreEqual(CommandRunOutcome.Completed, redone.Outcome);
        Assert.AreEqual(1, host.ViewModel.Sounds.Count);
    }

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the client works on the pool. A task that does not end in time fails the test.
    private static void Pump(Task task)
    {
        Task timed = task.WaitAsync(s_timeout);
        var frame = new DispatcherFrame();

        _ = timed.ContinueWith(static (_, state) => ((DispatcherFrame)state!).Continue = false, frame, TaskScheduler.Default);

        if (!timed.IsCompleted)
            Dispatcher.PushFrame(frame);

        timed.GetAwaiter().GetResult();
    }

    // Waits for the steps of a controller, then lets the messages that it posted (the box of a failed start) run.
    private static void Settle(AgentToolController controller)
    {
        Pump(controller.WhenIdle);
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        Pump(controller.WhenIdle);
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
