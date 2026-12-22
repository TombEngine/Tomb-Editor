using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelSetup;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Undo;
using TombLib.LevelData.IO;
using TombLib.Services;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Agent;

/// <summary>
/// Tomb Editor end to end, as an agent reaches it: the composition of the editor, started as the main window starts it (<see cref="TombEditorAgentStartup.StartBridge"/>), serves
/// its bridge on a named pipe and lists it, with its level file, beside the agent settings file of the suite, and a stock MCP client goes through the relay of Tomb Editor. The agent
/// lists the commands, reads a room, renames it, takes the step back with <c>edit.undo-own</c> and reads the room again; a preview that
/// holds a save is refused whole, the level is backed up before the first edit and not before it, and the edit of the game executable asks the user, who refuses it.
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

            using var editor = UndoTestSupport.CreateEditor(out ILevelSessionHost sessions);
            string levelFile = Path.Combine(_folder, "Hall.prj2");

            Prj2Writer.SaveToPrj2(levelFile, editor.Level);
            editor.Level.Settings.LevelFilePath = levelFile;

            var prompt = new RecordingAgentPrompt();
            using ServiceProvider provider = Compose(editor, sessions, prompt, agentSettingsFile);

            // The startup of the main window, without the window.
            AgentToolController controller = TombEditorAgentStartup.StartBridge(provider);

            Assert.IsTrue(controller.Bridge.IsRunning, "The switch is on, so the bridge serves.");

            string name = editor.Level.Rooms[0].Name;

            StaUiThread.Wait(Task.Run(() => RunAgentAsync(agentSettingsFile, levelFile, name)), s_timeout);

            Assert.AreEqual(name, editor.Level.Rooms[0].Name, "The undo of the agent took the rename back.");

            // Auto runs the queries, the rename and the undo of the agent's own step without asking.
            AgentApprovalRequest question = prompt.Requests.Single();

            Assert.AreEqual(LevelSetupCommandIds.Edit, question.CommandId);
            StringAssert.Contains(question.EffectText, "C:\\Elsewhere\\other.exe");

            var history = editor.UndoManager.Bridge.History;

            Assert.AreEqual(0, history.UndoDescriptions.Count);
            CollectionAssert.AreEqual(new[] { AgentRunOrigin.AgentAuthor }, history.RedoAuthors.ToArray(), "The user can do the step of the agent again.");

            Assert.AreEqual(1, Directory.GetFiles(_folder, "Hall.agent-*.backup.prj2").Length, "The session of the agent backed the level up next to its file before the first edit.");

            StaUiThread.Wait(controller.StopAsync(), s_timeout);
        });
    }

    private static async Task RunAgentAsync(string agentSettingsFile, string levelFile, string name)
    {
        using var timeout = new CancellationTokenSource(s_timeout);
        CancellationToken token = timeout.Token;

        await using AgentRelayClient agent = await AgentRelayClient.ConnectAsync(AgentTools.TombEditor, agentSettingsFile, token);

        // The relay found the one window of Tomb Editor and connected to it by itself.
        JsonElement instances = (await agent.CallAsync("list_instances", "{}", token)).Json();

        Assert.AreEqual(1, instances.GetProperty("instances").GetArrayLength());
        Assert.AreEqual(instances.GetProperty("selected").GetString(), instances.GetProperty("instances")[0].GetProperty("instance").GetString());
        Assert.AreEqual(levelFile, instances.GetProperty("instances")[0].GetProperty("document").GetString(), "The entry of the window names its level file.");

        // In Auto the agent sees exactly the commands of the list, the queries as queries, and not the undo and redo of any step, which only Full control reaches.
        IReadOnlyList<ListedCommand> commands = await agent.ListCommandsAsync(token);

        CollectionAssert.AreEquivalent(TombEditorAgentRules.CommandIds.ToArray(), commands.Select(static command => command.Id).ToArray());
        Assert.AreEqual("query", commands.Single(static command => command.Id == RoomCommandIds.Get).Kind);
        Assert.AreEqual("action", commands.Single(static command => command.Id == RoomCommandIds.Rename).Kind);
        StringAssert.StartsWith((await agent.RunAsync(TombEditorUndoContributor.UndoId, "{}", token)).Text, "NotFound");

        Assert.AreEqual(name, await ReadRoomNameAsync(agent, token));

        string folder = Path.GetDirectoryName(levelFile) ?? throw new AssertFailedException("The level file is in a folder.");
        byte[] saved = await File.ReadAllBytesAsync(levelFile, token);

        // A preview that holds a save is refused before the rename in front of the save runs, and without a question.
        AgentAnswer preview = await agent.CallAsync(
            "run_batch",
            """{"preview":true,"commands":[{"id":"rooms.rename","arguments":{"room":0,"name":"Trial hall"}},{"id":"level.save"}]}""",
            token);

        Assert.IsTrue(preview.IsError, preview.Text);
        StringAssert.Contains(preview.Text, "no command ran");
        StringAssert.Contains(preview.Text, "(level.save) cannot be undone");
        CollectionAssert.AreEqual(saved, await File.ReadAllBytesAsync(levelFile, token), "The level file is as it was.");
        Assert.AreEqual(name, await ReadRoomNameAsync(agent, token));
        Assert.AreEqual(0, Directory.GetFiles(folder, "Hall.agent-*").Length, "An agent that connected and changed nothing left no backup.");

        AgentAnswer renamed = await agent.RunAsync(RoomCommandIds.Rename, """{"room":0,"name":"Agent hall"}""", token);

        Assert.AreEqual(0, renamed.Json().GetProperty("room").GetInt32(), "The edit answers the room it changed.");
        Assert.AreEqual("Agent hall", await ReadRoomNameAsync(agent, token));

        JsonElement undone = (await agent.RunAsync(TombEditorUndoContributor.AgentUndoId, """{"steps":1}""", token)).Json();

        Assert.AreEqual(1, undone.GetProperty("undone").GetArrayLength());
        StringAssert.StartsWith(undone.GetProperty("undone")[0].GetString(), "Agent: ", "The step is named as the step of an agent.");
        Assert.AreEqual(0, undone.GetProperty("agentStepsLeft").GetInt32());
        Assert.AreEqual(name, await ReadRoomNameAsync(agent, token), "The room has its name again.");

        // The game executable is the program that level.play starts, so Auto asks about the edit that changes it, and the user refuses.
        StringAssert.StartsWith((await agent.RunAsync(LevelSetupCommandIds.Edit, """{"gameExecutableFilePath":"C:\\Elsewhere\\other.exe"}""", token)).Text, "Refused");
    }

    private static async Task<string?> ReadRoomNameAsync(AgentRelayClient agent, CancellationToken token)
        => (await agent.QueryAsync(RoomCommandIds.Get, """{"room":0}""", token)).Json().GetProperty("room").GetProperty("name").GetString();

    // The container of the editor as the program builds it, with the agent settings of the test, a prompt that records its questions and no file of the user. The language
    // service is what WPFInitializer registers before the program adds the editor. The program and its editor share the host of the level, so the container takes the one of the editor.
    private ServiceProvider Compose(Editor editor, ILevelSessionHost sessions, RecordingAgentPrompt prompt, string agentSettingsFile)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddSingleton<IAgentApprovalPrompt>(prompt);
        services.AddSingleton(sessions);
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddTransient<ILocalizationService, LocalizationService>();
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
}
