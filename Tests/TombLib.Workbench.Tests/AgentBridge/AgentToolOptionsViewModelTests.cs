using System.IO;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The agent settings of one tool as every tool shows them: the switch, the mode and what Auto allows, edited as a draft that Apply writes as the changes of the user only.
/// </summary>
[TestClass]
public class AgentToolOptionsViewModelTests
{
    private string _folder = string.Empty;

    private string FilePath => Path.Combine(_folder, "AgentSettings.json");

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-options-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void ApplyWritesTheModeAndTheChoicesOfAutoThatTheUserChanged_AndKeepsWhatAnotherWindowChangedMeanwhile()
    {
        using var store = Open();
        using var other = Open();

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = true });

        var options = Create(store);

        CollectionAssert.AreEqual(new[] { "edit.insert", "file.save" }, options.AutoCommands.Select(static item => item.Permission.CommandId).ToArray(), "Queries never ask and edit.undo runs only in Full control, so Auto lists only the other actions.");
        Assert.IsTrue(options.IsAuto, "A switch that was just turned on is in Auto.");

        // Another window turns the switch off meanwhile; this one lets Auto save without asking and keeps the switch as it showed it.
        _ = other.Update(AgentTools.TombIdeProjectsId, static current => current with { Enabled = false });
        store.Reload();

        options.AutoCommands.Single(static item => item.Permission.CommandId == "file.save").IsAllowedInAuto = true;

        Assert.IsTrue(options.HasChanges);
        Assert.IsNull(options.Apply());

        AgentToolSettings written = store.ReadFresh(AgentTools.TombIdeProjectsId)!;

        Assert.IsFalse(written.Enabled, "The switch that the user left alone keeps the choice of the other window.");
        Assert.IsTrue(written.AutoChoices["file.save"]);
        Assert.AreEqual(1, written.AutoChoices.Count, "A choice that equals the recommendation is not written.");

        // A radio button that turns off does not choose; the one that turns on does.
        options.IsEnabled = true;
        options.IsAuto = false;
        Assert.AreEqual(AgentMode.Auto, options.Mode);

        options.IsFullControl = true;
        Assert.IsFalse(options.IsAuto);
        Assert.IsNull(options.Apply());
        Assert.AreEqual(AgentMode.FullControl, store.ReadFresh(AgentTools.TombIdeProjectsId)?.Mode);
        Assert.IsFalse(options.HasChanges);
    }

    [TestMethod]
    public void TheResetPutsTheSwitchOffTheModeToAuto_AndDropsEveryChoiceOfAuto_AlsoOfCommandsThisProgramDoesNotKnow()
    {
        using var store = Open();

        _ = store.Update(AgentTools.TombIdeProjectsId, static current => current with
        {
            Enabled = true,
            Mode = AgentMode.FullControl,
            AutoChoices = new Dictionary<string, bool>(StringComparer.Ordinal) { ["file.save"] = true, ["unknown.command"] = true }
        });

        var options = Create(store);

        options.ResetToDefaults();

        Assert.IsFalse(options.IsEnabled);
        Assert.IsTrue(options.IsAuto);
        Assert.IsTrue(options.HasChanges);

        // A choice made after the reset counts against the recommendation.
        options.AutoCommands.Single(static item => item.Permission.CommandId == "edit.insert").IsAllowedInAuto = false;

        Assert.IsNull(options.Apply());

        AgentToolSettings written = store.ReadFresh(AgentTools.TombIdeProjectsId)!;

        Assert.IsFalse(written.Enabled);
        Assert.AreEqual(AgentMode.Auto, written.Mode);
        CollectionAssert.AreEquivalent(new[] { "edit.insert" }, written.AutoChoices.Keys.ToArray());
    }

    private static AgentToolOptionsViewModel Create(SuiteAgentSettingsStore store)
    {
        CommandDescriptor[] catalog =
        [
            CommandDescriptor.Create<string>("doc.read", CommandKind.Query, static (_, _) => Task.FromResult("text")).WithTitle("Read"),
            CommandDescriptor.CreateWithoutResult("edit.insert", CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle("Insert"),
            CommandDescriptor.CreateWithoutResult("file.save", CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle("Save"),
            CommandDescriptor.CreateWithoutResult("edit.undo", CommandKind.Action, static (_, _) => Task.CompletedTask).WithTitle("Undo")
        ];

        AgentPermissionSet permissions = AgentPermissionSet.FromCatalog(catalog, ["doc.read", "edit.insert", "file.save"], ["file.save"], ["edit.undo"]);

        return new AgentToolOptionsViewModel(store, AgentTools.TombIdeProjects, permissions, new LocalizationService(), copyText: static _ => true);
    }

    private SuiteAgentSettingsStore Open()
    {
        var store = new SuiteAgentSettingsStore(FilePath);

        store.Load();

        return store;
    }
}
