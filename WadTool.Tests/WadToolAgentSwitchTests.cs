#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.UserPipes;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Services;
using TombLib.Theming.Wpf;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;
using WadTool.Agent;
using WadTool.Commands;
using WadTool.Features.Dialogs.Options;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Settings;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The switch of the agent bridge when several windows share one settings file (the file is the truth), the questions that the user answers outside a command run, the retry of a window that
/// should serve, and the scope of the Options window (DECISIONS-SUITE G.26 and G.27).
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentSwitchTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // The text that the agent reads when a run is refused because the user is busy; the runner of the Toolkit puts its own words before the message of the gate.
    private const string BusyRefusal = "The undo step could not start: WadTool is busy with a command, a dialog or an editor of the user. Nothing was changed: try again when it has ended.";
    private const string SwitchedOffRefusal = "The undo step could not start: Agent access is off or the settings cannot be read. Nothing was changed: try again.";

    [TestMethod]
    public void AnAgentIsRefusedAtItsNextCallWhenAnotherWindowTurnedTheBridgeOff_WithoutACooldown()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));

            // This test is about the read at the call: the watcher of the file would stop the bridge before the call.
            host.Provider.GetRequiredService<WadToolAgentSwitch>().WatchesFile = false;

            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            host.Tool.DestinationWad = WadFixture.Create();
            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);
            Assert.IsTrue(host.Session.Configuration.Tool_AgentBridgeEnabled);

            string refusal = string.Empty;
            string again = string.Empty;
            const string Run = """{"id":"lighting.toNormals","arguments":{"ids":[{"kind":"static","typeId":5}]}}""";

            Pump(Task.Run(async () =>
            {
                using var timeout = new CancellationTokenSource(s_timeout);
                await using var connection = await AgentConnection.ConnectAsync(host.PipeName, timeout.Token);

                // The user unchecks the option in the other window.
                storeB.Update(settings => settings with { AgentBridgeEnabled = false });

                refusal = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));

                // The file says on again (an atomic save of the other window, or the user changed their mind): the next call goes through at once, with no cooldown.
                storeB.Update(settings => settings with { AgentBridgeEnabled = true });

                again = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
            }));

            // The library words the answer of a prompt that threw: the agent is told that nothing ran and that a later call asks again, and not that the user refused. The plain text is logged.
            StringAssert.Contains(refusal, "A later call asks again", refusal);
            Assert.IsFalse(refusal.Contains("did not allow", StringComparison.OrdinalIgnoreCase), refusal);

            string[] log = host.LogSnapshot();

            Assert.IsTrue(
                log.Any(line => line.StartsWith("Error: The approval callback", StringComparison.Ordinal) && line.Contains("Agent access is off or the settings cannot be read", StringComparison.Ordinal)),
                "The library logs the refusal at Error level, with the plain text (G.34): " + string.Join(" || ", log));
            Assert.IsFalse(again.Contains("Agent access is off", StringComparison.Ordinal), again);
            Assert.IsFalse(again.StartsWith("Refused", StringComparison.Ordinal) || again.StartsWith("CoolingDown", StringComparison.Ordinal), "A refusal without a cooldown: " + again);
            Assert.AreEqual(1, host.Prompt.Requests.Count, "The user was asked once, at the call that went through.");
            Assert.AreEqual(WadMeshLightingType.Normals, host.Tool.DestinationWad.Statics[new WadStaticId(5)].Mesh.LightingType, "The second call ran.");
            Assert.IsTrue(controller.Bridge.IsRunning, "The check changes no state: the pipe stays up between runs.");

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheWindowThatServesStopsAsSoonAsTheFileSaysOff_WithoutAnyCallOfAnAgent()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            controller.Start();

            Assert.IsTrue(controller.Bridge.IsRunning);

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            // The change of the file reaches the dispatcher, which reads the file again.
            for (int attempt = 0; attempt < 100 && controller.Bridge.IsRunning; attempt++)
                Pump(Task.Delay(100));

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The watcher of the file stopped the bridge.");
            Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled);
        });
    }

    [TestMethod]
    public void TheRecentFilesAndTheOtherWritesGiveBackWhatTheStoreMergedWithoutLosingTheEditsOfTheSession()
    {
        using var folder = new TempFolder();
        var storeA = Open(folder);
        var storeB = Open(folder);
        var session = new WadToolSettingsSession(storeA);

        // Another window turned the bridge on in the file; this window has edited a setting in place and not saved it yet.
        storeB.Update(settings => settings with { AgentBridgeEnabled = true });
        session.Configuration.Tool_AutoConsolidateTexturesOnCopy = true;

        Assert.IsFalse(session.Configuration.Tool_AgentBridgeEnabled, "This window has not heard of it.");

        session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));

        Assert.IsTrue(session.Configuration.Tool_AgentBridgeEnabled, "The merge was copied back, so Options shows what runs.");
        Assert.IsTrue(session.Configuration.Tool_AutoConsolidateTexturesOnCopy, "The edit of the session is still there.");
        Assert.IsTrue(storeA.Current.AutoConsolidateTexturesOnCopy, "And it was written first.");
    }

    [TestMethod]
    public void TheFileIsReadFresh_AndOnlyAClearOnIsOn()
    {
        using var folder = new TempFolder();
        var store = Open(folder);

        store.Update(settings => settings with { AgentBridgeEnabled = true });
        Assert.AreEqual(PersistedSwitch.On, store.ReadAgentBridge());

        File.WriteAllText(store.FilePath, "{\"agentBridgeEnabled\":false}");
        Assert.AreEqual(PersistedSwitch.Off, store.ReadAgentBridge());

        File.WriteAllText(store.FilePath, "{\"agentBridgeEnabled\":true}");
        Assert.AreEqual(PersistedSwitch.On, store.ReadAgentBridge(), "A file with no version goes through the upgrade steps and is read.");

        File.WriteAllText(store.FilePath, "{ not json");
        Assert.AreEqual(PersistedSwitch.Unreadable, store.ReadAgentBridge());

        File.WriteAllText(store.FilePath, "[1, 2]");
        Assert.AreEqual(PersistedSwitch.Unreadable, store.ReadAgentBridge());

        File.WriteAllText(store.FilePath, "{\"version\":999,\"agentBridgeEnabled\":true}");
        Assert.AreEqual(PersistedSwitch.Unreadable, store.ReadAgentBridge(), "A file of a newer version is not read.");

        File.Delete(store.FilePath);
        Assert.AreEqual(PersistedSwitch.Unreadable, store.ReadAgentBridge());
    }

    [TestMethod]
    public void EveryCaseExceptAClearOnInTheFileAndOnInThisWindowRefuses_AndNoCaseChangesAnyState()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var store = Open(folder);

            store.Update(settings => settings with { AgentBridgeEnabled = true });

            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();
            string path = store.FilePath;

            Assert.IsTrue(agentSwitch.IsAllowed(), "The file says on and so does this window.");

            // Locked: the file cannot be read.
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.IsFalse(agentSwitch.IsAllowed(), "locked");

            File.WriteAllText(path, "{ not json");
            Assert.IsFalse(agentSwitch.IsAllowed(), "damaged");

            File.WriteAllText(path, "{\"version\":999,\"agentBridgeEnabled\":true}");
            Assert.IsFalse(agentSwitch.IsAllowed(), "a newer version");

            File.WriteAllText(path, "{\"agentBridgeEnabled\":false}");
            Assert.IsFalse(agentSwitch.IsAllowed(), "off");

            // Back to on, so that "missing" cannot be answered from the value that the last read left behind.
            File.WriteAllText(path, "{\"agentBridgeEnabled\":true}");
            Assert.IsTrue(agentSwitch.IsAllowed());

            File.Delete(path);
            Assert.IsFalse(agentSwitch.IsAllowed(), "missing");
            Assert.IsFalse(File.Exists(path), "The check wrote nothing.");
            Assert.IsTrue(store.Current.AgentBridgeEnabled, "And it changed no state of this window.");

            // The file says on, and this window does not.
            File.WriteAllText(path, "{\"agentBridgeEnabled\":true}");
            Assert.IsTrue(agentSwitch.IsAllowed());

            store.Update(settings => settings with { AgentBridgeEnabled = false });
            File.WriteAllText(path, "{\"agentBridgeEnabled\":true}");

            Assert.IsFalse(agentSwitch.IsAllowed(), "in-memory off");
        });
    }

    [TestMethod]
    public void AFileThatCannotBeReadChangesNothingForTheWatcher_AndAFileThatSaysOffTurnsThisWindowOff()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var store = Open(folder);

            store.Update(settings => settings with { AgentBridgeEnabled = true });

            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();

            File.Delete(store.FilePath);
            Assert.AreEqual(PersistedSwitch.Unreadable, agentSwitch.Follow());
            File.WriteAllText(store.FilePath, "{ not json");
            Assert.AreEqual(PersistedSwitch.Unreadable, agentSwitch.Follow());

            Assert.IsTrue(store.Current.AgentBridgeEnabled, "A file that cannot be read changes nothing.");
            Assert.IsTrue(host.Session.Configuration.Tool_AgentBridgeEnabled);

            File.WriteAllText(store.FilePath, "{\"agentBridgeEnabled\":false}");
            Assert.AreEqual(PersistedSwitch.Off, agentSwitch.Follow());

            Assert.IsFalse(store.Current.AgentBridgeEnabled);
            Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled, "Options shows what is in effect.");
        });
    }

    [TestMethod]
    public void AToggleToOnWhoseWriteFailsStaysOff_AndTheUserIsTold()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            using var themes = ThemingTestHost.Create();
            var store = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var viewModel = new OptionsWindowViewModel(
                host.Tool,
                localizationService: host.Provider.GetRequiredService<ILocalizationService>(),
                themes: themes,
                agentRequest: host.Provider.GetRequiredService<AgentBridgeUserRequest>(),
                messages: host.Messages);

            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;

            // The file is held, so the write of the choice fails.
            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled, "The bridge stays off.");
            Assert.IsFalse(store.Current.AgentBridgeEnabled);
            Assert.AreEqual(false, Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value, "The dialog shows it.");
            Assert.AreEqual(1, host.Messages.Errors.Count, "The user is told that the setting was not saved.");
            Assert.IsFalse(host.Provider.GetRequiredService<WadToolAgentSwitch>().IsAllowed());

            // With the file free, the same choice is written first and then counts.
            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(PersistedSwitch.On, store.ReadAgentBridge());
            Assert.IsTrue(host.Provider.GetRequiredService<WadToolAgentSwitch>().IsAllowed());
            Assert.AreEqual(1, host.Messages.Errors.Count);
        });
    }

    [TestMethod]
    public void ARunThatWasApprovedWhileOnIsRefusedAfterAnotherWindowWritesOff_AndAQueryIsNotFound()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            host.Provider.GetRequiredService<WadToolAgentSwitch>().WatchesFile = false;
            host.Tool.DestinationWad = WadFixture.Create();
            controller.Start();

            string first = string.Empty;
            string second = string.Empty;
            string query = string.Empty;

            Pump(Task.Run(async () =>
            {
                using var timeout = new CancellationTokenSource(s_timeout);
                await using var connection = await AgentConnection.ConnectAsync(host.PipeName, timeout.Token);
                const string Run = """{"id":"lighting.toNormals","arguments":{"ids":[{"kind":"static","typeId":5}]}}""";

                // On: the question is asked once and the run goes through; a query is answered.
                first = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
                Assert.IsTrue(TextOf(await CallAsync(connection.Client, "query_command", """{"id":"wad.info"}""", timeout.Token)).Contains("destination", StringComparison.Ordinal));

                // The other window writes off. The command was allowed for the session, but the file is read again at every run.
                storeB.Update(settings => settings with { AgentBridgeEnabled = false });

                second = TextOf(await CallAsync(connection.Client, "run_command", Run, timeout.Token));
                query = TextOf(await CallAsync(connection.Client, "query_command", """{"id":"wad.info"}""", timeout.Token));
            }));

            Assert.IsFalse(first.StartsWith("Refused", StringComparison.Ordinal) || first.StartsWith("Failed", StringComparison.Ordinal), first);
            StringAssert.Contains(second, "Agent access is off or the settings cannot be read", "The run is refused with the plain message.");
            StringAssert.StartsWith(query, "NotFound", "A query is refused as well: it passes the same check.");
            Assert.AreEqual(1, host.Prompt.Requests.Count(request => request.CommandId == WadToolCommandIds.LightingToNormals), "Asked once, before the first run.");
            Assert.IsTrue(controller.Bridge.IsRunning, "The pipe stays up between runs.");

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void TheGateRefusesARunWhenTheFileSaysOff_WithoutAnyHelpOfTheApprovalQuestion()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();

            host.Tool.DestinationWad = wad;
            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            var result = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
            Assert.AreEqual(SwitchedOffRefusal, result.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "Nothing changed.");
            Assert.IsTrue(host.Session.Store.Current.AgentBridgeEnabled, "The refusal changes no state: the watcher and the activation follow the file.");
        });
    }

    [TestMethod]
    public void AnUnrelatedWriteOfAnotherWindowKeepsTheServingWindowServing()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            controller.Start();

            storeB.Update(settings => settings with { ColorThemeId = "darkui.light" });
            Pump(Task.Delay(1500));

            Assert.IsTrue(controller.Bridge.IsRunning, "The file still says on.");
            Assert.IsTrue(host.Session.Store.Current.AgentBridgeEnabled);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void ARetriedWriteThatMergesTheOffOfAnotherWindowTellsTheController()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            host.Provider.GetRequiredService<WadToolAgentSwitch>().WatchesFile = false;
            controller.Start();

            int changes = 0;

            storeA.Changed += (_, _) => changes++;

            using (new FileStream(storeA.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                host.Session.AddRecentFile(Path.Combine(folder.Path, "a.wad2"));
            }

            int before = changes;

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });
            storeA.Flush();

            Assert.AreEqual(before + 1, changes, "The retry that wrote the document told the followers of the settings.");
            Assert.IsFalse(storeA.Current.AgentBridgeEnabled, "The merge took the other window's choice.");
            Assert.AreEqual(1, storeA.Current.RecentFiles.Count, "The pending recent file was not lost in the merge.");

            // What counts is the disk: a fresh store over the folder sees the recent file and the off of the other window.
            var fresh = Open(folder).Current;

            Assert.AreEqual(1, fresh.RecentFiles.Count, "The retry wrote the pending recent file to the file.");
            Assert.IsFalse(fresh.AgentBridgeEnabled, "The file says off.");

            Pump(controller.WhenIdle);

            Assert.IsFalse(controller.Bridge.IsRunning, "The controller heard of it and stopped serving.");
        });
    }

    [TestMethod]
    public void TheQuestionIsRefusedWithAThrowAndNoCooldown_AndAnAnswerOfYesCountsOnlyWhileTheFileStillSaysOn()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var activity = host.Provider.GetRequiredService<WadToolRunActivity>();
            var agentSwitch = host.Provider.GetRequiredService<WadToolAgentSwitch>();
            var text = host.Provider.GetRequiredService<ILocalizationService>();
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            string plain = text["~WadToolCommands.AgentSwitchedOff"];

            // The file says off: the question is not asked, and the refusal is an exception (no cooldown), with the plain text.
            storeB.Update(settings => settings with { AgentBridgeEnabled = false });

            var prompt = new WadToolAgentPrompt(host.Prompt, agentSwitch, activity, text);
            var refused = Assert.ThrowsException<AgentRunRefusedException>(() => prompt.AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(plain, refused.Message);
            Assert.AreEqual(0, host.Prompt.Requests.Count);

            // The user answers yes, and the file goes off while the box is open: the yes does not count.
            storeB.Update(settings => settings with { AgentBridgeEnabled = true });

            var turnsOff = new HookPrompt(() => storeB.Update(settings => settings with { AgentBridgeEnabled = false }));
            var late = Assert.ThrowsException<AgentRunRefusedException>(() => new WadToolAgentPrompt(turnsOff, agentSwitch, activity, text).AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(plain, late.Message);
            Assert.AreEqual(1, turnsOff.Asked, "The question was asked while the file said on.");

            // A no stays a no: it is the user's answer, with the cooldown of the library.
            storeB.Update(settings => settings with { AgentBridgeEnabled = true });

            var denies = new HookPrompt(static () => { }) { Decision = AgentApprovalDecision.Deny };

            Assert.AreEqual(AgentApprovalDecision.Deny, new WadToolAgentPrompt(denies, agentSwitch, activity, text).AskAsync(request, CancellationToken.None).GetAwaiter().GetResult());
        });
    }

    [TestMethod]
    public void TheControllerDoesNotOpenThePipeWhileTheFileDoesNotSayOn_AndOpensItWhenTheWindowIsActivatedLater()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var store = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();

            // The user's choice is on in this window and the file does not say so yet (the write failed because the file was held).
            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                store.Update(settings => settings with { AgentBridgeEnabled = true });
                controller.Start();
                Settle(controller);

                Assert.IsFalse(controller.Bridge.IsRunning, "The file does not say on: nothing serves.");
                Assert.IsFalse(WadToolAgentBridgeTests.PipeAcceptsConnections(host.PipeName));
            }

            store.Flush();
            controller.NotifyActivated();
            Settle(controller);

            Assert.IsTrue(controller.Bridge.IsRunning, "The file says on now and this window is activated: the pipe opens.");
            Assert.AreEqual(0, host.Messages.Errors.Count);

            Pump(controller.StopAsync());
        });
    }

    [TestMethod]
    public void ATurnOffThatTheFileDoesNotClearlyShowWarnsTheUser_AndATurnOnThatIsNotInTheFileSaysWhyAndStaysOff()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            using var themes = ThemingTestHost.Create();
            var store = Open(folder);

            store.Update(settings => settings with { AgentBridgeEnabled = true });

            using var host = new WadToolTestHost(new WadToolSettingsSession(store));
            var text = host.Provider.GetRequiredService<ILocalizationService>();
            var viewModel = CreateOptions(host, themes);

            // Off, while the file is held for reading: the write fails and the file still says on.
            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = false;

            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(1, host.Messages.Errors.Count);
            Assert.AreEqual(text["~WadToolCommands.AgentToggleOffNotSaved"], host.Messages.Errors[0], "The user is warned that another window may still serve.");

            // Off, while the file is held exclusively: the write fails and the file cannot be read back, which is not "off" either.
            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            host.Messages.Errors.Clear();
            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = false;

            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(1, host.Messages.Errors.Count);
            Assert.AreEqual(text["~WadToolCommands.AgentToggleOffNotSaved"], host.Messages.Errors[0], "A file that cannot be read is not a file that says off.");

            // On, while the file is held exclusively: the write failed, so the advice is to free the file.
            Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
            host.Messages.Errors.Clear();

            using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(1, host.Messages.Errors.Count);
            Assert.AreEqual(text["~WadToolCommands.AgentToggleNotSaved"], host.Messages.Errors[0]);
            Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled, "The bridge stays off.");
        });
    }

    [TestMethod]
    public void ATurnOnWhoseWriteWentThroughButCannotBeReadBackSaysSo_AndASessionThatCannotWriteSaysToRestart()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();

            // The write went through (nothing is unwritten) and the read-back fails.
            var unreadable = new MergingStore { ReadBack = PersistedSwitch.Unreadable };
            using (var host = new WadToolTestHost(new WadToolSettingsSession(unreadable)))
            {
                var text = host.Provider.GetRequiredService<ILocalizationService>();
                var viewModel = CreateOptions(host, themes);

                Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.AreEqual(1, host.Messages.Errors.Count);
                Assert.AreEqual(text["~WadToolCommands.AgentToggleNotRead"], host.Messages.Errors[0]);
                Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled);
            }

            // A session that never writes needs a restart: trying again in a moment can never work there.
            var readOnly = new MergingStore { ReadBack = PersistedSwitch.Unreadable, ReadOnly = true };
            using (var host = new WadToolTestHost(new WadToolSettingsSession(readOnly)))
            {
                var text = host.Provider.GetRequiredService<ILocalizationService>();
                var viewModel = CreateOptions(host, themes);

                Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.AreEqual(1, host.Messages.Errors.Count);
                Assert.AreEqual(text["~WadToolCommands.AgentToggleReadOnly"], host.Messages.Errors[0]);
                StringAssert.Contains(host.Messages.Errors[0], "Restart");
                Assert.IsFalse(host.Session.Configuration.Tool_AgentBridgeEnabled);
            }
        });
    }

    [TestMethod]
    public void TheBridgeOfTheHostAsksThroughTheChecksAndTheRegisteredPrompt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var bridge = host.Provider.GetRequiredService<AgentBridgeHost>();
            object? prompt = typeof(AgentBridgeHost).GetField("_prompt", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bridge);
            object? inner = prompt?.GetType().GetField("_inner", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(prompt);

            Assert.IsInstanceOfType(prompt, typeof(WadToolAgentPrompt));
            Assert.AreSame(host.Prompt, inner, "The question that is asked is the registered one.");
        });
    }

    [TestMethod]
    public void TheOptionsDialogDoesNotWriteBackTheBridgeValueItShowedWhenAnotherWindowChangedItMeanwhile()
    {
        StaUiThread.Run(() =>
        {
            using var themes = ThemingTestHost.Create();

            // The dialog showed off; another window turned the bridge on and this window took it back (the save of the theme and the watcher of the bridge do that while the dialog is open). The user
            // changes the field of view only.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration())))
            {
                var viewModel = CreateOptions(host, themes);

                host.Session.Store.Update(settings => settings with { AgentBridgeEnabled = true });
                host.Session.Sync();

                Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsTrue(host.Session.Store.Current.AgentBridgeEnabled, "The user changed the field of view, not the bridge: it stays on.");
                Assert.IsTrue(host.Session.Configuration.Tool_AgentBridgeEnabled);
                Assert.AreEqual(true, Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value, "The dialog shows what is in effect after its own save.");
            }

            // The dialog showed on; another window turned it off and this window took that back. The user changes the field of view only.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true })))
            {
                var viewModel = CreateOptions(host, themes);

                host.Session.Store.Update(settings => settings with { AgentBridgeEnabled = false });
                host.Session.Sync();

                Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled, "The stale check box is not written back: the other window's choice stands.");
                Assert.AreEqual(60.0f, host.Session.Store.Current.RenderingItemFieldOfView, "The change of the user was written.");
            }

            // The user turns the box off themselves, in the same dialog that showed it on: that is a change.
            using (var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true })))
            {
                var viewModel = CreateOptions(host, themes);

                Item(viewModel, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = false;
                viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();

                Assert.IsFalse(host.Session.Store.Current.AgentBridgeEnabled);
            }
        });
    }

    private static OptionsWindowViewModel CreateOptions(WadToolTestHost host, AppThemeService themes)
        => new(host.Tool, localizationService: host.Provider.GetRequiredService<ILocalizationService>(), themes: themes, agentRequest: host.Provider.GetRequiredService<AgentBridgeUserRequest>(), messages: host.Messages);

    [TestMethod]
    public void AnAgentRunIsRefusedWhileTheUserAnswersTheQuestionOfTheClose()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var shell = host.Provider.GetRequiredService<WadToolShell>();
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();
            CommandRunResult? during = null;

            host.Tool.DestinationWad = wad;
            host.Tool.ToggleUnsavedChanges(true);
            host.Dialogs.SaveAnswer = DialogChoice.No;
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadToolDialogs.AskToSaveChanges))
                    during = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();
            };

            Assert.IsTrue(shell.CanDiscardChanges());

            Assert.IsNotNull(during, "The question was asked.");
            Assert.AreEqual(CommandRunOutcome.Failed, during.Outcome);
            Assert.AreEqual(BusyRefusal, during.Message);
            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(5)), "The wad did not change while the user answered.");
        });
    }

    [TestMethod]
    public void AnAgentRunIsRefusedWhileAQuestionOfARecordedCommandIsOpen()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<WadToolAgentGate>().Begin);
            var wad = WadFixture.Create();
            var source = WadFixture.CreateSource();
            CommandRunResult? during = null;

            source.Add(new WadMoveableId(37), wad.Moveables[new WadMoveableId(37)]);
            host.Tool.DestinationWad = wad;
            host.Tool.SourceWad = source;
            host.Tool.ToggleUnsavedChanges(false);
            host.Tool.SetSelectedObjects(WadArea.Source, [new WadMoveableId(37)]);
            host.Dialogs.ReplaceAnswers.Enqueue(DialogChoice.Yes);
            host.Dialogs.OnAsked = request =>
            {
                if (request == nameof(IWadToolDialogs.AskReplaceOccupiedSlot))
                    during = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)]))).GetAwaiter().GetResult();
            };

            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.IsNotNull(during);
            Assert.AreEqual(CommandRunOutcome.Failed, during.Outcome, "The agent waits for the answer of the user.");
            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(35)));
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "Only the copy of the user is a step.");
        });
    }

    [TestMethod]
    public void ARemovalOrAMoveMovesTheSelectionOfTheUserOnlyWhenItNamesTheObject()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var shell = host.Provider.GetRequiredService<WadToolShell>();

            host.Tool.DestinationWad = WadFixture.Create();
            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

            shell.RemoveObjects([new WadMoveableId(37)]);

            Assert.AreEqual(new WadStaticId(5), host.Tool.MainSelection?.Id, "Another object was removed: the selection stays.");

            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Source, Id = new WadStaticId(5) };
            shell.RemoveObjects([new WadStaticId(5)]);

            Assert.AreEqual(WadArea.Source, host.Tool.MainSelection?.WadArea, "The selection in the source tree is not the destination object.");

            host.Tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(6) };
            shell.AssignId(new WadStaticId(6), new WadStaticId(60));

            Assert.AreEqual(new WadStaticId(60), host.Tool.MainSelection?.Id, "The selected object moved, and the selection follows it.");

            shell.RemoveObjects([new WadStaticId(60)]);

            Assert.IsNull(host.Tool.MainSelection, "The selected object left.");
        });
    }

    [TestMethod]
    public void TheUserRunScopeCountsWhatTheUserDoesOutsideACommand()
    {
        var activity = new WadToolRunActivity();

        Assert.IsFalse(activity.IsUserRunInProgress);

        using (activity.BeginUserRun())
        {
            Assert.IsTrue(activity.IsUserRunInProgress);

            using (activity.BeginUserRun())
                Assert.IsTrue(activity.IsUserRunInProgress);

            Assert.IsTrue(activity.IsUserRunInProgress, "The inner scope ended, the outer one has not.");
        }

        Assert.IsFalse(activity.IsUserRunInProgress);
    }

    [TestMethod]
    public void AFileThatGoesOffWhileTheQuestionWaitsForTheUserIsRefusedBeforeAnyBoxIsShown()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            var storeA = Open(folder);

            storeA.Update(settings => settings with { AgentBridgeEnabled = true });

            var storeB = Open(folder);
            using var host = new WadToolTestHost(new WadToolSettingsSession(storeA));
            var activity = host.Provider.GetRequiredService<WadToolRunActivity>();
            var text = host.Provider.GetRequiredService<ILocalizationService>();
            var prompt = new WadToolAgentPrompt(host.Prompt, host.Provider.GetRequiredService<WadToolAgentSwitch>(), activity, text);
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            var user = activity.BeginUserRun();

            // The file says on at the start, so the first check passes and the question waits for the user.
            var asking = prompt.AskAsync(request, CancellationToken.None);

            Pump(Task.Delay(300));
            Assert.IsFalse(asking.IsCompleted, "The question waits for the user.");

            storeB.Update(settings => settings with { AgentBridgeEnabled = false });
            user.Dispose();

            var refused = Assert.ThrowsException<AgentRunRefusedException>(() => Pump(asking));

            Assert.AreEqual(text["~WadToolCommands.AgentSwitchedOff"], refused.Message);
            Assert.AreEqual(0, host.Prompt.Requests.Count, "The check after the wait refused before any box was shown.");
        });
    }

    [TestMethod]
    public void NoBoxIsShownWhileTheUserIsBusy_AndTheQuestionComesAfterwards()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var activity = host.Provider.GetRequiredService<WadToolRunActivity>();
            var prompt = new WadToolAgentPrompt(host.Prompt, host.Provider.GetRequiredService<WadToolAgentSwitch>(), activity, host.Provider.GetRequiredService<ILocalizationService>());
            var request = new AgentApprovalRequest("object.remove", "Remove objects", null, "client", null);
            var user = activity.BeginUserRun();

            var asking = prompt.AskAsync(request, CancellationToken.None);

            Pump(Task.Delay(300));

            Assert.IsFalse(asking.IsCompleted, "The question waits for the user.");
            Assert.AreEqual(0, host.Prompt.Requests.Count, "No box was shown over the work of the user.");

            user.Dispose();
            Pump(asking);

            Assert.AreEqual(AgentApprovalDecision.AllowForSession, asking.Result);
            Assert.AreEqual(1, host.Prompt.Requests.Count);
        });
    }

    [TestMethod]
    public void AWindowThatShouldServeAndDoesNotTriesAgainWhenItIsActivated_WithoutAnyMessage()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            using var second = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }), agentBridgeName: first.AgentBridgeName);
            var running = first.Provider.GetRequiredService<WadToolAgentController>();
            var waiting = second.Provider.GetRequiredService<WadToolAgentController>();

            running.Start();
            waiting.Start();
            Settle(waiting);

            Assert.IsFalse(waiting.Bridge.IsRunning, "The name is in use.");

            // Activation while the other window serves changes nothing and shows nothing.
            waiting.NotifyActivated();
            Settle(waiting);

            Assert.IsFalse(waiting.Bridge.IsRunning);
            Assert.AreEqual(0, second.Messages.Errors.Count);

            // The window that served closes; the next activation takes over.
            Pump(running.StopAsync());
            waiting.NotifyActivated();
            Settle(waiting);

            Assert.IsTrue(waiting.Bridge.IsRunning, "The window took over.");
            Assert.AreEqual(0, second.Messages.Errors.Count);

            Pump(waiting.StopAsync());
        });
    }

    [TestMethod]
    public void TheOptionsScopeIsTheUsersRequestOnlyWhenTheCheckBoxChanged()
    {
        StaUiThread.Run(() =>
        {
            using var first = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration { Tool_AgentBridgeEnabled = true }));
            var merging = new MergingStore();
            using var second = new WadToolTestHost(new WadToolSettingsSession(merging), agentBridgeName: first.AgentBridgeName);
            using var themes = ThemingTestHost.Create();
            var running = first.Provider.GetRequiredService<WadToolAgentController>();
            var blocked = second.Provider.GetRequiredService<WadToolAgentController>();
            var request = second.Provider.GetRequiredService<AgentBridgeUserRequest>();
            var localization = second.Provider.GetRequiredService<ILocalizationService>();

            running.Start();
            blocked.Start();

            // The user changes the field of view only, and the save merges in the true that another window wrote.
            var viewModel = new OptionsWindowViewModel(second.Tool, localizationService: localization, themes: themes, agentRequest: request);

            Item(viewModel, nameof(Configuration.RenderingItem_FieldOfView)).Value = 60.0;
            merging.MergeAgentBridgeOnNextUpdate = true;
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Settle(blocked);

            Assert.IsTrue(second.Session.Store.Current.AgentBridgeEnabled, "The merge brought the other window's choice.");
            Assert.AreEqual(0, second.Messages.Errors.Count, "It is not a request of the user, so no box is shown for the start that fails.");

            // Now the user checks the box itself, in a window where the bridge is off: that start is theirs, and its failure is shown.
            using var third = new WadToolTestHost(WadToolSettingsSession.CreateDetached(new Configuration()), agentBridgeName: first.AgentBridgeName);
            var thirdController = third.Provider.GetRequiredService<WadToolAgentController>();
            var thirdOptions = new OptionsWindowViewModel(
                third.Tool,
                localizationService: third.Provider.GetRequiredService<ILocalizationService>(),
                themes: themes,
                agentRequest: third.Provider.GetRequiredService<AgentBridgeUserRequest>());

            thirdController.Start();
            Item(thirdOptions, nameof(Configuration.Tool_AgentBridgeEnabled)).Value = true;
            thirdOptions.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Settle(thirdController);

            Assert.AreEqual(1, third.Messages.Errors.Count, "The user asked for it, and the name is in use.");

            Pump(running.StopAsync());
        });
    }

    [TestMethod]
    public void TheApprovalBoxSpeaksTheLanguageOfTheProgram_AndNamesTheCommandAndTheClient()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(useRealPrompt: true);
            var controller = host.Provider.GetRequiredService<WadToolAgentController>();
            var prompt = host.Provider.GetRequiredService<IAgentApprovalPrompt>() as AgentApprovalPrompt;

            Assert.IsNotNull(prompt);
            controller.Start();

            Assert.IsNotNull(prompt.Texts, "The controller gave the prompt its texts.");
            Assert.AreEqual("Agent request", prompt.Texts.Caption);

            string text = prompt.Texts.FormatMessage(new AgentApprovalRequest("object.remove", "Remove objects", "Removes objects.", "some client", "{\"ids\":[]}"));

            StringAssert.Contains(text, "object.remove");
            StringAssert.Contains(text, "some client");
            StringAssert.Contains(text, "WadTool");
        });
    }

    private static OptionItem Item(OptionsWindowViewModel viewModel, string configName)
        => viewModel.Tabs.SelectMany(static tab => tab.AllItems).First(item => item.ConfigName == configName);

    private static WadToolSettingsStore Open(TempFolder folder)
        => WadToolSettingsStore.Open(Path.Combine(folder.Path, "WadToolSettings.json"), static () => new WadToolSettings());

    // The commands of an agent run on the UI thread, which is the thread of the test: it pumps the messages while the client works on the pool. A task that does not end in time fails the test.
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

    private static void Settle(WadToolAgentController controller)
    {
        Pump(controller.WhenIdle);
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        Pump(controller.WhenIdle);
    }

    private static async Task<CallToolResult> CallAsync(McpClient client, string tool, string argumentsJson, CancellationToken token)
    {
        using var document = JsonDocument.Parse(argumentsJson);

        var arguments = document.RootElement.EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.Clone());

        return await client.CallToolAsync(new CallToolRequestParams { Name = tool, Arguments = arguments }, token);
    }

    private static string TextOf(CallToolResult result)
        => result.Content[0] is TextContentBlock block ? block.Text : string.Empty;

    // An approval question that does something while the user reads it, and then answers.
    private sealed class HookPrompt(Action whileAsked) : IAgentApprovalPrompt
    {
        public AgentApprovalDecision Decision { get; set; } = AgentApprovalDecision.AllowOnce;

        public int Asked { get; private set; }

        public Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
        {
            Asked++;
            whileAsked();

            return Task.FromResult(Decision);
        }
    }

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-agent-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // A watcher may still hold the folder for a moment; the temp folder is cleaned by the system.
            }
        }
    }

    // A store that, when asked to, behaves as if another window had written the bridge as on while this one saved: the merge brings the value into the settings of the save.
    private sealed class MergingStore : IWadToolSettingsStore
    {
        private readonly InMemoryWadToolSettingsStore _inner = new();

        public bool MergeAgentBridgeOnNextUpdate { get; set; }

        // When set, the read-back answers this and not what the settings say.
        public PersistedSwitch? ReadBack { get; set; }

        public bool ReadOnly { get; set; }

        public string? FilePath => null;

        public bool HasUnwrittenChanges => false;

        public bool IsReadOnly => ReadOnly;

        public WadToolSettings Current => _inner.Current;

        public event EventHandler? Changed
        {
            add => _inner.Changed += value;
            remove => _inner.Changed -= value;
        }

        public void Update(Func<WadToolSettings, WadToolSettings> change)
        {
            if (!MergeAgentBridgeOnNextUpdate)
            {
                _inner.Update(change);

                return;
            }

            MergeAgentBridgeOnNextUpdate = false;
            _inner.Update(current => change(current with { AgentBridgeEnabled = true }));
        }

        public PersistedSwitch ReadAgentBridge()
            => ReadBack ?? _inner.ReadAgentBridge();

        public void Flush()
            => _inner.Flush();
    }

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
