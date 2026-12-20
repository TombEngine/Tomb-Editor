using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using Nickelony.Toolkit.Undo.Commands;
using SoundTool.Agent;
using SoundTool.Commands;
using System.Text.Json;
using System.Windows.Threading;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace SoundTool.Tests.Agent;

/// <summary>
/// SoundTool end to end, as an agent reaches it: the composition of SoundTool serves its bridge on a named pipe and lists it beside the agent settings file of the suite, and a stock
/// MCP client goes through the relay of SoundTool. The agent lists the commands, reads the catalog and creates a sound; the user takes the step back with Undo (an agent of SoundTool
/// cannot undo), and the agent reads the catalog as it was.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolAgentEndToEndTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    [TestMethod]
    public void AnAgentThroughTheRelay_ListsTheCommands_ReadsTheCatalog_CreatesASound_AndTheUndoOfTheUserTakesItBack()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(agentEnabled: true);
            var controller = host.Provider.GetRequiredService<AgentToolController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge serves.");

            Pump(Task.Run(() => RunAgentAsync(host)));

            var history = host.Provider.GetRequiredService<UndoHistory>();

            Assert.AreEqual(0, host.ViewModel.Sounds.Count, "The undo of the user took the sound of the agent back.");
            Assert.AreEqual(0, host.Prompt.Requests.Count, "Auto runs the query and the creation without asking.");
            Assert.AreEqual(1, history.RedoDescriptions.Count, "The user can do the step of the agent again.");

            Pump(controller.StopAsync());
        });
    }

    private static async Task RunAgentAsync(SoundToolTestHost host)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        CancellationToken token = timeout.Token;

        await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.SoundTool, host.AgentSettingsFile, token);

        // In Auto the agent sees exactly the commands of the rule, and not the undo and redo of the user.
        IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

        CollectionAssert.AreEquivalent(SoundToolAgentRules.Create(host.Host).CommandIds.ToArray(), commands.Select(static command => command.Id).ToArray());
        Assert.AreEqual("query", commands.Single(static command => command.Id == SoundToolCommandIds.CatalogList).Kind);
        Assert.AreEqual("action", commands.Single(static command => command.Id == SoundToolCommandIds.SoundCreate).Kind);
        StringAssert.StartsWith((await agent.RunAsync(UndoCommandSet.UndoCommandId, "{}", token)).Text, "NotFound");

        CollectionAssert.AreEqual(Array.Empty<int>(), await ReadSoundIdsAsync(agent, token));

        AgentAnswer created = await agent.RunAsync(SoundToolCommandIds.SoundCreate, """{"id":12,"name":"BY_AGENT"}""", token);

        Assert.AreEqual("BY_AGENT", created.Json().GetProperty("name").GetString(), "The edit answers the sound it made.");
        CollectionAssert.AreEqual(new[] { 12 }, await ReadSoundIdsAsync(agent, token));

        // The user undoes the step of the agent from the menu.
        CommandRunResult undone = await host.Host.RunAsync(new CommandRunRequest(UndoCommandSet.UndoCommandId), token);

        Assert.AreEqual(CommandRunOutcome.Completed, undone.Outcome, undone.Message);
        CollectionAssert.AreEqual(Array.Empty<int>(), await ReadSoundIdsAsync(agent, token), "The agent reads the catalog without the sound again.");
    }

    // The ids of the sounds of the catalog, as catalog.list answers them.
    private static async Task<int[]> ReadSoundIdsAsync(AgentRelayClient agent, CancellationToken token)
    {
        JsonElement catalog = (await agent.QueryAsync(SoundToolCommandIds.CatalogList, "{}", token)).Json();

        return [.. catalog.GetProperty("sounds").EnumerateArray().Select(static sound => sound.GetProperty("id").GetInt32())];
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
