using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo.Commands;
using System.Text.Json;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using WadTool.Agent;
using WadTool.Commands;

namespace WadTool.Tests.Agent;

/// <summary>
/// WadTool end to end, as an agent reaches it: the composition of WadTool serves its bridge on a named pipe and lists it beside the agent settings file of the suite, and a stock MCP
/// client goes through the relay of WadTool. The agent lists the commands, reads the objects of the destination wad and moves a static to another slot; the user takes the step back
/// with Undo (an agent of WadTool cannot undo), and the agent reads the objects as they were.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentEndToEndTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    [TestMethod]
    public void AnAgentThroughTheRelay_ListsTheCommands_ReadsTheObjects_MovesAStatic_AndTheUndoOfTheUserTakesItBack()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();
            Wad2 wad = WadFixture.Create();

            host.Tool.DestinationWad = wad;
            host.Tool.ToggleUnsavedChanges(false);
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge serves.");

            string before = WadTextDump.Dump(wad);

            Pump(Task.Run(() => RunAgentAsync(host)));

            Assert.AreEqual(before, WadTextDump.Dump(wad), "The undo of the user took the step of the agent back.");
            Assert.AreEqual(0, host.Prompt.Requests.Count, "Auto runs the queries and the move without asking.");
            Assert.AreEqual(1, host.History.RedoDescriptions.Count, "The user can do the step of the agent again.");

            Pump(controller.StopAsync());
        });
    }

    private static async Task RunAgentAsync(WadToolTestHost host)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        CancellationToken token = timeout.Token;

        await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.WadTool, host.AgentSettingsFile, token);

        // In Auto the agent sees exactly the commands of the list, and not the undo and redo of the user.
        IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

        CollectionAssert.AreEquivalent(WadToolAgentRules.CommandIds.ToArray(), commands.Select(static command => command.Id).ToArray());
        Assert.AreEqual("query", commands.Single(static command => command.Id == WadToolCommandIds.ObjectsList).Kind);
        Assert.AreEqual("action", commands.Single(static command => command.Id == WadToolCommandIds.ObjectAssignId).Kind);
        StringAssert.StartsWith((await agent.RunAsync(UndoCommandSet.UndoCommandId, "{}", token)).Text, "NotFound");

        CollectionAssert.Contains(await ReadStaticSlotsAsync(agent, token), 6u);

        AgentAnswer moved = await agent.RunAsync(WadToolCommandIds.ObjectAssignId, """{"from":{"kind":"static","typeId":6},"to":{"kind":"static","typeId":60}}""", token);

        Assert.AreEqual(60u, moved.Json().GetProperty("id").GetProperty("typeId").GetUInt32(), "The edit answers the object at its new slot.");
        CollectionAssert.AreEqual(new[] { 5u, 60u }, await ReadStaticSlotsAsync(agent, token));
        StringAssert.StartsWith(host.History.NextUndoDescription, "Agent: ", "The step says that an agent made it.");

        // The user undoes the step of the agent from the menu.
        CommandRunResult undone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.UndoCommandId), token);

        Assert.AreEqual(CommandRunOutcome.Completed, undone.Outcome, undone.Message);
        CollectionAssert.AreEqual(new[] { 5u, 6u }, await ReadStaticSlotsAsync(agent, token), "The agent reads the static at its old slot again.");
    }

    // The slots of the statics of the destination wad, as objects.list answers them.
    private static async Task<uint[]> ReadStaticSlotsAsync(AgentRelayClient agent, CancellationToken token)
    {
        JsonElement objects = (await agent.QueryAsync(WadToolCommandIds.ObjectsList, "{}", token)).Json().GetProperty("objects");

        return
        [
            .. objects.EnumerateArray()
                .Select(static entry => entry.GetProperty("id"))
                .Where(static id => id.GetProperty("kind").GetString() == WadObjectIdArgument.Static)
                .Select(static id => id.GetProperty("typeId").GetUInt32())
        ];
    }

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the agent works on the pool. A task that does not end in time fails the test.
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
}
