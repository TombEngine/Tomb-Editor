using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Undo;
using TombLib.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombEditor.Tests.Agent;

/// <summary>
/// Tomb Editor end to end, as an agent reaches it: the composition of the editor serves its bridge on a named pipe and lists it beside the agent settings file of the suite, and a
/// stock MCP client goes through the relay of Tomb Editor. The agent lists the commands, reads a room, renames it, takes the step back with <c>agent.undo</c> and reads the room again.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentEndToEndTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-agent-e2e-" + Guid.NewGuid().ToString("N"))).FullName;

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void AnAgentThroughTheRelay_ListsTheCommands_ReadsARoom_RenamesIt_AndTakesTheRenameBackWithAgentUndo()
    {
        StaUiThread.Run(() =>
        {
            string agentSettingsFile = Path.Combine(_folder, "AgentSettings.json");

            SwitchOn(agentSettingsFile);

            using var editor = UndoTestSupport.CreateEditor();
            var prompt = new RecordingPrompt();
            using ServiceProvider provider = Compose(editor, prompt, agentSettingsFile);
            var controller = provider.GetRequiredService<AgentToolController>();

            // What the startup of the main window does, without the window.
            _ = provider.GetRequiredService<TombEditorAgentSessionBackup>();
            provider.GetRequiredService<TombEditorAgentSession>().Attach();
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge serves.");

            string name = editor.Level.Rooms[0].Name;

            Pump(Task.Run(() => RunAgentAsync(agentSettingsFile, name)));

            Assert.AreEqual(name, editor.Level.Rooms[0].Name, "The undo of the agent took the rename back.");
            Assert.AreEqual(0, prompt.Requests.Count, "Auto runs the queries, the rename and the undo of the agent's own step without asking.");

            var history = editor.UndoManager.Bridge.History;

            Assert.AreEqual(0, history.UndoDescriptions.Count);
            CollectionAssert.AreEqual(new[] { AgentRunOrigin.AgentAuthor }, history.RedoAuthors.ToArray(), "The user can do the step of the agent again.");

            Pump(controller.StopAsync());
        });
    }

    private static async Task RunAgentAsync(string agentSettingsFile, string name)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        CancellationToken token = timeout.Token;

        await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.TombEditor, agentSettingsFile, token);

        // The relay found the one window of Tomb Editor and connected to it by itself.
        JsonElement instances = (await agent.CallAsync("list_instances", "{}", token)).Json();

        Assert.AreEqual(1, instances.GetProperty("instances").GetArrayLength());
        Assert.AreEqual(instances.GetProperty("selected").GetString(), instances.GetProperty("instances")[0].GetProperty("instance").GetString());

        // In Auto the agent sees exactly the commands of the list, the queries as queries, and not the undo and redo of any step, which only Full control reaches.
        IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

        CollectionAssert.AreEquivalent(TombEditorAgentRules.CommandIds.ToArray(), commands.Select(static command => command.Id).ToArray());
        Assert.AreEqual("query", commands.Single(static command => command.Id == RoomCommandIds.Get).Kind);
        Assert.AreEqual("action", commands.Single(static command => command.Id == RoomCommandIds.Rename).Kind);
        StringAssert.StartsWith((await agent.RunAsync(TombEditorUndoContributor.UndoId, "{}", token)).Text, "NotFound");

        Assert.AreEqual(name, await ReadRoomNameAsync(agent, token));

        AgentAnswer renamed = await agent.RunAsync(RoomCommandIds.Rename, """{"room":0,"name":"Agent hall"}""", token);

        Assert.AreEqual(0, renamed.Json().GetProperty("room").GetInt32(), "The edit answers the room it changed.");
        Assert.AreEqual("Agent hall", await ReadRoomNameAsync(agent, token));

        JsonElement undone = (await agent.RunAsync(TombEditorUndoContributor.AgentUndoId, """{"steps":1}""", token)).Json();

        Assert.AreEqual(1, undone.GetProperty("undone").GetArrayLength());
        StringAssert.StartsWith(undone.GetProperty("undone")[0].GetString(), "Agent: ", "The step is named as the step of an agent.");
        Assert.AreEqual(0, undone.GetProperty("agentStepsLeft").GetInt32());
        Assert.AreEqual(name, await ReadRoomNameAsync(agent, token), "The room has its name again.");
    }

    private static async Task<string?> ReadRoomNameAsync(AgentRelayClient agent, CancellationToken token)
        => (await agent.QueryAsync(RoomCommandIds.Get, """{"room":0}""", token)).Json().GetProperty("room").GetProperty("name").GetString();

    // The container of the editor as the program builds it, with the agent settings of the test, a prompt that records its questions and no file of the user.
    private ServiceProvider Compose(Editor editor, RecordingPrompt prompt, string agentSettingsFile)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddSingleton<IAgentApprovalPrompt>(prompt);
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddTombEditor(
            () => editor,
            keyBindingsFile: Path.Combine(_folder, "KeyBindings.json"),
            paletteRecentsFile: Path.Combine(_folder, "PaletteRecents.json"),
            agentSettingsFile: agentSettingsFile);

        return services.BuildServiceProvider();
    }

    // The user has turned the switch of Tomb Editor on, which puts it in Auto.
    private static void SwitchOn(string agentSettingsFile)
    {
        using var store = new SuiteAgentSettingsStore(agentSettingsFile);

        store.Load();
        Assert.IsTrue(store.Update(AgentTools.TombEditorId, static current => current with { Enabled = true }).IsSaved);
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

    private sealed class RecordingPrompt : IAgentApprovalPrompt
    {
        public List<AgentApprovalRequest> Requests { get; } = [];

        public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
        {
            lock (Requests)
                Requests.Add(request);

            return Task.FromResult(AgentApprovalDecision.Deny);
        }
    }
}
