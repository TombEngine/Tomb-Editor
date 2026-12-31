using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The agent settings of the suite: one file that every tool and window shares, read fresh where a call of an agent depends on it (anything that is not a clear "on" is off, and
/// anything that is not a clear mode asks), and merged on write so one tool never takes back the choice of another. The modes, what Auto allows and the setup of the agents too.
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
            Assert.AreEqual(AgentMode.Auto, store.Get(tool.Id).Mode, tool.Id + " starts in Auto once its switch is turned on.");
            Assert.AreEqual(AgentSwitchState.Off, store.ReadSwitch(tool.Id), "A missing file says off, clearly.");
        }

        Assert.IsFalse(File.Exists(FilePath));
    }

    [TestMethod]
    public async Task AChangeWhoseFileIsStillInUseWhenItIsNoticed_IsReadOnceTheFileIsFree()
    {
        using var store = Open();
        using var watching = Open();

        Assert.IsTrue(store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true }).IsSaved);

        string on = await File.ReadAllTextAsync(FilePath);

        Assert.IsTrue(store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = false }).IsSaved);
        watching.Reload();
        Assert.IsFalse(watching.Get(AgentTools.TombIdeProjectsId).Enabled);

        var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        watching.Changed += (_, _) => read.TrySetResult();
        watching.StartWatching();

        // The file is written and then held, as a program that checks new files holds it: the notice of the write finds it in use, and no other notice follows.
        using (var file = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await file.WriteAsync(System.Text.Encoding.UTF8.GetBytes(on));
            await file.FlushAsync();
            await Task.Delay(400);
            Assert.IsFalse(read.Task.IsCompleted, "The file cannot be read yet.");
        }

        await read.Task.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.IsTrue(watching.Get(AgentTools.TombIdeProjectsId).Enabled);
    }

    [TestMethod]
    public void TheSwitchIsReadFresh_AndOnlyAClearOnIsOn()
    {
        using var store = Open();

        Assert.IsTrue(store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true }).IsSaved);
        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.TombIdeProjectsId));
        Assert.AreEqual(AgentSwitchState.Off, store.ReadSwitch(AgentTools.TombIdeId), "Another tool is off.");

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.TombIdeProjectsId), "A file in use is no answer.");

        string written = File.ReadAllText(FilePath);

        File.WriteAllText(FilePath, "{ not json");
        Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.TombIdeProjectsId), "A damaged file is no answer.");

        File.WriteAllText(FilePath, "{\"version\": 999, \"tools\": { \"tombide-projects\": { \"enabled\": true } } }");
        Assert.AreEqual(AgentSwitchState.Unreadable, store.ReadSwitch(AgentTools.TombIdeProjectsId), "A file of a newer version is not read.");

        File.WriteAllText(FilePath, written);
        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.TombIdeProjectsId));
        Assert.IsTrue(store.Get(AgentTools.TombIdeProjectsId).Enabled, "The fresh reads changed nothing in the store.");
    }

    [TestMethod]
    public void TheSwitchOfAToolIsAllowedOnlyWhenThisProcessAndTheFileBothSayOn_AndACallRunsWithoutAskingOnlyWhenBothSaySo()
    {
        using var store = Open();
        using var other = Open();
        var projects = new AgentToolSwitch(store, AgentTools.TombIdeProjects, CreatePermissions);
        CommandDescriptor save = Action("file.save");

        Assert.IsFalse(projects.IsAllowed(), "Off by default.");
        Assert.IsFalse(projects.RunsWithoutAsking(save));

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true, Mode = AgentMode.FullControl });

        Assert.IsTrue(projects.IsAllowed());
        Assert.IsTrue(projects.RunsWithoutAsking(save));
        Assert.IsTrue(projects.IsFullControl());

        // Another process went back to Auto, which asks about saving, and this one has not read it yet: the file wins.
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Mode = AgentMode.Auto });

        Assert.AreEqual(AgentMode.FullControl, store.Get(AgentTools.TombIdeProjectsId).Mode, "This process has not heard of it.");
        Assert.IsFalse(projects.RunsWithoutAsking(save), "The file says Auto, which asks about saving.");
        Assert.IsFalse(projects.IsFullControl());
        Assert.IsTrue(projects.IsAllowed());

        // This process says Auto and the file says Full control: the call asks too.
        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Mode = AgentMode.Auto });
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Mode = AgentMode.FullControl });

        Assert.IsFalse(projects.RunsWithoutAsking(save));
        Assert.IsFalse(projects.IsFullControl());

        // Another process turned the switch off: no call goes through.
        store.Reload();
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = false });

        Assert.IsFalse(projects.IsAllowed());
        Assert.IsFalse(projects.RunsWithoutAsking(save));
        Assert.IsFalse(projects.IsFullControl());

        // This process says off and the file says on: off.
        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = false });
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true });

        Assert.AreEqual(AgentSwitchState.On, store.ReadSwitch(AgentTools.TombIdeProjectsId));
        Assert.IsFalse(store.Get(AgentTools.TombIdeProjectsId).Enabled, "This process has not read the file again.");
        Assert.IsFalse(projects.IsAllowed());

        // A file that cannot be read now never runs a call without a question.
        store.Reload();
        Assert.IsTrue(projects.RunsWithoutAsking(save));

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.IsFalse(projects.RunsWithoutAsking(save));
    }

    [TestMethod]
    public void AWriteKeepsTheChoicesOfTheOtherToolsAndWhatALaterVersionWrote()
    {
        // A tool that this version does not have.
        const string OtherTool = "another";

        using var first = Open();
        using var second = Open();

        _ = first.Update(OtherTool, static current => current with { Enabled = true });
        _ = second.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true, Mode = AgentMode.FullControl });

        // A later version added something that this one does not know.
        JsonObject root = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();

        root["futureSetting"] = "kept";
        root["tools"]![OtherTool]!["futureChoice"] = 7;
        File.WriteAllText(FilePath, root.ToJsonString());

        first.Reload();
        _ = first.Update(AgentTools.TombIdeId, static current => current with { Enabled = true });

        using var fresh = Open();

        Assert.IsTrue(fresh.Get(OtherTool).Enabled);
        Assert.AreEqual(AgentMode.FullControl, fresh.Get(AgentTools.TombIdeProjectsId).Mode, "The write of the first store did not take back the choice of the second.");
        Assert.IsTrue(fresh.Get(AgentTools.TombIdeId).Enabled);

        JsonObject after = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();

        Assert.AreEqual("kept", after["futureSetting"]?.GetValue<string>(), "A property of a later version survives the write.");
        Assert.AreEqual(7, after["tools"]?[OtherTool]?["futureChoice"]?.GetValue<int>());
    }

    [TestMethod]
    public void AWriteKeepsTheChoicesOfAToolThatTheSuiteDoesNotHave()
    {
        const string Entry = """{"enabled":true,"mode":"fullControl","autoChoices":{"level.save":false},"approvals":{"level.save":false},"own":[1,2]}""";

        File.WriteAllText(FilePath, $"{{\"tools\":{{\"another\":{Entry}}}}}");

        using (var store = Open())
            Assert.IsTrue(store.Update(AgentTools.TombIdeId, static current => current with { Enabled = true, Mode = AgentMode.Auto }).IsSaved);

        JsonObject after = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();

        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(Entry), after["tools"]?["another"]), after.ToJsonString());
        Assert.IsNotNull(after["tools"]?["tombide"]);
    }

    [TestMethod]
    public void AFileThatCannotBeReadRefusesTheWrite_AndIsNotReplaced()
    {
        File.WriteAllText(FilePath, "{ not json");

        using var store = Open();

        Assert.IsNotNull(store.RejectionReason);

        AgentSettingsWriteResult result = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true });

        Assert.IsFalse(result.IsSaved);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason), "The user is told why.");
        Assert.AreEqual("{ not json", File.ReadAllText(FilePath), "The hand edit survives until the user fixes it.");
        Assert.IsFalse(store.Get(AgentTools.TombIdeProjectsId).Enabled, "Nothing changed in this process.");
    }

    [TestMethod]
    public void TheChangedEventFollowsTheValues_AndNotEveryRead()
    {
        using var store = Open();
        int changes = 0;

        store.Changed += (_, _) => changes++;

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true });
        Assert.AreEqual(1, changes);

        store.Reload();
        store.ReloadIfReadable();
        Assert.AreEqual(1, changes, "A read that finds the same values raises nothing.");

        using (var other = Open())
            _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Mode = AgentMode.AskBeforeEveryEdit });

        store.ReloadIfReadable();
        Assert.AreEqual(2, changes);
        Assert.AreEqual(AgentMode.AskBeforeEveryEdit, store.Get(AgentTools.TombIdeProjectsId).Mode);

        // A file that is in use for a moment changes nothing: the tools are not turned off until the next read.
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            store.ReloadIfReadable();

        Assert.AreEqual(2, changes);
        Assert.IsTrue(store.Get(AgentTools.TombIdeProjectsId).Enabled);
    }

    [TestMethod]
    public void TheModeDecidesWhatAsks_AndAutoFollowsTheRecommendationsUntilTheUserChoosesOtherwise()
    {
        AgentPermissionSet permissions = CreatePermissions();

        CollectionAssert.AreEqual(new[] { "doc.read", "edit.insert", "file.save" }, permissions.Permissions.Select(static permission => permission.CommandId).ToArray(), "An interactive or missing command is never listed.");
        CollectionAssert.AreEquivalent(new[] { "doc.read", "edit.insert", "file.save" }, permissions.Rule.CommandIds.ToArray(), "An agent reaches every listed command in every mode.");
        Assert.IsTrue(permissions.Find("doc.read")!.IsRecommended, "A query is always recommended: it only reads.");
        Assert.IsFalse(permissions.Find("file.save")!.IsRecommended, "A command that writes a file asks in Auto.");

        AgentToolSettings auto = AgentToolSettings.Off with { Enabled = true };

        Assert.AreEqual(AgentMode.Auto, auto.Mode, "A switch that was just turned on is in Auto.");
        CollectionAssert.AreEquivalent(new[] { "doc.read", "edit.insert" }, RunWithoutAsking(permissions, auto));
        CollectionAssert.AreEquivalent(new[] { "doc.read" }, RunWithoutAsking(permissions, auto with { Mode = AgentMode.AskBeforeEveryEdit }), "Queries never ask.");
        CollectionAssert.AreEquivalent(new[] { "doc.read", "edit.insert", "file.save" }, RunWithoutAsking(permissions, auto with { Mode = AgentMode.FullControl }), "Nothing asks, the commands that are off by default included.");
        Assert.AreEqual(0, RunWithoutAsking(permissions, AgentToolSettings.Off with { Mode = AgentMode.FullControl }).Length, "Nothing runs while the switch is off.");
        Assert.IsFalse(permissions.RunsWithoutAsking(auto with { Mode = AgentMode.FullControl }, "file.delete"), "A command that the tool does not list never runs.");

        AgentToolSettings customized = auto.WithAutoChoice(permissions.Find("file.save")!, runsWithoutAsking: true).WithAutoChoice(permissions.Find("edit.insert")!, runsWithoutAsking: false);

        CollectionAssert.AreEquivalent(new[] { "doc.read", "file.save" }, RunWithoutAsking(permissions, customized));
        CollectionAssert.AreEquivalent(new[] { "doc.read" }, RunWithoutAsking(permissions, customized with { Mode = AgentMode.AskBeforeEveryEdit }), "The choices are about Auto only.");
        Assert.AreEqual(2, customized.AutoChoices.Count);

        customized = customized.WithAutoChoice(permissions.Find("edit.insert")!, runsWithoutAsking: true);

        Assert.AreEqual(1, customized.AutoChoices.Count, "A choice that equals the recommendation is not kept, so a later recommendation applies.");
        Assert.AreEqual(0, customized.WithRecommendedAutoChoices().AutoChoices.Count);
    }

    [TestMethod]
    public void ACommandThatOnlyFullControlReaches_IsOutOfReachInEveryOtherMode_WhateverTheChoicesOfAutoSay()
    {
        CommandDescriptor[] catalog = [Action("edit.insert"), Action("edit.undo")];
        AgentPermissionSet permissions = AgentPermissionSet.FromCatalog(catalog, ["edit.insert"], [], ["edit.undo"]);
        AgentPermission undo = permissions.Find("edit.undo")!;

        Assert.IsTrue(undo.IsFullControlOnly);
        Assert.IsFalse(undo.IsRecommended);
        CollectionAssert.AreEquivalent(new[] { "edit.insert", "edit.undo" }, permissions.Rule.CommandIds.ToArray(), "The rule holds it; the mode decides at every call.");

        AgentToolSettings auto = AgentToolSettings.Off with { Enabled = true, AutoChoices = new Dictionary<string, bool> { ["edit.undo"] = true } };

        foreach (AgentToolSettings settings in new[] { auto, auto with { Mode = AgentMode.AskBeforeEveryEdit } })
        {
            Assert.IsFalse(permissions.IsReachable(settings, "edit.undo"), settings.Mode + " does not show it, so the user is never asked about it.");
            Assert.IsFalse(permissions.RunsWithoutAsking(settings, "edit.undo"), settings.Mode + " never runs it, even with a choice in the file.");
            Assert.IsTrue(permissions.IsReachable(settings, "edit.insert"));
        }

        Assert.IsFalse(AgentPermissionSet.IsAllowedInAuto(auto, undo));
        Assert.IsTrue(permissions.RunsWithoutAsking(auto with { Mode = AgentMode.FullControl }, "edit.undo"));
        Assert.IsFalse(permissions.IsReachable(AgentToolSettings.Off with { Mode = AgentMode.FullControl }, "edit.undo"), "Nothing is reached while the switch is off.");
        Assert.ThrowsException<ArgumentException>(() => AgentPermissionSet.FromCatalog(catalog, ["edit.undo"], [], ["edit.undo"]), "A command is listed or reached only in Full control, not both.");
    }

    [TestMethod]
    public void ACommandThatOnlyFullControlReaches_IsOpenOnlyWhenTheFileSaysFullControlToo()
    {
        using var store = Open();
        using var other = Open();
        CommandDescriptor undo = Action("edit.undo");
        CommandDescriptor insert = Action("edit.insert");
        var tool = new AgentToolSwitch(store, AgentTools.TombIdeProjects, () => AgentPermissionSet.FromCatalog([insert, undo], ["edit.insert"], [], ["edit.undo"]));

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true, Mode = AgentMode.FullControl });

        Assert.IsTrue(tool.IsOpenFor("edit.undo"));
        Assert.IsTrue(tool.IsOpenBeforeGate(undo));

        // Another process went back to Auto, and this one has not read it yet: the file wins.
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Mode = AgentMode.Auto });

        Assert.IsFalse(tool.IsOpenFor("edit.undo"));
        Assert.IsFalse(tool.IsOpenBeforeGate(undo), "An agent does not see it.");
        Assert.IsTrue(tool.IsOpenFor("edit.insert"));
        Assert.IsTrue(tool.IsOpenBeforeGate(insert), "Any other action is left to the gate of the runs.");
    }

    [TestMethod]
    public void TheModeIsWrittenByName_AndAModeThatIsNotClearAsksBeforeEveryEdit()
    {
        using var store = Open();

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true, Mode = AgentMode.FullControl });

        Assert.AreEqual("fullControl", JsonNode.Parse(File.ReadAllText(FilePath))?["tools"]?["tombide-projects"]?["mode"]?.GetValue<string>());

        File.WriteAllText(FilePath, """{ "tools": { "tombide-projects": { "enabled": true }, "tombide": { "enabled": true, "mode": "everything" } } }""");
        store.Reload();

        Assert.AreEqual(AgentMode.Auto, store.Get(AgentTools.TombIdeProjectsId).Mode, "A tool without a mode is in Auto, the mode of a switch that was just turned on.");
        Assert.AreEqual(AgentMode.AskBeforeEveryEdit, store.Get(AgentTools.TombIdeId).Mode, "A mode this version does not know never runs more without a question.");
        Assert.AreEqual(AgentMode.AskBeforeEveryEdit, store.ReadFresh(AgentTools.TombIdeId)?.Mode);
    }

    [TestMethod]
    public void TheSetupOfTheAgentsNamesEveryToolWithTheRelayArgument_AsValidJson()
    {
        string folder = @"C:\Program Files\Tomb Editor";
        string text = AgentSuiteSetup.Create(folder, AgentTools.All);

        foreach (AgentTool tool in AgentTools.All)
            StringAssert.Contains(text, Path.Combine(folder, tool.ExecutableName).Replace("\\", "\\\\", StringComparison.Ordinal), tool.Id + " is in the JSON, escaped.");

        string[] sections = text.Split("# ", StringSplitOptions.RemoveEmptyEntries);
        string mcpJson = sections[0][(sections[0].IndexOf('\n') + 1)..];
        using JsonDocument document = JsonDocument.Parse(mcpJson);

        JsonElement servers = document.RootElement.GetProperty("mcpServers");

        Assert.AreEqual(AgentTools.All.Count, servers.EnumerateObject().Count());
        Assert.AreEqual(AgentBridgeOptions.DefaultRelayArgument, servers.GetProperty(AgentTools.TombIdeProjectsId).GetProperty("args")[0].GetString());
        StringAssert.Contains(text, "claude mcp add " + AgentTools.TombIdeProjectsId + " -- \"", "A path with spaces is quoted on the command line.");
    }

    private SuiteAgentSettingsStore Open()
    {
        var store = new SuiteAgentSettingsStore(FilePath);

        store.Load();

        return store;
    }

    private static CommandDescriptor Action(string id)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle(id);

    // A query, an action that the user can undo and an action that writes a file, which asks in Auto; the interactive command and the missing one are never listed.
    private static AgentPermissionSet CreatePermissions()
    {
        CommandDescriptor[] catalog =
        [
            CommandDescriptor.Create<string>("doc.read", CommandKind.Query, static (_, _) => Task.FromResult("text")).WithTitle("Read"),
            Action("edit.insert"),
            Action("file.save"),
            CommandDescriptor.CreateWithoutResult("palette.show", CommandKind.Interactive, static (_, _) => Task.CompletedTask).WithTitle("Palette")
        ];

        return AgentPermissionSet.FromCatalog(catalog, ["doc.read", "edit.insert", "file.save", "palette.show", "missing.command"], ["file.save", "doc.read"]);
    }

    private static string[] RunWithoutAsking(AgentPermissionSet permissions, AgentToolSettings settings)
        => [.. permissions.Permissions.Select(static permission => permission.CommandId).Where(id => permissions.RunsWithoutAsking(settings, id))];
}
