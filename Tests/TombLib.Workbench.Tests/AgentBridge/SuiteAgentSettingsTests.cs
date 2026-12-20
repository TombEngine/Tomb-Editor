using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The agent settings of the suite: one file that every tool and window shares, read fresh where a call of an agent depends on it (anything that is not a clear "on" is off), merged
/// on write so one tool never takes back the choice of another, and filled once from the settings of earlier versions. The recommended commands and the setup of the agents too.
/// </summary>
[TestClass]
public class SuiteAgentSettingsTests
{
    private string _folder = string.Empty;

    private string FilePath => Path.Combine(_folder, "AgentSettings.json");

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void EveryToolIsOffByDefault_AndReadingTheFileWritesNothing()
    {
        using var store = Open();

        foreach (AgentTool tool in AgentTools.All)
        {
            Assert.IsFalse(store.Get(tool.Id).Enabled, tool.Id);
            Assert.IsFalse(store.Get(tool.Id).AutoMode, tool.Id);
            Assert.AreEqual(AgentSwitchState.Off, store.ReadSwitch(tool.Id), "A missing file says off, clearly.");
        }

        Assert.IsFalse(File.Exists(FilePath));
    }

    [TestMethod]
    public void TheSwitchIsReadFresh_AndOnlyAClearOnIsOn()
    {
        using var store = Open();

        Assert.IsTrue(store.Update(AgentTools.WadToolId, static current => current with { Enabled = true }).IsSaved);
        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.WadToolId));
        Assert.AreEqual(AgentSwitchState.Off, store.ReadSwitch(AgentTools.SoundToolId), "Another tool is off.");

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.WadToolId), "A file in use is no answer.");

        string written = File.ReadAllText(FilePath);

        File.WriteAllText(FilePath, "{ not json");
        Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.WadToolId), "A damaged file is no answer.");

        File.WriteAllText(FilePath, "{\"version\": 999, \"tools\": { \"wadtool\": { \"enabled\": true } } }");
        Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.WadToolId), "A file of a newer version is not read.");

        File.WriteAllText(FilePath, written);
        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.WadToolId));
        Assert.IsTrue(store.Get(AgentTools.WadToolId).Enabled, "The fresh reads changed nothing in the store.");
    }

    [TestMethod]
    public void TheSwitchOfAToolIsAllowedOnlyWhenThisProcessAndTheFileBothSayOn_AndAutoModeLikewise()
    {
        using var store = Open();
        using var other = Open();
        var wadTool = new AgentToolSwitch(store, AgentTools.WadTool);

        Assert.IsFalse(wadTool.IsAllowed(), "Off by default.");

        _ = store.Update(AgentTools.WadToolId, static current => current with { Enabled = true, AutoMode = true });

        Assert.IsTrue(wadTool.IsAllowed());
        Assert.IsTrue(wadTool.IsAutoMode());

        // Another process turned auto mode off and this one has not read it yet: the file wins.
        _ = other.Update(AgentTools.WadToolId, static current => current with { AutoMode = false });

        Assert.IsTrue(store.Get(AgentTools.WadToolId).AutoMode, "This process has not heard of it.");
        Assert.IsFalse(wadTool.IsAutoMode(), "The file says no auto mode.");
        Assert.IsTrue(wadTool.IsAllowed());

        // Another process turned the switch off: no call goes through.
        _ = other.Update(AgentTools.WadToolId, static current => current with { Enabled = false });

        Assert.IsFalse(wadTool.IsAllowed());
        Assert.IsFalse(wadTool.IsAutoMode());

        // This process says off and the file says on: off.
        _ = store.Update(AgentTools.WadToolId, static current => current with { Enabled = false });
        _ = other.Update(AgentTools.WadToolId, static current => current with { Enabled = true });

        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.WadToolId));
        Assert.IsFalse(store.Get(AgentTools.WadToolId).Enabled, "This process has not read the file again.");
        Assert.IsFalse(wadTool.IsAllowed());
    }

    [TestMethod]
    public void AWriteKeepsTheChoicesOfTheOtherToolsAndWhatALaterVersionWrote()
    {
        using var first = Open();
        using var second = Open();

        _ = first.Update(AgentTools.WadToolId, static current => current with { Enabled = true });
        _ = second.Update(AgentTools.SoundToolId, static current => current with { Enabled = true, AutoMode = true });

        // A later version added something that this one does not know.
        JsonObject root = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();

        root["futureSetting"] = "kept";
        root["tools"]!["wadtool"]!["futureChoice"] = 7;
        File.WriteAllText(FilePath, root.ToJsonString());

        first.Reload();
        _ = first.Update(AgentTools.TombIdeId, static current => current with { Enabled = true });

        using var fresh = Open();

        Assert.IsTrue(fresh.Get(AgentTools.WadToolId).Enabled);
        Assert.IsTrue(fresh.Get(AgentTools.SoundToolId).AutoMode, "The write of the first store did not take back the choice of the second.");
        Assert.IsTrue(fresh.Get(AgentTools.TombIdeId).Enabled);

        JsonObject after = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();

        Assert.AreEqual("kept", after["futureSetting"]?.GetValue<string>(), "A property of a later version survives the write.");
        Assert.AreEqual(7, after["tools"]?["wadtool"]?["futureChoice"]?.GetValue<int>());
    }

    [TestMethod]
    public void AFileThatCannotBeReadRefusesTheWrite_AndIsNotReplaced()
    {
        File.WriteAllText(FilePath, "{ not json");

        using var store = Open();

        Assert.IsNotNull(store.RejectionReason);

        AgentSettingsWriteResult result = store.Update(AgentTools.WadToolId, static current => current with { Enabled = true });

        Assert.IsFalse(result.IsSaved);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason), "The user is told why.");
        Assert.AreEqual("{ not json", File.ReadAllText(FilePath), "The hand edit survives until the user fixes it.");
        Assert.IsFalse(store.Get(AgentTools.WadToolId).Enabled, "Nothing changed in this process.");
    }

    [TestMethod]
    public void TheSettingsOfAnEarlierVersionMoveInOnce_AndOnlyWhenSomethingWasOn()
    {
        using var store = Open();
        int reads = 0;

        Assert.IsTrue(store.MoveInEarlierSettings(AgentTools.WadToolId, () =>
        {
            reads++;

            return AgentToolSettings.Off;
        }).IsSaved);
        Assert.IsFalse(File.Exists(FilePath), "Earlier settings that are all off write no file.");

        Assert.IsTrue(store.MoveInEarlierSettings(AgentTools.WadToolId, () =>
        {
            reads++;

            return AgentToolSettings.Off with { Enabled = true };
        }).IsSaved);
        Assert.IsTrue(store.Get(AgentTools.WadToolId).Enabled);
        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.WadToolId));

        // The user turns it off; the earlier settings, which still say on, do not move in again.
        _ = store.Update(AgentTools.WadToolId, static current => current with { Enabled = false });

        using var next = Open();

        Assert.IsTrue(next.MoveInEarlierSettings(AgentTools.WadToolId, () =>
        {
            reads++;

            return AgentToolSettings.Off with { Enabled = true };
        }).IsSaved);
        Assert.IsFalse(next.Get(AgentTools.WadToolId).Enabled);
        Assert.AreEqual(2, reads, "The earlier settings are not even read once the file names the tool.");
    }

    [TestMethod]
    public void TheChangedEventFollowsTheValues_AndNotEveryRead()
    {
        using var store = Open();
        int changes = 0;

        store.Changed += (_, _) => changes++;

        _ = store.Update(AgentTools.WadToolId, static current => current with { Enabled = true });
        Assert.AreEqual(1, changes);

        store.Reload();
        store.ReloadIfReadable();
        Assert.AreEqual(1, changes, "A read that finds the same values raises nothing.");

        using (var other = Open())
            _ = other.Update(AgentTools.WadToolId, static current => current with { AutoMode = true });

        store.ReloadIfReadable();
        Assert.AreEqual(2, changes);
        Assert.IsTrue(store.Get(AgentTools.WadToolId).AutoMode);

        // A file that is in use for a moment changes nothing: the tools are not turned off until the next read.
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            store.ReloadIfReadable();

        Assert.AreEqual(2, changes);
        Assert.IsTrue(store.Get(AgentTools.WadToolId).Enabled);
    }

    [TestMethod]
    public void TheRecommendedCommandsAreTheQueriesAndTheActionsThatDoNotWriteFiles_AndAChoiceKeepsOnlyWhatDiffers()
    {
        CommandDescriptor[] catalog =
        [
            CommandDescriptor.Create<string>("doc.read", CommandKind.Query, static (_, _) => Task.FromResult("text")).WithTitle("Read"),
            Action("edit.insert"),
            Action("file.save"),
            CommandDescriptor.CreateWithoutResult("palette.show", CommandKind.Interactive, static (_, _) => Task.CompletedTask).WithTitle("Palette")
        ];

        AgentPermissionSet permissions = AgentPermissionSet.FromCatalog(catalog, ["doc.read", "edit.insert", "file.save", "palette.show", "missing.command"], ["file.save", "doc.read"]);

        CollectionAssert.AreEqual(new[] { "doc.read", "edit.insert", "file.save" }, permissions.Permissions.Select(static permission => permission.CommandId).ToArray(), "An interactive or missing command is never listed.");
        Assert.IsTrue(permissions.Find("doc.read")!.IsRecommended, "A query is always recommended: it only reads.");
        Assert.IsTrue(permissions.Find("edit.insert")!.IsRecommended);
        Assert.IsFalse(permissions.Find("file.save")!.IsRecommended, "A command that writes a file starts off.");

        AgentToolSettings settings = AgentToolSettings.Off with { Enabled = true };

        CollectionAssert.AreEquivalent(new[] { "doc.read", "edit.insert" }, permissions.CreateRule(settings).CommandIds.ToArray());

        settings = settings.WithCommand(permissions.Find("file.save")!, allowed: true).WithCommand(permissions.Find("edit.insert")!, allowed: false);

        CollectionAssert.AreEquivalent(new[] { "doc.read", "file.save" }, permissions.CreateRule(settings).CommandIds.ToArray());
        Assert.AreEqual(2, settings.CommandChoices.Count);

        settings = settings.WithCommand(permissions.Find("edit.insert")!, allowed: true);

        Assert.AreEqual(1, settings.CommandChoices.Count, "A choice that equals the recommendation is not kept, so a later recommendation applies.");
        Assert.AreEqual(0, settings.WithRecommendedCommands().CommandChoices.Count);
    }

    [TestMethod]
    public void TheSetupOfTheAgentsNamesEveryAvailableToolWithTheRelayArgument_AsValidJson()
    {
        string folder = @"C:\Program Files\Tomb Editor";
        string text = AgentSuiteSetup.Create(folder, AgentTools.All);

        foreach (AgentTool tool in AgentTools.All)
        {
            if (tool.IsAvailable)
                StringAssert.Contains(text, Path.Combine(folder, tool.ExecutableName).Replace("\\", "\\\\", StringComparison.Ordinal), tool.Id + " is in the JSON, escaped.");
            else
                Assert.IsFalse(text.Contains("[mcp_servers." + tool.Id + "]", StringComparison.Ordinal), tool.Id + " cannot serve yet and is left out.");
        }

        string[] sections = text.Split("# ", StringSplitOptions.RemoveEmptyEntries);
        string mcpJson = sections[0][(sections[0].IndexOf('\n') + 1)..];
        using JsonDocument document = JsonDocument.Parse(mcpJson);

        JsonElement servers = document.RootElement.GetProperty("mcpServers");

        Assert.AreEqual(AgentTools.All.Count(static tool => tool.IsAvailable), servers.EnumerateObject().Count());
        Assert.AreEqual(AgentBridgeOptions.DefaultRelayArgument, servers.GetProperty(AgentTools.WadToolId).GetProperty("args")[0].GetString());
        StringAssert.Contains(text, "claude mcp add " + AgentTools.WadToolId + " -- \"", "A path with spaces is quoted on the command line.");
    }

    private SuiteAgentSettingsStore Open()
    {
        var store = new SuiteAgentSettingsStore(FilePath);

        store.Load();

        return store;
    }

    private static CommandDescriptor Action(string id)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle(id);
}
